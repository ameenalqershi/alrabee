using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

namespace AlRabee.Infrastructure.Readiness;

public sealed class PrivateStorageReadinessCheck(IOptions<RuntimeDependencyOptions> options) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!options.Value.Enabled)
            return HealthCheckResult.Healthy("Storage checks disabled.");
        var root = options.Value.StorageRoot;
        if (!Directory.Exists(root))
            return HealthCheckResult.Unhealthy("Private storage directory unavailable.");

        // Use a unique, exclusive temporary file. DeleteOnClose prevents leftovers even on cancellation.
        var path = Path.Combine(root, ".readiness-" + Guid.NewGuid().ToString("N"));
        try
        {
            await using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 4096,
                FileOptions.Asynchronous | FileOptions.DeleteOnClose);
            byte[] marker = [0x41, 0x52];
            await stream.WriteAsync(marker, cancellationToken);
            await stream.FlushAsync(cancellationToken);
            stream.Position = 0;
            var actual = new byte[marker.Length];
            await stream.ReadExactlyAsync(actual, cancellationToken);
            return actual.AsSpan().SequenceEqual(marker)
                ? HealthCheckResult.Healthy()
                : HealthCheckResult.Unhealthy("Private storage integrity probe failed.");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return HealthCheckResult.Unhealthy("Private storage unavailable.");
        }
    }
}
