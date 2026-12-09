using AlRabee.Infrastructure.Candidates;
using AlRabee.Infrastructure.Privacy;
using AlRabee.Infrastructure.Readiness;
using Microsoft.Extensions.Options;

namespace AlRabee.UnitTests.Infrastructure;

public sealed class OrphanScanCursorTests
{
    [Fact]
    public void Traversal_bounds_raw_entries_and_progresses_without_order_assumptions()
    {
        var root = Directory.CreateTempSubdirectory("alrabee-cursor-");
        try
        {
            var storage = new CvStorage(Options.Create(new RuntimeDependencyOptions { Enabled = true, StorageRoot = root.FullName }));
            var ids = Enumerable.Range(0, 5).Select(_ => Guid.NewGuid()).ToArray();
            foreach (var id in ids) File.WriteAllText(Path.Combine(root.FullName, CvStorage.Key(id)), "synthetic");
            for (var i = 0; i < 7; i++) File.WriteAllText(Path.Combine(root.FullName, $"other-{i}"), "synthetic");
            Directory.CreateDirectory(Path.Combine(root.FullName, "ignored-directory"));
            using var cursor = new OrphanScanCursor();
            var seen = new List<Guid>();
            // 13 total entries: a limit of one consumes exactly one raw entry per call.
            for (var i = 0; i < 13; i++)
            {
                var batch = cursor.Take(storage, 1, default);
                Assert.True(batch.Count <= 1);
                seen.AddRange(batch);
            }
            Assert.Equal(ids.Order(), seen.Order());
            Assert.Empty(cursor.Take(storage, 1, default)); // EOF resets for the next full pass
            var second = new List<Guid>();
            for (var i = 0; i < 5; i++) second.AddRange(cursor.Take(storage, 3, default));
            Assert.Equal(ids.Order(), second.Order());
            Assert.Throws<ArgumentOutOfRangeException>(() => cursor.Take(storage, 0, default));
            Assert.Throws<ArgumentOutOfRangeException>(() => cursor.Take(storage, 5001, default));
        }
        finally { root.Delete(true); }
    }

    [Fact]
    public void Cancelled_traversal_restarts_and_disposed_cursor_rejects_use()
    {
        var root = Directory.CreateTempSubdirectory("alrabee-cursor-");
        try
        {
            var storage = new CvStorage(Options.Create(new RuntimeDependencyOptions { Enabled = true, StorageRoot = root.FullName }));
            var id = Guid.NewGuid();
            File.WriteAllText(Path.Combine(root.FullName, CvStorage.Key(id)), "synthetic");
            using var cursor = new OrphanScanCursor();
            Assert.Equal(id, Assert.Single(cursor.Take(storage, 1, default)));
            using var cancelled = new CancellationTokenSource(); cancelled.Cancel();
            Assert.Throws<OperationCanceledException>(() => cursor.Take(storage, 1, cancelled.Token));
            Assert.Equal(id, Assert.Single(cursor.Take(storage, 1, default)));
            cursor.Dispose();
            Assert.Throws<ObjectDisposedException>(() => cursor.Take(storage, 1, default));
        }
        finally { root.Delete(true); }
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(5000, true)]
    [InlineData(5001, false)]
    public void Scan_limit_is_validated(int size, bool expected)
        => Assert.Equal(expected, new PrivacyRetentionOptions { OrphanScanLimit = size }.Valid());
}
