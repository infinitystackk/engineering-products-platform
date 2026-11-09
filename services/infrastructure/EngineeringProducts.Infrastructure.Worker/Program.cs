using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using Npgsql;
using NpgsqlTypes;

var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__Postgres")
    ?? throw new InvalidOperationException("ConnectionStrings__Postgres is required.");
var pollInterval = TimeSpan.FromSeconds(2);
var shutdown = new CancellationTokenSource();
Console.CancelKeyPress += (_, eventArgs) => { eventArgs.Cancel = true; shutdown.Cancel(); };
await using var dataSource = NpgsqlDataSource.Create(connectionString);
await RecoverInterruptedJobsAsync(dataSource, shutdown.Token);
Console.WriteLine("Infrastructure worker started. Supported operation: terraform validate (no plan/apply/destroy).");

while (!shutdown.IsCancellationRequested)
{
    try
    {
        var job = await ClaimNextJobAsync(dataSource, shutdown.Token);
        if (job is null)
        {
            await Task.Delay(pollInterval, shutdown.Token);
            continue;
        }

        Console.WriteLine($"Claimed infrastructure validation job {job.Id} (attempt {job.Attempts}).");
        try
        {
            var result = await ValidatePackageAsync(job, shutdown.Token);
            await CompleteJobAsync(dataSource, job.Id, "succeeded", JsonSerializer.Serialize(result), null, shutdown.Token);
            Console.WriteLine($"Validation job {job.Id} completed.");
        }
        catch (OperationCanceledException) when (shutdown.IsCancellationRequested)
        {
            var retry = job.Attempts < 2;
            await CompleteJobAsync(dataSource, job.Id, retry ? "pending" : "failed", null,
                retry ? "Worker shutdown interrupted validation; job is eligible for retry."
                    : "Worker shutdown interrupted validation after the maximum attempts; manual requeue is required.",
                CancellationToken.None);
            break;
        }
        catch (Exception exception)
        {
            var message = exception.Message.Length > 1000 ? exception.Message[..1000] : exception.Message;
            await CompleteJobAsync(dataSource, job.Id, "failed", null, message, shutdown.Token);
            Console.Error.WriteLine($"Validation job {job.Id} failed: {message}");
        }
    }
    catch (OperationCanceledException) when (shutdown.IsCancellationRequested)
    {
        break;
    }
    catch (Exception exception)
    {
        Console.Error.WriteLine($"Worker loop error: {exception.GetType().Name}: {exception.Message}");
        await Task.Delay(TimeSpan.FromSeconds(5), shutdown.Token);
    }
}

static async Task RecoverInterruptedJobsAsync(NpgsqlDataSource dataSource, CancellationToken token)
{
    await using var command = dataSource.CreateCommand("""
        UPDATE platform_iac.execution_jobs
        SET status = CASE WHEN attempts < 2 THEN 'pending' ELSE 'failed' END,
            error = CASE WHEN attempts < 2
                THEN 'Recovered after worker interruption; job will be retried.'
                ELSE 'Validation worker stopped repeatedly; manual requeue is required.' END,
            completed_at_utc = CASE WHEN attempts < 2 THEN NULL ELSE now() END,
            started_at_utc = NULL
        WHERE status = 'running' AND started_at_utc < now() - interval '10 minutes';
        """);
    var recovered = await command.ExecuteNonQueryAsync(token);
    if (recovered > 0) Console.WriteLine($"Recovered {recovered} interrupted validation job(s).");
}

static async Task<ClaimedJob?> ClaimNextJobAsync(NpgsqlDataSource dataSource, CancellationToken token)
{
    await using var command = dataSource.CreateCommand("""
        UPDATE platform_iac.execution_jobs AS job
        SET status = 'running', started_at_utc = now(), completed_at_utc = NULL,
            attempts = attempts + 1, error = NULL
        WHERE job.id = (
            SELECT candidate.id
            FROM platform_iac.execution_jobs AS candidate
            WHERE candidate.status = 'pending' AND candidate.attempts < 2
            ORDER BY candidate.created_at_utc
            FOR UPDATE SKIP LOCKED
            LIMIT 1
        )
        RETURNING job.id, job.input_json::text, job.attempts;
        """);
    await using var reader = await command.ExecuteReaderAsync(token);
    if (!await reader.ReadAsync(token)) return null;
    return new ClaimedJob(reader.GetGuid(0), reader.GetString(1), reader.GetInt32(2));
}

