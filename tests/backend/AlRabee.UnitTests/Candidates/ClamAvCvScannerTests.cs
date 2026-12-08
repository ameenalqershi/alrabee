using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Text;
using AlRabee.Application.Candidates;
using AlRabee.Infrastructure.Candidates;
using Microsoft.Extensions.Options;

namespace AlRabee.UnitTests.Candidates;

public sealed class ClamAvCvScannerTests
{
    [Theory]
    [InlineData("stream: OK", CvScanOutcome.Clean)]
    [InlineData("stream: Test-Signature FOUND", CvScanOutcome.Infected)]
    [InlineData("stream: Size limit ERROR", CvScanOutcome.Unavailable)]
    [InlineData("unexpected OK", CvScanOutcome.Unavailable)]
    public async Task Scanner_sends_actual_bounded_stream_and_fails_closed_on_unknown_reply(string reply, CvScanOutcome expected)
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var bytes = "%PDF-1.7 synthetic"u8.ToArray();
        async Task Serve()
        {
            using var client = await listener.AcceptTcpClientAsync(timeout.Token);
            await using var stream = client.GetStream();
            var command = new byte[10];
            await stream.ReadExactlyAsync(command, timeout.Token);
            Assert.Equal("zINSTREAM\0", Encoding.ASCII.GetString(command));
            var length = new byte[4];
            await stream.ReadExactlyAsync(length, timeout.Token);
            Assert.Equal(bytes.Length, BinaryPrimitives.ReadInt32BigEndian(length));
            var payload = new byte[bytes.Length];
            await stream.ReadExactlyAsync(payload, timeout.Token);
            Assert.Equal(bytes, payload);
            await stream.ReadExactlyAsync(length, timeout.Token);
            Assert.Equal(0, BinaryPrimitives.ReadInt32BigEndian(length));
            await stream.WriteAsync(Encoding.ASCII.GetBytes(reply + "\0"), timeout.Token);
        }
        var server = Serve();
        var scanner = new ClamAvCvScanner(Options.Create(new CvScannerOptions
        { Enabled = true, Host = "127.0.0.1", Port = ((IPEndPoint)listener.LocalEndpoint).Port }));
        Assert.Equal(expected, await scanner.ScanAsync(bytes, timeout.Token));
        await server;
    }

    [Fact]
    public async Task Disabled_scanner_never_marks_file_clean()
    {
        var scanner = new ClamAvCvScanner(Options.Create(new CvScannerOptions()));
        Assert.Equal(CvScanOutcome.Unavailable, await scanner.ScanAsync("%PDF-1.7"u8.ToArray(), default));
    }
}
