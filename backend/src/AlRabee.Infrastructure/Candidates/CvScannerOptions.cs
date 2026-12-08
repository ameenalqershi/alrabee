namespace AlRabee.Infrastructure.Candidates;

public sealed class CvScannerOptions
{
    public const string SectionName = "CvScanner";
    public bool Enabled { get; init; }
    public string Host { get; init; } = "";
    public int Port { get; init; } = 3310;
    public bool IsValid() => !Enabled || (!string.IsNullOrWhiteSpace(Host) && Port is > 0 and <= 65535);
}
