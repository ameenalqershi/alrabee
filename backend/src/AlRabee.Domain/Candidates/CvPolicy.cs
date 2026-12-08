namespace AlRabee.Domain.Candidates;

public static class CvPolicy
{
    public const int MaximumBytes = 5 * 1024 * 1024;
    public const int MaximumDocuments = 10;

    public static bool ValidName(string? name) =>
        name is { Length: > 4 and <= 120 } &&
        name.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase) &&
        !name.Any(c => char.IsControl(c) || c is '/' or '\\' or ':' or '"' || char.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.Format) &&
        !string.IsNullOrWhiteSpace(name[..^4]);

    // This is a preliminary type check, NOT a malware or PDF parser.
    public static bool LooksLikePdf(ReadOnlySpan<byte> data) =>
        data.Length is >= 8 and <= MaximumBytes && data.StartsWith("%PDF-"u8);
}
