namespace HaelpMi.Core.UpdateDistribution;

/// <summary>
/// Wiederholt den Abgleich, solange noch kein anderer Admin-PC geantwortet hat: bei jedem Lebenszeichen eines Admin-PCs, beim
/// geöffneten Dashboard und in festem Abstand. Mit der ersten Antwort endet das. Es läuft höchstens ein Abgleich; ein Lebenszeichen
/// während eines Laufs führt zu genau einem weiteren, weil der PC beim Start des Laufs noch nicht geantwortet haben kann.
/// </summary>
public sealed class ReconcileTrigger(
    ReconcileState state, Func<CancellationToken, Task<ReconcileSummary>> reconcile, TimeProvider clock, TimeSpan userInterval)
{
    private readonly object _lock = new();
    private Task<ReconcileSummary?>? _running;
    private bool _again;
    private DateTimeOffset _lastStart = DateTimeOffset.MinValue;

    /// <summary>Ein Admin-PC hat sich gemeldet.</summary>
    /// <returns>Das Ergebnis des Laufs, <c>null</c>, wenn nichts zu tun war.</returns>
    public Task<ReconcileSummary?> OnAdminSeenAsync(CancellationToken ct) => Start(again: true, ct);

    /// <summary>Das Dashboard liest den Stand; wegen dessen regelmäßigem Neuladen nur in Abständen.</summary>
    public Task<ReconcileSummary?> OnUserActivityAsync(CancellationToken ct)
    {
        lock (_lock)
        {
            if (clock.GetUtcNow() - _lastStart < userInterval)
            {
                return Task.FromResult<ReconcileSummary?>(null);
            }
        }

        return Start(again: false, ct);
    }

    /// <summary>Der Abgleich beim Start: immer, auch wenn kein anderer Admin-PC bekannt ist.</summary>
    public Task<ReconcileSummary?> StartupAsync(CancellationToken ct) => Start(again: false, ct);

    /// <summary>Fängt den Fall ab, dass das Lebenszeichen ausblieb oder kam, bevor die Gegenstelle antworten konnte.</summary>
    /// <returns>Das Ergebnis des Laufs, der den Abgleich geschafft hat; <c>null</c>, wenn das ein anderer Anlass war.</returns>
    public async Task<ReconcileSummary?> RetryUntilSyncedAsync(TimeSpan interval, CancellationToken ct)
    {
        while (!state.IsSynced)
        {
            await Task.Delay(interval, clock, ct);
            if (await Start(again: false, ct) is { Synced: true } summary)
            {
                return summary;
            }
        }

        return null;
    }

    private Task<ReconcileSummary?> Start(bool again, CancellationToken ct)
    {
        lock (_lock)
        {
            if (state.IsSynced)
            {
                return Task.FromResult<ReconcileSummary?>(null);
            }

            if (_running is not null)
            {
                _again |= again;
                return Task.FromResult<ReconcileSummary?>(null);
            }

            return _running = RunAsync(ct);
        }
    }

    private async Task<ReconcileSummary?> RunAsync(CancellationToken ct)
    {
        await Task.Yield();
        var adopted = 0;
        try
        {
            while (true)
            {
                lock (_lock)
                {
                    _again = false;
                    _lastStart = clock.GetUtcNow();
                }

                var summary = await reconcile(ct);
                adopted += summary.Adopted;
                lock (_lock)
                {
                    if (!_again || summary.Synced)
                    {
                        _running = null;
                        return summary with { Adopted = adopted };
                    }
                }
            }
        }
        catch
        {
            // Ein Fehler darf den PC nicht dauerhaft in „wird abgeglichen“ lassen; der nächste Anlass versucht es erneut.
            state.MarkAlone();
            lock (_lock)
            {
                _running = null;
            }

            throw;
        }
    }
}
