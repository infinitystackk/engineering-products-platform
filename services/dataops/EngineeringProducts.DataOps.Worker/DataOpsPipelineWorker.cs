using System.Data;
using System.Text.Json;
using System.Text.RegularExpressions;
using EngineeringProducts.Api.Data;
using EngineeringProducts.Api.DataOps.Application;
using EngineeringProducts.Api.DataOps.Domain;
using EngineeringProducts.Api.Secrets.Application;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Npgsql;
using NpgsqlTypes;

namespace EngineeringProducts.DataOps.Worker;

public sealed class DataOpsPipelineWorker(
    IServiceScopeFactory scopeFactory,
    IConfiguration configuration,
    IHostEnvironment environment,
    ILogger<DataOpsPipelineWorker> logger) : BackgroundService
{
    private const int MaximumAttempts = 3;
    private const int MaximumRows = 250_000;
    private static readonly Regex Identifier = new("^[A-Za-z_][A-Za-z0-9_]{0,62}$", RegexOptions.Compiled);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await RecoverInterruptedRunsAsync(stoppingToken);
        logger.LogInformation("DataOps PostgreSQL batch worker started.");
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var runId = await ClaimNextRunAsync(stoppingToken);
                if (runId is null)
                {
                    await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
                    continue;
                }
                await ExecuteRunAsync(runId.Value, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError("DataOps worker loop failure: {ExceptionType}", exception.GetType().Name);
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
        }
    }

    private async Task RecoverInterruptedRunsAsync(CancellationToken token)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        await db.Database.ExecuteSqlRawAsync("""
            UPDATE platform_dataops.pipeline_runs
            SET "Status" = CASE
                    WHEN "Status" = 'cancel_requested' THEN 'cancelled'
                    WHEN "Attempts" < 3 THEN 'queued'
                    ELSE 'failed' END,
                "Error" = CASE
                    WHEN "Status" = 'cancel_requested' THEN 'Run cancelled during worker interruption.'
                    WHEN "Attempts" < 3 THEN 'Recovered after worker interruption; run is eligible for retry.'
                    ELSE 'Worker interrupted the run repeatedly; manual retry is required.' END,
                "StartedAtUtc" = NULL,
                "CompletedAtUtc" = CASE WHEN "Status" = 'cancel_requested' OR "Attempts" >= 3 THEN now() ELSE NULL END,
                "NextAttemptAtUtc" = now()
            WHERE "Status" IN ('running', 'cancel_requested');
            """, token);
    }

    private async Task<Guid?> ClaimNextRunAsync(CancellationToken token)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        var candidates = await db.DataOpsPipelineRuns
            .FromSqlRaw("""
                SELECT *
                FROM platform_dataops.pipeline_runs
                WHERE "Status" = 'queued' AND "NextAttemptAtUtc" <= now()
                ORDER BY "CreatedAtUtc"
                FOR UPDATE SKIP LOCKED
                LIMIT 1
                """)
            .ToListAsync(token);
        var run = candidates.FirstOrDefault();
        if (run is null)
        {
            await transaction.CommitAsync(token);
            await UpdateQueueMetricsAsync(db, token);
            return null;
        }
        run.Status = "running";
        run.Attempts++;
        run.StartedAtUtc = DateTimeOffset.UtcNow;
        run.CompletedAtUtc = null;
        run.Error = null;
        await db.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        await UpdateQueueMetricsAsync(db, token);
        return run.Id;
    }

    private static async Task UpdateQueueMetricsAsync(PlatformDbContext db, CancellationToken token)
    {
        var queued = db.DataOpsPipelineRuns.AsNoTracking().Where(x => x.Status == "queued");
        var depth = await queued.CountAsync(token);
        var oldest = await queued.OrderBy(x => x.CreatedAtUtc).Select(x => (DateTimeOffset?)x.CreatedAtUtc).FirstOrDefaultAsync(token);
        var age = oldest.HasValue ? Math.Max(0, (long)(DateTimeOffset.UtcNow - oldest.Value).TotalSeconds) : 0;
        DataOpsMetrics.SetQueue(depth, age);
    }

    private async Task ExecuteRunAsync(Guid runId, CancellationToken token)
    {
        DataOpsMetrics.Started();
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
            var vault = scope.ServiceProvider.GetRequiredService<SecretVault>();
            var run = await db.DataOpsPipelineRuns.SingleOrDefaultAsync(x => x.Id == runId, token);
            if (run is null) return;
            if (run.Status == "cancel_requested")
            {
                run.Status = "cancelled";
                run.Error = "Run cancelled by tenant administrator.";
                run.CompletedAtUtc = DateTimeOffset.UtcNow;
                await db.SaveChangesAsync(token);
                DataOpsMetrics.Cancelled();
                return;
            }
            if (run.Status != "running") return;

            var pipeline = await db.DataOpsPipelineVersions.AsNoTracking()
                .SingleAsync(x => x.Id == run.PipelineVersionId && x.TenantId == run.TenantId, token);
            var references = DataOpsPipelineDefinitionValidator.GetSecretReferences(pipeline.DefinitionJson);
            var secrets = await db.Secrets.AsNoTracking()
                .Where(x => x.TenantId == run.TenantId && references.Contains(x.Name))
                .ToDictionaryAsync(x => x.Name, StringComparer.Ordinal, token);
            if (references.Any(x => !secrets.ContainsKey(x)))
                throw new PermanentPipelineException("A source or destination secret reference is no longer available in this tenant.");

            using var definition = JsonDocument.Parse(pipeline.DefinitionJson);
            var root = definition.RootElement;
            var source = root.GetProperty("source");
            var destination = root.GetProperty("destination");
            var sourceConnector = ReadString(source, "connector")?.ToLowerInvariant() ?? "";
            var destinationConnector = ReadString(destination, "connector")?.ToLowerInvariant() ?? "";
            if (!SupportedConnectors.Contains(sourceConnector) || !SupportedConnectors.Contains(destinationConnector))
                throw new PermanentPipelineException("This worker currently supports PostgreSQL-compatible connectors only: postgres, azure-postgresql, aws-rds-postgresql and gcp-cloudsql-postgresql.");

            if (await IsCancellationRequestedAsync(runId, token))
                throw new PipelineCancelledException();

            var sourceSecret = secrets[ReadString(source, "secretRef")!];
            var destinationSecret = secrets[ReadString(destination, "secretRef")!];
            var sourceConnectionString = vault.Unprotect(run.TenantId, sourceSecret.Id,
                new ProtectedSecret(sourceSecret.Ciphertext, sourceSecret.Nonce, sourceSecret.AuthenticationTag, sourceSecret.KeyVersion));
            var destinationConnectionString = vault.Unprotect(run.TenantId, destinationSecret.Id,
                new ProtectedSecret(destinationSecret.Ciphertext, destinationSecret.Nonce, destinationSecret.AuthenticationTag, destinationSecret.KeyVersion));

            await using var sourceConnection = CreateConnection(sourceConnectionString);
            await using var destinationConnection = CreateConnection(destinationConnectionString);
            await sourceConnection.OpenAsync(token);
            await destinationConnection.OpenAsync(token);

            var sourceDataset = ParseDataset(ReadString(source, "dataset"));
            var destinationDataset = ParseDataset(ReadString(destination, "dataset"));
            var query = ResolveSourceQuery(root, sourceDataset);
            await using var readOnlyTransaction = await sourceConnection.BeginTransactionAsync(IsolationLevel.ReadCommitted, token);
            await using (var readOnly = new NpgsqlCommand("SET TRANSACTION READ ONLY", sourceConnection, readOnlyTransaction))
                await readOnly.ExecuteNonQueryAsync(token);

            await using var sourceCommand = new NpgsqlCommand(query, sourceConnection, readOnlyTransaction) { CommandTimeout = 300 };
            await using var reader = await sourceCommand.ExecuteReaderAsync(token);
            if (reader.FieldCount is < 1 or > 200)
                throw new PermanentPipelineException("The source query must return between 1 and 200 columns.");
            var columns = Enumerable.Range(0, reader.FieldCount).Select(reader.GetName).ToArray();
            if (columns.Any(string.IsNullOrWhiteSpace) || columns.Distinct(StringComparer.OrdinalIgnoreCase).Count() != columns.Length)
                throw new PermanentPipelineException("The source query returned blank or duplicate column names.");

            var quotedDestination = QuoteDataset(destinationDataset);
            var destinationColumns = await ReadDestinationColumnsAsync(destinationConnection, quotedDestination, token);
            if (columns.Any(x => !destinationColumns.Contains(x, StringComparer.OrdinalIgnoreCase)))
                throw new PermanentPipelineException("The destination table must already exist and contain every source result column.");

            await using var writeTransaction = await destinationConnection.BeginTransactionAsync(token);
            await using (var truncate = new NpgsqlCommand($"TRUNCATE TABLE {quotedDestination}", destinationConnection, writeTransaction))
                await truncate.ExecuteNonQueryAsync(token);

            var insertSql = $"INSERT INTO {quotedDestination} ({string.Join(", ", columns.Select(QuoteIdentifier))}) VALUES ({string.Join(", ", columns.Select((_, i) => $"@p{i}"))})";
            long rowsRead = 0;
            long rowsWritten = 0;
            while (await reader.ReadAsync(token))
            {
                token.ThrowIfCancellationRequested();
                if (rowsRead >= MaximumRows)
                    throw new PermanentPipelineException($"The run exceeded the configured safety limit of {MaximumRows:N0} rows.");
                if (rowsRead % 100 == 0 && await IsCancellationRequestedAsync(runId, token))
                    throw new PipelineCancelledException();
                await using var insert = new NpgsqlCommand(insertSql, destinationConnection, writeTransaction);
                for (var i = 0; i < reader.FieldCount; i++)
                {
                    var parameter = new NpgsqlParameter($"p{i}", MapDbType(reader.GetDataTypeName(i)));
                    parameter.Value = reader.IsDBNull(i) ? DBNull.Value : reader.GetValue(i);
                    insert.Parameters.Add(parameter);
                }
                await insert.ExecuteNonQueryAsync(token);
                rowsRead++;
                rowsWritten++;
            }
            await reader.DisposeAsync();
            if (await IsCancellationRequestedAsync(runId, token))
                throw new PipelineCancelledException();
            await readOnlyTransaction.CommitAsync(token);

            var qualityResults = await EvaluateQualityAsync(destinationConnection, writeTransaction,
                quotedDestination, root.GetProperty("qualityRules"), rowsWritten, token);
            if (qualityResults.Any(x => !x.Passed))
                throw new PermanentPipelineException(
                    "One or more data quality rules failed; destination transaction was rolled back.",
                    JsonSerializer.Serialize(qualityResults));

            await writeTransaction.CommitAsync(token);
            run.Status = "succeeded";
            run.RowsRead = rowsRead;
            run.RowsWritten = rowsWritten;
            run.QualityResultsJson = JsonSerializer.Serialize(qualityResults);
            run.ResultJson = JsonSerializer.Serialize(new {
                sourceConnector, destinationConnector, provider = pipeline.Provider,
                environmentId = run.EnvironmentId, rowsRead, rowsWritten,
                completedAtUtc = DateTimeOffset.UtcNow
            });
            run.CompletedAtUtc = DateTimeOffset.UtcNow;
            run.Error = null;
            await db.SaveChangesAsync(token);
            DataOpsMetrics.Completed(rowsRead, rowsWritten);
            logger.LogInformation("DataOps run {RunId} succeeded with {RowsWritten} rows.", runId, rowsWritten);
        }
        catch (PipelineCancelledException)
        {
            await UpdateRunAsync(runId, run => {
                run.Status = "cancelled";
                run.Error = "Run cancelled by tenant administrator.";
                run.CompletedAtUtc = DateTimeOffset.UtcNow;
            }, CancellationToken.None);
            DataOpsMetrics.Cancelled();
        }
        catch (PermanentPipelineException exception)
        {
            await UpdateRunAsync(runId, run => {
                run.Status = "failed";
                run.Error = Limit(exception.Message, 1000);
                if (exception.QualityResultsJson is not null) run.QualityResultsJson = exception.QualityResultsJson;
                run.CompletedAtUtc = DateTimeOffset.UtcNow;
            }, CancellationToken.None);
            DataOpsMetrics.Failed();
            logger.LogWarning("DataOps run {RunId} failed validation or quality policy.", runId);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            await UpdateRunAsync(runId, run => {
                if (run.Status == "cancel_requested")
                {
                    run.Status = "cancelled";
                    run.Error = "Run cancelled during worker shutdown.";
                    run.CompletedAtUtc = DateTimeOffset.UtcNow;
                }
                else
                {
                    run.Status = "queued";
                    run.Error = "Worker shutdown interrupted execution; run is eligible for recovery.";
                    run.StartedAtUtc = null;
                    run.NextAttemptAtUtc = DateTimeOffset.UtcNow;
                }
            }, CancellationToken.None);
            throw;
        }
        catch (Exception exception)
        {
            var retryScheduled = false;
            await UpdateRunAsync(runId, run => {
                if (run.Attempts < MaximumAttempts)
                {
                    retryScheduled = true;
                    run.Status = "queued";
                    run.Error = "Transient connector failure; retry scheduled.";
                    run.NextAttemptAtUtc = DateTimeOffset.UtcNow.AddMinutes(run.Attempts);
                    run.StartedAtUtc = null;
                }
                else
                {
                    run.Status = "failed";
                    run.Error = "Connector execution failed after the maximum retry attempts.";
                    run.CompletedAtUtc = DateTimeOffset.UtcNow;
                }
            }, CancellationToken.None);
            if (retryScheduled) DataOpsMetrics.RetryScheduled();
            else DataOpsMetrics.Failed();
            logger.LogWarning("DataOps run {RunId} connector failure: {ExceptionType}.", runId, exception.GetType().Name);
        }
        finally
        {
            DataOpsMetrics.Finished();
        }
    }

    private async Task UpdateRunAsync(Guid runId, Action<DataOpsPipelineRun> update, CancellationToken token)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var run = await db.DataOpsPipelineRuns.SingleOrDefaultAsync(x => x.Id == runId, token);
        if (run is null) return;
        update(run);
        await db.SaveChangesAsync(token);
    }

    private async Task<bool> IsCancellationRequestedAsync(Guid runId, CancellationToken token)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        return await db.DataOpsPipelineRuns.AsNoTracking()
            .AnyAsync(x => x.Id == runId && x.Status == "cancel_requested", token);
    }

    private NpgsqlConnection CreateConnection(string value)
    {
        NpgsqlConnectionStringBuilder builder;
        try { builder = new NpgsqlConnectionStringBuilder(value); }
        catch (ArgumentException) { throw new PermanentPipelineException("Connector secret must contain a valid PostgreSQL connection string."); }
        if (string.IsNullOrWhiteSpace(builder.Host) || builder.Host.Contains(','))
            throw new PermanentPipelineException("Only one explicitly allowlisted PostgreSQL host is permitted per connector.");
        var allowedHosts = (configuration["DataOps:AllowedDatabaseHosts"] ?? "")
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var hostAllowed = allowedHosts.Any(allowed =>
            allowed.StartsWith("*.", StringComparison.Ordinal)
                ? builder.Host.EndsWith(allowed[1..], StringComparison.OrdinalIgnoreCase)
                : builder.Host.Equals(allowed, StringComparison.OrdinalIgnoreCase));
        if (!hostAllowed)
            throw new PermanentPipelineException("Connector host is not present in DataOps:AllowedDatabaseHosts.");
        if (environment.IsProduction() && builder.SslMode != SslMode.VerifyFull)
            throw new PermanentPipelineException("Production PostgreSQL connectors must use SSL Mode=VerifyFull.");
        builder.Timeout = Math.Clamp(builder.Timeout, 5, 30);
        builder.CommandTimeout = Math.Clamp(builder.CommandTimeout, 5, 300);
        builder.Pooling = false;
        return new NpgsqlConnection(builder.ConnectionString);
    }

    private static readonly HashSet<string> SupportedConnectors = new(StringComparer.OrdinalIgnoreCase) {
        "postgres", "azure-postgresql", "aws-rds-postgresql", "gcp-cloudsql-postgresql"
    };

    private static string ResolveSourceQuery(JsonElement root, (string Schema, string Table) source)
    {
        var transformations = root.GetProperty("transformations");
        string? query = null;
        foreach (var step in transformations.EnumerateArray())
        {
            var type = ReadString(step, "type")?.ToLowerInvariant();
            if (type != "sql" || query is not null)
                throw new PermanentPipelineException("The first execution adapter supports one SQL transformation per pipeline version.");
            query = ReadString(step, "query");
        }
        query ??= $"SELECT * FROM {QuoteIdentifier(source.Schema)}.{QuoteIdentifier(source.Table)}";
        if (query.Length > 10_000 || query.Contains(';') ||
            !Regex.IsMatch(query, @"^\s*(SELECT|WITH)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
            throw new PermanentPipelineException("SQL transformation must be a single read-only SELECT or WITH query (10,000 characters maximum).");
        return query;
    }

    private static (string Schema, string Table) ParseDataset(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) throw new PermanentPipelineException("Connector dataset is required.");
        var parts = value.Split('.', StringSplitOptions.TrimEntries);
        var schema = parts.Length == 1 ? "public" : parts.Length == 2 ? parts[0] : "";
        var table = parts.Length == 1 ? parts[0] : parts.Length == 2 ? parts[1] : "";
        if (!Identifier.IsMatch(schema) || !Identifier.IsMatch(table))
            throw new PermanentPipelineException("Dataset must be a simple table name or schema.table identifier.");
        return (schema, table);
    }

    private static string QuoteDataset((string Schema, string Table) value) =>
        $"{QuoteIdentifier(value.Schema)}.{QuoteIdentifier(value.Table)}";

    private static string QuoteIdentifier(string value) => "\"" + value.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";

    private static async Task<HashSet<string>> ReadDestinationColumnsAsync(
        NpgsqlConnection connection, string table, CancellationToken token)
    {
        try
        {
            await using var command = new NpgsqlCommand($"SELECT * FROM {table} LIMIT 0", connection);
            await using var reader = await command.ExecuteReaderAsync(token);
            return Enumerable.Range(0, reader.FieldCount).Select(reader.GetName).ToHashSet(StringComparer.OrdinalIgnoreCase);
        }
        catch (PostgresException)
        {
            throw new PermanentPipelineException("Destination dataset must exist before a DataOps run starts.");
        }
    }

    private static async Task<List<QualityResult>> EvaluateQualityAsync(
        NpgsqlConnection connection, NpgsqlTransaction transaction, string table,
        JsonElement rules, long rowsWritten, CancellationToken token)
    {
        var results = new List<QualityResult>();
        foreach (var rule in rules.EnumerateArray())
        {
            var type = ReadString(rule, "type") ?? "";
            var id = ReadString(rule, "id") ?? type;
            var column = ReadString(rule, "column");
            string sql;
            await using var command = new NpgsqlCommand { Connection = connection, Transaction = transaction };
            switch (type)
            {
                case "not-null":
                case "unique":
                case "accepted-values":
                case "range":
                case "freshness":
                    if (string.IsNullOrWhiteSpace(column) || !Identifier.IsMatch(column))
                        throw new PermanentPipelineException($"Quality rule '{id}' requires a simple column identifier.");
                    var quotedColumn = QuoteIdentifier(column);
                    if (type == "not-null")
                        sql = $"SELECT COUNT(*) FROM {table} WHERE {quotedColumn} IS NULL";
                    else if (type == "unique")
                        sql = $"SELECT COUNT(*) FROM (SELECT {quotedColumn} FROM {table} GROUP BY {quotedColumn} HAVING COUNT(*) > 1) q";
                    else if (type == "accepted-values")
                    {
                        if (!rule.TryGetProperty("values", out var values) || values.ValueKind != JsonValueKind.Array || values.GetArrayLength() == 0)
                            throw new PermanentPipelineException($"Quality rule '{id}' must provide accepted values.");
                        var parameters = new List<string>();
                        var index = 0;
                        foreach (var value in values.EnumerateArray())
                        {
                            var parameter = $"v{index++}";
                            parameters.Add("@" + parameter);
                            command.Parameters.AddWithValue(parameter, JsonElementToValue(value));
                        }
                        sql = $"SELECT COUNT(*) FROM {table} WHERE {quotedColumn} NOT IN ({string.Join(", ", parameters)}) OR {quotedColumn} IS NULL";
                    }
                    else if (type == "range")
                    {
                        if (!rule.TryGetProperty("min", out var min) || !rule.TryGetProperty("max", out var max))
                            throw new PermanentPipelineException($"Quality rule '{id}' must provide min and max values.");
                        command.Parameters.AddWithValue("min", JsonElementToValue(min));
                        command.Parameters.AddWithValue("max", JsonElementToValue(max));
                        sql = $"SELECT COUNT(*) FROM {table} WHERE {quotedColumn} < @min OR {quotedColumn} > @max OR {quotedColumn} IS NULL";
                    }
                    else
                    {
                        if (!rule.TryGetProperty("maxAgeMinutes", out var age) || !age.TryGetInt32(out var minutes) || minutes is < 1 or > 525600)
                            throw new PermanentPipelineException($"Quality rule '{id}' must provide maxAgeMinutes between 1 and 525600.");
                        command.Parameters.AddWithValue("age", minutes);
                        sql = $"SELECT CASE WHEN MAX({quotedColumn}) IS NULL OR MAX({quotedColumn}) < now() - make_interval(mins => @age) THEN 1 ELSE 0 END FROM {table}";
                    }
                    break;
                case "row-count":
                    var minimum = rule.TryGetProperty("minRows", out var minRows) && minRows.TryGetInt64(out var minValue) ? minValue : 0;
                    var maximum = rule.TryGetProperty("maxRows", out var maxRows) && maxRows.TryGetInt64(out var maxValue) ? maxValue : long.MaxValue;
                    command.Parameters.AddWithValue("min", minimum);
                    command.Parameters.AddWithValue("max", maximum);
                    sql = "SELECT CASE WHEN @rows < @min OR @rows > @max THEN 1 ELSE 0 END";
                    command.Parameters.AddWithValue("rows", rowsWritten);
                    break;
                default:
                    throw new PermanentPipelineException($"Unsupported quality rule '{type}'.");
            }
            command.CommandText = sql;
            var violations = Convert.ToInt64(await command.ExecuteScalarAsync(token));
            results.Add(new QualityResult(id, type, violations == 0, violations));
        }
        return results;
    }

    private static NpgsqlDbType MapDbType(string name) => name.ToLowerInvariant() switch
    {
        "smallint" => NpgsqlDbType.Smallint,
        "integer" => NpgsqlDbType.Integer,
        "bigint" => NpgsqlDbType.Bigint,
        "numeric" or "decimal" => NpgsqlDbType.Numeric,
        "real" => NpgsqlDbType.Real,
        "double precision" => NpgsqlDbType.Double,
        "boolean" => NpgsqlDbType.Boolean,
        "date" => NpgsqlDbType.Date,
        "timestamp without time zone" => NpgsqlDbType.Timestamp,
        "timestamp with time zone" => NpgsqlDbType.TimestampTz,
        "uuid" => NpgsqlDbType.Uuid,
        "json" => NpgsqlDbType.Json,
        "jsonb" => NpgsqlDbType.Jsonb,
        "bytea" => NpgsqlDbType.Bytea,
        "character varying" => NpgsqlDbType.Varchar,
        "character" => NpgsqlDbType.Char,
        "text" => NpgsqlDbType.Text,
        _ => NpgsqlDbType.Text
    };

    private static object JsonElementToValue(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.String => value.GetString()!,
        JsonValueKind.Number when value.TryGetInt64(out var integer) => integer,
        JsonValueKind.Number => value.GetDecimal(),
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        JsonValueKind.Null => DBNull.Value,
        _ => value.GetRawText()
    };

    private static string? ReadString(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static string Limit(string value, int maximum) =>
        value.Length <= maximum ? value : value[..maximum];

    private sealed record QualityResult(string Id, string Type, bool Passed, long Violations);
    private sealed class PermanentPipelineException(string message, string? qualityResultsJson = null) : Exception(message)
    {
        public string? QualityResultsJson { get; } = qualityResultsJson;
    }

    private sealed class PipelineCancelledException : Exception
    {
    }
}
