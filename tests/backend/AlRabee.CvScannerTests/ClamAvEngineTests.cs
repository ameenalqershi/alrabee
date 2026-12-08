using System.Text;
using AlRabee.Application.Candidates;
using AlRabee.Infrastructure.Candidates;
using Microsoft.Extensions.Options;

namespace AlRabee.CvScannerTests;

public sealed class ClamAvEngineTests
{
    [Theory]
    [InlineData(false, CvScanOutcome.Clean)]
    [InlineData(true, CvScanOutcome.Infected)]
    public async Task Actual_clamd_engine_detects_only_the_synthetic_test_signature(bool marked, CvScanOutcome expected)
    {
        var port = int.Parse(Environment.GetEnvironmentVariable("ALRABEE_CLAMD_TEST_PORT")
            ?? throw new InvalidOperationException("Run isolated ClamAV qualification."));
        var scanner = new ClamAvCvScanner(Options.Create(new CvScannerOptions
        { Enabled = true, Host = "127.0.0.1", Port = port }));
        var content = marked ? "ALRABEE_CV_SCANNER_SYNTHETIC_TEST_MARKER_2026" : "Harmless synthetic CV qualification";
        // Build a small structurally valid one-page PDF with a text content stream.
        using var pdf = new MemoryStream();
        void Write(string value) => pdf.Write(Encoding.ASCII.GetBytes(value));
        var offsets = new List<long> { 0 };
        void Object(string value)
        {
            offsets.Add(pdf.Position);
            Write($"{offsets.Count - 1} 0 obj\n{value}\nendobj\n");
        }
        Write("%PDF-1.4\n");
        Object("<< /Type /Catalog /Pages 2 0 R >>");
        Object("<< /Type /Pages /Kids [3 0 R] /Count 1 >>");
        Object("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 300 300] /Resources << /Font << /F1 4 0 R >> >> /Contents 5 0 R >>");
        Object("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>");
        var commands = $"BT /F1 10 Tf 20 250 Td ({content}) Tj ET\n";
        Object($"<< /Length {Encoding.ASCII.GetByteCount(commands)} >>\nstream\n{commands}endstream");
        var xref = pdf.Position;
        Write($"xref\n0 {offsets.Count}\n0000000000 65535 f \n");
        foreach (var offset in offsets.Skip(1))
            Write($"{offset:D10} 00000 n \n");
        Write($"trailer\n<< /Size {offsets.Count} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");
        Assert.Equal(expected, await scanner.ScanAsync(pdf.ToArray(), default));
    }
}