static async Task CompleteJobAsync(
    NpgsqlDataSource dataSource, Guid jobId, string status, string? resultJson,
    string? error, CancellationToken token)
{
    await using var command = dataSource.CreateCommand("""
        UPDATE platform_iac.execution_jobs
        SET status = @status, result_json = @result::jsonb, error = @error,
            completed_at_utc = CASE WHEN @status = 'pending' THEN NULL ELSE now() END
        WHERE id = @id AND status = 'running';
        """);
    command.Parameters.AddWithValue("status", status);
    command.Parameters.Add("result", NpgsqlDbType.Jsonb).Value = (object?)resultJson ?? DBNull.Value;
    command.Parameters.Add("error", NpgsqlDbType.Varchar).Value = (object?)error ?? DBNull.Value;
    command.Parameters.AddWithValue("id", jobId);
    await command.ExecuteNonQueryAsync(token);
}

static async Task<object> ValidatePackageAsync(ClaimedJob job, CancellationToken token)
{
    using var input = JsonDocument.Parse(job.InputJson);
    var root = input.RootElement;
    var encoded = root.GetProperty("packageBase64").GetString()
        ?? throw new InvalidOperationException("Validation package is missing.");
    var expectedHash = root.GetProperty("packageSha256").GetString()
        ?? throw new InvalidOperationException("Package checksum is missing.");
    var archive = Convert.FromBase64String(encoded);
    var actualHash = Convert.ToHexString(SHA256.HashData(archive)).ToLowerInvariant();
    if (!CryptographicOperations.FixedTimeEquals(
        System.Text.Encoding.ASCII.GetBytes(actualHash),
        System.Text.Encoding.ASCII.GetBytes(expectedHash)))
        throw new InvalidOperationException("Generated Terraform package checksum did not match its recorded SHA-256.");

    var rootPath = Path.Combine("/work", job.Id.ToString("N"));
    Directory.CreateDirectory(rootPath);
    try
    {
        await ExtractGeneratedPackageAsync(archive, rootPath, token);
        var format = await RunTerraformAsync(rootPath, ["fmt", "-check", "-recursive", "-no-color"], TimeSpan.FromSeconds(30), token);
        if (format.ExitCode != 0)
            throw new InvalidOperationException("terraform fmt check failed: " + Limit(format.Output, 700));

        var init = await RunTerraformAsync(rootPath, ["init", "-backend=false", "-input=false", "-no-color"], TimeSpan.FromMinutes(3), token);
        if (init.ExitCode != 0)
            throw new InvalidOperationException("terraform init failed: " + Limit(init.Output, 700));

        var validate = await RunTerraformAsync(rootPath, ["validate", "-no-color"], TimeSpan.FromSeconds(60), token);
        if (validate.ExitCode != 0)
            throw new InvalidOperationException("terraform validate failed: " + Limit(validate.Output, 700));

        return new
        {
            terraformFormat = "passed",
            terraformInit = "passed",
            terraformValidate = "passed",
            provider = root.GetProperty("provider").GetString(),
            environment = root.GetProperty("environment").GetString(),
            packageSha256 = actualHash,
            validatedAtUtc = DateTimeOffset.UtcNow
        };
    }
    finally
    {
        try { Directory.Delete(rootPath, recursive: true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}

static async Task ExtractGeneratedPackageAsync(byte[] archive, string destination, CancellationToken token)
{
    var allowed = new HashSet<string>(StringComparer.Ordinal)
    {
        "README.md", "versions.tf", "provider.tf", "backend.hcl.example",
        "main.tf", "outputs.tf", "terraform.tfvars.example", "variables.tf",
        "modules/network-baseline/main.tf", "modules/network-baseline/outputs.tf",
        "modules/network-baseline/variables.tf", "modules/network-baseline/versions.tf"
    };
    using var stream = new MemoryStream(archive, writable: false);
    using var zip = new ZipArchive(stream, ZipArchiveMode.Read);
    if (zip.Entries.Count is < 1 or > 20) throw new InvalidOperationException("Terraform package entry count is outside the allowed range.");
    long totalBytes = 0;
    foreach (var entry in zip.Entries)
    {
        token.ThrowIfCancellationRequested();
        if (!allowed.Contains(entry.FullName) || entry.FullName.Contains("..", StringComparison.Ordinal) ||
            entry.FullName.StartsWith("/", StringComparison.Ordinal) || entry.FullName.Contains('\\'))
            throw new InvalidOperationException("Terraform package contains an unexpected path.");
        if (entry.Length > 512 * 1024) throw new InvalidOperationException("Terraform package file exceeds the allowed size.");
        totalBytes += entry.Length;
        if (totalBytes > 2 * 1024 * 1024) throw new InvalidOperationException("Terraform package exceeds the allowed expanded size.");
        var target = Path.GetFullPath(Path.Combine(destination, entry.FullName));
        if (!target.StartsWith(destination + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            throw new InvalidOperationException("Terraform package path escapes the isolated work directory.");
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        await using var source = entry.Open();
        await using var output = new FileStream(target, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        await source.CopyToAsync(output, token);
    }
}

static async Task<ProcessResult> RunTerraformAsync(
    string workingDirectory, IReadOnlyList<string> arguments, TimeSpan timeout, CancellationToken token)
{
    var start = new ProcessStartInfo
    {
        FileName = "/usr/local/bin/terraform",
        WorkingDirectory = workingDirectory,
        RedirectStandardOutput = true,
        RedirectStandardError = true,
        UseShellExecute = false,
        CreateNoWindow = true
    };
    foreach (var argument in arguments) start.ArgumentList.Add(argument);
    start.Environment.Clear();
    start.Environment["PATH"] = "/usr/local/bin:/usr/bin:/bin";
    start.Environment["HOME"] = workingDirectory;
    start.Environment["TMPDIR"] = "/tmp";
    start.Environment["TF_IN_AUTOMATION"] = "1";
    start.Environment["TF_INPUT"] = "0";
    start.Environment["TF_DATA_DIR"] = Path.Combine(workingDirectory, ".terraform-data");
    foreach (var name in new[] { "HTTPS_PROXY", "HTTP_PROXY", "https_proxy", "http_proxy", "NO_PROXY", "no_proxy", "CHECKPOINT_DISABLE" })
    {
        var value = Environment.GetEnvironmentVariable(name);
        if (!string.IsNullOrWhiteSpace(value)) start.Environment[name] = value;
    }

    using var process = new Process { StartInfo = start };
    if (!process.Start()) throw new InvalidOperationException("Terraform process could not be started.");
    var stdout = process.StandardOutput.ReadToEndAsync(token);
    var stderr = process.StandardError.ReadToEndAsync(token);
    using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(token);
    timeoutSource.CancelAfter(timeout);
    try
    {
        await process.WaitForExitAsync(timeoutSource.Token);
    }
    catch (OperationCanceledException)
    {
        try { process.Kill(entireProcessTree: true); }
        catch (InvalidOperationException) { }
        if (token.IsCancellationRequested) throw;
        throw new TimeoutException($"Terraform {arguments[0]} exceeded its {timeout.TotalSeconds:0}-second execution limit.");
    }
    var output = (await stdout) + Environment.NewLine + (await stderr);
    return new ProcessResult(process.ExitCode, Limit(output, 6000));
}

static string Limit(string value, int maximum) =>
    value.Length <= maximum ? value : value[..maximum] + " [output truncated]";

sealed record ClaimedJob(Guid Id, string InputJson, int Attempts);
sealed record ProcessResult(int ExitCode, string Output);
