using System.Buffers.Binary;
using System.Globalization;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace EngineeringProducts.Api.Products.Application;

public enum MalwareScanStatus { Clean, Infected, Unavailable }

public sealed record MalwareScanEvidence(MalwareScanStatus Status, string? Sha256, string? Sha256AfterScan,
    string? Version, DateTimeOffset? SignatureDateUtc, DateTimeOffset? ScanTimestampUtc, string? Detail);

public interface IClamAvScanner
{
    Task<MalwareScanEvidence> ScanAsync(Stream package, CancellationToken cancellationToken);
}

/// <summary>Bounded ClamD INSTREAM client. ClamD must be a private, cluster-local service.</summary>
public sealed class ClamAvScanner(IConfiguration configuration, TimeProvider timeProvider) : IClamAvScanner
{
    private const int BufferSize = 64 * 1024;
    private const long MaximumPackageSize = 100L * 1024 * 1024;
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(90);
    private static readonly Regex VersionPattern = new(
        @"^ClamAV\s+(?<version>[^/\s]+)(?:/(?<signatures>\d+))?/(?<date>[A-Za-z]{3}\s+[A-Za-z]{3}\s+\d{1,2}\s+\d{2}:\d{2}:\d{2}\s+\d{4})$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    public async Task<MalwareScanEvidence> ScanAsync(Stream package, CancellationToken cancellationToken)
    {
        if (!package.CanRead || !package.CanSeek)
            return Unavailable("Package stream must be readable and seekable.");
        var host = configuration["ClamAV:Host"];
        if (string.IsNullOrWhiteSpace(host) || !int.TryParse(configuration["ClamAV:Port"], out var port) || port is < 1 or > 65535)
            return Unavailable("ClamAV endpoint is not configured.");

        var start = package.Position;
        byte[] before;
        try { before = await SHA256.HashDataAsync(package, cancellationToken); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        { return Unavailable("Package could not be hashed."); }
        var length = package.Position - start;
        if (length is <= 0 or > MaximumPackageSize) return Unavailable("Package size is outside the scanner limit.");
        var shaBefore = Convert.ToHexString(before).ToLowerInvariant();
        package.Position = start;

        for (var attempt = 0; attempt < 2; attempt++)
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(RequestTimeout);
            try
            {
                var result = await ScanAttemptAsync(host, port, package, length, timeout.Token);
                package.Position = start;
                byte[] after = await SHA256.HashDataAsync(package, cancellationToken);
                package.Position = start;
                var shaAfter = Convert.ToHexString(after).ToLowerInvariant();
                if (!CryptographicOperations.FixedTimeEquals(before, after))
                    return new(MalwareScanStatus.Unavailable, shaBefore, shaAfter, result.Version, result.SignatureDateUtc,
                        result.ScanTimestampUtc, "Package changed while scanning.");
                if (result.Status == MalwareScanStatus.Unavailable) continue;
                return result with { Sha256 = shaBefore, Sha256AfterScan = shaAfter };
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            { package.Position = start; }
            catch (Exception ex) when (ex is IOException or SocketException or FormatException or ArgumentException)
            { package.Position = start; }
        }
        package.Position = start;
        return Unavailable("ClamAV did not provide a valid scan result after two attempts.");
    }

    private async Task<MalwareScanEvidence> ScanAttemptAsync(string host, int port, Stream package, long length,
        CancellationToken cancellationToken)
    {
        string versionResponse;
        using (var versionClient = new TcpClient())
        {
            await versionClient.ConnectAsync(host, port, cancellationToken);
            await using var versionStream = versionClient.GetStream();
            await SendCommandAsync(versionStream, "VERSION", cancellationToken);
            versionResponse = await ReadResponseAsync(versionStream, cancellationToken);
        }
        var match = VersionPattern.Match(versionResponse);
        if (!match.Success) return Unavailable("ClamAV returned an unsupported VERSION response.");
        var signatureText = Regex.Replace(match.Groups["date"].Value, @"\s+", " ").Trim();
        if (!DateTimeOffset.TryParseExact(signatureText, "ddd MMM d HH:mm:ss yyyy",
                CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                out var signatureDate))
            return Unavailable("ClamAV signature database date is malformed.");
        var now = timeProvider.GetUtcNow();
        signatureDate = signatureDate.ToUniversalTime();
        if (signatureDate > now.AddMinutes(10) || signatureDate < now.AddDays(-7))
            return Unavailable("ClamAV signature database is stale or future-dated.");

        using var scanClient = new TcpClient();
        await scanClient.ConnectAsync(host, port, cancellationToken);
        await using var scanStream = scanClient.GetStream();
        await SendCommandAsync(scanStream, "INSTREAM", cancellationToken);
        var buffer = new byte[BufferSize];
        long sent = 0;
        while (sent < length)
        {
            var read = await package.ReadAsync(buffer.AsMemory(0, (int)Math.Min(buffer.Length, length - sent)), cancellationToken);
            if (read == 0) throw new IOException("Package stream ended before expected length.");
            var frame = new byte[4];
            BinaryPrimitives.WriteInt32BigEndian(frame, read);
            await scanStream.WriteAsync(frame, cancellationToken);
            await scanStream.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
            sent += read;
        }
        await scanStream.WriteAsync(new byte[4], cancellationToken);
        var scanResponse = await ReadResponseAsync(scanStream, cancellationToken);
        var timestamp = timeProvider.GetUtcNow();
        var version = $"ClamAV {match.Groups["version"].Value}";
        if (scanResponse == "stream: OK")
            return new(MalwareScanStatus.Clean, null, null, version, signatureDate, timestamp, null);
        if (scanResponse.StartsWith("stream: ", StringComparison.Ordinal) && scanResponse.EndsWith(" FOUND", StringComparison.Ordinal))
            return new(MalwareScanStatus.Infected, null, null, version, signatureDate, timestamp, "Malware signature detected.");
        return Unavailable("ClamAV returned an error or malformed scan response.");
    }

    private static async Task SendCommandAsync(NetworkStream stream, string command, CancellationToken token)
    {
        var bytes = Encoding.ASCII.GetBytes($"z{command}\0");
        await stream.WriteAsync(bytes, token);
    }

    private static async Task<string> ReadResponseAsync(NetworkStream stream, CancellationToken token)
    {
        var response = new List<byte>(128);
        var one = new byte[1];
        while (response.Count < 4096)
        {
            var count = await stream.ReadAsync(one, token);
            if (count == 0) throw new IOException("ClamAV closed the connection without a response.");
            if (one[0] == 0) return Encoding.UTF8.GetString(response.ToArray()).Trim();
            response.Add(one[0]);
        }
        throw new FormatException("ClamAV response exceeded the protocol limit.");
    }

    private static MalwareScanEvidence Unavailable(string detail) =>
        new(MalwareScanStatus.Unavailable, null, null, null, null, null, detail);
}
