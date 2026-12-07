using AlRabee.Infrastructure.Readiness;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

namespace AlRabee.UnitTests.Infrastructure;

public sealed class PrivateStorageReadinessTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "alrabee-probe-" + Guid.NewGuid().ToString("N"));

    [Fact]
    public async Task Writable_storage_is_healthy_and_probe_leaves_no_files()
    {
        Directory.CreateDirectory(_root);
        var check = Create();
        var result = await check.CheckHealthAsync(new HealthCheckContext());
        Assert.Equal(HealthStatus.Healthy, result.Status);
        Assert.Empty(Directory.EnumerateFileSystemEntries(_root));
    }

    [Fact]
    public async Task Missing_storage_is_unhealthy_without_creating_directory()
    {
        var result = await Create().CheckHealthAsync(new HealthCheckContext());
        Assert.Equal(HealthStatus.Unhealthy, result.Status);
        Assert.False(Directory.Exists(_root));
    }

    [Fact]
    public async Task Concurrent_probes_do_not_conflict_or_leave_files()
    {
        Directory.CreateDirectory(_root);
        var check = Create();
        var results = await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => check.CheckHealthAsync(new HealthCheckContext())));
        Assert.All(results, result => Assert.Equal(HealthStatus.Healthy, result.Status));
        Assert.Empty(Directory.EnumerateFileSystemEntries(_root));
    }

    [Fact]
    public async Task Cancellation_is_not_reported_as_healthy()
    {
        Directory.CreateDirectory(_root);
        using var source = new CancellationTokenSource();
        source.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            Create().CheckHealthAsync(new HealthCheckContext(), source.Token));
        Assert.Empty(Directory.EnumerateFileSystemEntries(_root));
    }

    [Fact]
    public async Task Disabled_storage_is_healthy_without_touching_files()
    {
        var check = new PrivateStorageReadinessCheck(Options.Create(new RuntimeDependencyOptions { StorageRoot = _root }));
        Assert.Equal(HealthStatus.Healthy, (await check.CheckHealthAsync(new HealthCheckContext())).Status);
        Assert.False(Directory.Exists(_root));
    }

    private PrivateStorageReadinessCheck Create() => new(Options.Create(new RuntimeDependencyOptions { Enabled = true, StorageRoot = _root }));

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }
}
