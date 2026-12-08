using System.Buffers.Binary;
using System.Net.Sockets;
using System.Text;
using AlRabee.Application.Candidates;
using AlRabee.Domain.Candidates;
using Microsoft.Extensions.Options;

namespace AlRabee.Infrastructure.Candidates;

/// <summary>Clamd INSTREAM on a trusted private network. Unknown responses and outages fail closed.</summary>
public sealed class ClamAvCvScanner(IOptions<CvScannerOptions> options) : ICvScanner
{
    public async Task<CvScanOutcome> ScanAsync(ReadOnlyMemory<byte> content, CancellationToken ct)
    {
        if (!options.Value.Enabled || content.Length is <= 0 or > CvPolicy.MaximumBytes) return CvScanOutcome.Unavailable;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        try
        {
            using var client = new TcpClient();
            await client.ConnectAsync(options.Value.Host, options.Value.Port, timeout.Token);
            await using var stream = client.GetStream();
            await stream.WriteAsync("zINSTREAM\0"u8.ToArray(), timeout.Token);
            var length = new byte[4];
            for (var offset = 0; offset < content.Length;)
            {
                var count = Math.Min(65536, content.Length - offset);
                BinaryPrimitives.WriteInt32BigEndian(length, count);
                await stream.WriteAsync(length, timeout.Token);
                await stream.WriteAsync(content.Slice(offset, count), timeout.Token);
                offset += count;
            }
            Array.Clear(length);
            await stream.WriteAsync(length, timeout.Token);
            var reply = new List<byte>();
            var one = new byte[1];
            while (reply.Count < 4096 && await stream.ReadAsync(one, timeout.Token) == 1)
            {
                if (one[0] == 0)
                {
                    var response = Encoding.ASCII.GetString(reply.ToArray());
                    return response == "stream: OK" ? CvScanOutcome.Clean :
                        response.StartsWith("stream: ", StringComparison.Ordinal) && response.EndsWith(" FOUND", StringComparison.Ordinal)
                        ? CvScanOutcome.Infected : CvScanOutcome.Unavailable;
                }
                reply.Add(one[0]);
            }
            return CvScanOutcome.Unavailable;
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { return CvScanOutcome.Unavailable; }
        catch (Exception e) when (e is SocketException or IOException) { return CvScanOutcome.Unavailable; }
    }
}
