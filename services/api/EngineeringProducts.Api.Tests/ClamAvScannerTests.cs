using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Text;
using EngineeringProducts.Api.Products.Application;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace EngineeringProducts.Api.Tests;

public sealed class ClamAvScannerTests
{
    private static readonly TimeProvider Clock = TimeProvider.System;

    [Fact]
    public async Task Clean_package_returns_hash_bound_fresh_engine_evidence()
    {
        await using var server = new FakeClamServer(_ => (Version(), "stream: OK"));
        var bytes = Encoding.UTF8.GetBytes("harmless test package");
        await using var stream = new MemoryStream(bytes);
        var evidence = await Scanner(server.Port).ScanAsync(stream, CancellationToken.None);
        Assert.Equal(MalwareScanStatus.Clean, evidence.Status);
        Assert.Equal(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)).ToLowerInvariant(), evidence.Sha256);
        Assert.Equal(evidence.Sha256, evidence.Sha256AfterScan);
        Assert.StartsWith("ClamAV 1.5.5", evidence.Version);
        Assert.InRange(evidence.SignatureDateUtc!.Value, DateTimeOffset.UtcNow.AddDays(-7), DateTimeOffset.UtcNow.AddMinutes(10));
        Assert.Equal(2, server.AcceptedConnections);
    }

    [Fact]
    public async Task Infected_package_is_reported_and_not_misclassified_as_clean()
    {
        await using var server = new FakeClamServer(_ => (Version(), "stream: Test-Signature FOUND"));
        await using var stream = new MemoryStream(Encoding.UTF8.GetBytes("harmless infection-response fixture"));
        var evidence = await Scanner(server.Port).ScanAsync(stream, CancellationToken.None);
        Assert.Equal(MalwareScanStatus.Infected, evidence.Status);
        Assert.Equal("Malware signature detected.", evidence.Detail);
        Assert.Equal(2, server.AcceptedConnections);
    }

    [Fact]
    public async Task Stale_and_malformed_database_evidence_fail_closed_and_retry_once()
    {
        foreach (var version in new[] { Version(DateTimeOffset.UtcNow.AddDays(-8)), "ClamAV unknown-format" })
        {
            await using var server = new FakeClamServer(_ => (version, "stream: OK"));
            await using var stream = new MemoryStream(Encoding.UTF8.GetBytes("harmless test package"));
            var evidence = await Scanner(server.Port).ScanAsync(stream, CancellationToken.None);
            Assert.Equal(MalwareScanStatus.Unavailable, evidence.Status);
            Assert.Equal(2, server.AcceptedConnections);
        }
    }

    [Fact]
    public async Task Malformed_scan_response_fails_closed()
    {
        await using var server = new FakeClamServer(_ => (Version(), "OK"));
        await using var stream = new MemoryStream(Encoding.UTF8.GetBytes("harmless test package"));
        var evidence = await Scanner(server.Port).ScanAsync(stream, CancellationToken.None);
        Assert.Equal(MalwareScanStatus.Unavailable, evidence.Status);
        Assert.Equal(4, server.AcceptedConnections);
    }

    [Fact]
    public async Task Scanner_retries_transient_unavailable_then_accepts_clean_result()
    {
        var count = 0;
        await using var server = new FakeClamServer(_ =>
            Interlocked.Increment(ref count) == 1 ? (Version(), "stream: ERROR") : (Version(), "stream: OK"));
        await using var stream = new MemoryStream(Encoding.UTF8.GetBytes("harmless test package"));
        var evidence = await Scanner(server.Port).ScanAsync(stream, CancellationToken.None);
        Assert.Equal(MalwareScanStatus.Clean, evidence.Status);
        Assert.Equal(4, server.AcceptedConnections);
    }

    [Fact]
    public async Task Missing_scanner_configuration_is_unavailable()
    {
        var scanner = new ClamAvScanner(new ConfigurationBuilder().Build(), Clock);
        await using var stream = new MemoryStream(Encoding.UTF8.GetBytes("harmless test package"));
        Assert.Equal(MalwareScanStatus.Unavailable,
            (await scanner.ScanAsync(stream, CancellationToken.None)).Status);
    }

    [Fact]
    public async Task Unreachable_daemon_is_retried_twice_and_fails_closed()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        await using var stream = new MemoryStream(Encoding.UTF8.GetBytes("harmless test package"));
        var evidence = await Scanner(port).ScanAsync(stream, CancellationToken.None);
        Assert.Equal(MalwareScanStatus.Unavailable, evidence.Status);
    }

    private static ClamAvScanner Scanner(int port) => new(new ConfigurationBuilder().AddInMemoryCollection(
        new Dictionary<string, string?> { ["ClamAV:Host"] = "127.0.0.1", ["ClamAV:Port"] = port.ToString() }).Build(), Clock);

    private static string Version(DateTimeOffset? date = null) =>
        $"ClamAV 1.5.5/28000/{(date ?? DateTimeOffset.UtcNow).UtcDateTime.ToString("ddd MMM d HH:mm:ss yyyy", System.Globalization.CultureInfo.InvariantCulture)}";

    private sealed class FakeClamServer : IAsyncDisposable
    {
        private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
        private readonly Func<int, (string Version, string Scan)> _responses;
        private readonly Task _serve;
        private int _accepted;

        public FakeClamServer(Func<int, (string Version, string Scan)> responses)
        {
            _responses = responses;
            _listener.Start();
            Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
            _serve = ServeAsync();
        }

        public int Port { get; }
        public int AcceptedConnections => Volatile.Read(ref _accepted);

        private async Task ServeAsync()
        {
            var currentAttempt = -1;
            var responses = new Dictionary<int, (string Version, string Scan)>();
            for (var i = 0; i < 4; i++)
            {
                using var client = await _listener.AcceptTcpClientAsync();
                Interlocked.Increment(ref _accepted);
                await using var stream = client.GetStream();
                var command = await ReadCommandAsync(stream);
                if (command == "VERSION")
                {
                    currentAttempt++;
                    var versionResponse = _responses(currentAttempt);
                    responses[currentAttempt] = versionResponse;
                    await WriteResponseAsync(stream, versionResponse.Version);
                    continue;
                }

                Assert.Equal("INSTREAM", command);
                var response = responses[currentAttempt];
                while (true)
                {
                    var size = await ReadInt32Async(stream);
                    if (size == 0) break;
                    await ReadExactlyAsync(stream, new byte[size]);
                }
                await WriteResponseAsync(stream, response.Scan);
            }
        }

        public async ValueTask DisposeAsync()
        {
            _listener.Stop();
            try { await _serve.WaitAsync(TimeSpan.FromSeconds(3)); }
            catch (Exception) { }
        }

        private static async Task<string?> ReadCommandAsync(NetworkStream stream)
        {
            var result = new List<byte>();
            var buffer = new byte[1];
            while (true)
            {
                var read = await stream.ReadAsync(buffer.AsMemory(0, 1));
                if (read == 0) return null;
                if (buffer[0] == 0) return Encoding.ASCII.GetString(result.ToArray()).TrimStart('z');
                result.Add(buffer[0]);
            }
        }

        private static async Task<int> ReadInt32Async(NetworkStream stream)
        {
            var frame = new byte[4];
            await ReadExactlyAsync(stream, frame);
            return BinaryPrimitives.ReadInt32BigEndian(frame);
        }

        private static async Task ReadExactlyAsync(NetworkStream stream, byte[] buffer)
        {
            var offset = 0;
            while (offset < buffer.Length)
            {
                var read = await stream.ReadAsync(buffer.AsMemory(offset));
                if (read == 0) throw new EndOfStreamException();
                offset += read;
            }
        }

        private static async Task WriteResponseAsync(NetworkStream stream, string response)
        {
            await stream.WriteAsync(Encoding.UTF8.GetBytes(response + "\0"));
        }
    }
}
