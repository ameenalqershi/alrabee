using System.Security.Cryptography;
using AlRabee.Domain.Candidates;
using AlRabee.Infrastructure.Readiness;
using Microsoft.Extensions.Options;

namespace AlRabee.Infrastructure.Candidates;

/// <summary>Private flat namespace. The root and parent directory must be controlled by the service operator.</summary>
public sealed class CvStorage(IOptions<RuntimeDependencyOptions> options)
{
    public static string Key(Guid id) => "cv-" + id.ToString("N") + ".pdf";

    private string PathFor(Guid id)
    {
        if (!options.Value.Enabled || !Directory.Exists(options.Value.StorageRoot))
            throw new IOException("Private storage unavailable.");
        var root = new DirectoryInfo(options.Value.StorageRoot);
        if ((root.Attributes & FileAttributes.ReparsePoint) != 0) throw new IOException("Invalid private storage root.");
        return Path.Combine(root.FullName, Key(id));
    }

    public async Task WriteAsync(Guid id, byte[] bytes, CancellationToken ct)
    {
        var path = PathFor(id);
        await using var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 65536, FileOptions.Asynchronous);
        try { await file.WriteAsync(bytes, ct); await file.FlushAsync(ct); file.Flush(flushToDisk: true); }
        catch { await file.DisposeAsync(); File.Delete(path); throw; }
    }

    public async Task<byte[]?> ReadVerifiedAsync(Guid id, long expectedSize, string digest, CancellationToken ct)
    {
        if (expectedSize is <= 0 or > CvPolicy.MaximumBytes) return null;
        var path = PathFor(id);
        if (!File.Exists(path) || (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) return null;
        await using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 65536, FileOptions.Asynchronous);
        if (file.Length != expectedSize) return null;
        var bytes = new byte[(int)expectedSize];
        await file.ReadExactlyAsync(bytes, ct);
        if (file.ReadByte() != -1 || !string.Equals(Convert.ToHexString(SHA256.HashData(bytes)), digest, StringComparison.Ordinal)) return null;
        return bytes;
    }

    internal IEnumerable<string> EnumerateEntries()
    {
        var root = Path.GetDirectoryName(PathFor(Guid.Empty))!;
        return Directory.EnumerateFileSystemEntries(root, "*", new EnumerationOptions
        {
            RecurseSubdirectories = false,
            AttributesToSkip = 0,
            IgnoreInaccessible = false
        });
    }

    internal static bool TryCanonicalId(string path, out Guid id)
    {
        var name = Path.GetFileName(path);
        id = default;
        return name.Length == 39 && Guid.TryParseExact(name.AsSpan(3, 32), "N", out id) && name == Key(id);
    }

    internal bool IsOldCanonicalFile(Guid id, DateTimeOffset cutoff)
    {
        var path = PathFor(id);
        try
        {
            var info = new FileInfo(path);
            return info.Exists && (info.Attributes & (FileAttributes.ReparsePoint | FileAttributes.Directory)) == 0
                && info.LastWriteTimeUtc <= cutoff.UtcDateTime;
        }
        catch (FileNotFoundException) { return false; }
        catch (DirectoryNotFoundException) { return false; }
    }

    public void Delete(Guid id) => File.Delete(PathFor(id));
}
