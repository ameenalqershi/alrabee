using AlRabee.Infrastructure.Candidates;

namespace AlRabee.Infrastructure.Privacy;

/// <summary>Process-local bounded traversal. Only the worker owns this enumerator.
/// No ordering assumption, no materialization of the entire directory.</summary>
public sealed class OrphanScanCursor : IDisposable
{
    private readonly object gate = new();
    private IEnumerator<string>? entries;
    private bool disposed;

    public IReadOnlyList<Guid> Take(CvStorage storage, int limit, CancellationToken ct)
    {
        if (limit is < 1 or > 5000) throw new ArgumentOutOfRangeException(nameof(limit));
        lock (gate)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            try
            {
                entries ??= storage.EnumerateEntries().GetEnumerator();
                var ids = new List<Guid>();
                for (int i = 0; i < limit; i++)
                {
                    ct.ThrowIfCancellationRequested();
                    if (!entries.MoveNext()) { Reset(); break; }
                    if (CvStorage.TryCanonicalId(entries.Current, out var id)) ids.Add(id);
                }
                return ids;
            }
            catch { Reset(); throw; }
        }
    }

    private void Reset() { entries?.Dispose(); entries = null; }
    public void Dispose() { lock (gate) { disposed = true; Reset(); } }
}
