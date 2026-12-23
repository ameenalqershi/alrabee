using System.Text;
using AlRabee.Application.Candidates;
using AlRabee.Domain.Candidates;

namespace AlRabee.Infrastructure.Candidates;

/// <summary>
/// Local development stand-in for clamd. It is registered only when the host environment is
/// Development and CvScanner:DevelopmentHeuristic is true; production always uses ClamAV and fails closed.
/// It accepts well-formed PDF payloads and reports the EICAR test signature as infected.
/// </summary>
public sealed class DevelopmentCvScanner : ICvScanner
{
    private static readonly byte[] Eicar = Encoding.ASCII.GetBytes("EICAR-STANDARD-ANTIVIRUS-TEST-FILE");

    public Task<CvScanOutcome> ScanAsync(ReadOnlyMemory<byte> content, CancellationToken ct)
    {
        if (content.Length is <= 0 or > CvPolicy.MaximumBytes) return Task.FromResult(CvScanOutcome.Unavailable);
        var span = content.Span;
        if (span.IndexOf(Eicar) >= 0) return Task.FromResult(CvScanOutcome.Infected);
        return Task.FromResult(span.StartsWith("%PDF-"u8) ? CvScanOutcome.Clean : CvScanOutcome.Infected);
    }
}
