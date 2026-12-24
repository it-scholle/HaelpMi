using System.Text.Json;
using HaelpMi.Core.Storage;
using HaelpMi.Core.Vertrauen;

namespace HaelpMi.Core.UpdateDistribution;

/// <summary>Welche Geräte im von einem Admin bestätigten Geräteverzeichnis stehen. Nur sie zählen in den Update-Wellen.</summary>
public interface IConfirmedDevices
{
    bool IsConfirmed(Guid deviceId);

    /// <summary>Zahl der bestätigten PCs im Geräteverzeichnis; 0 heißt unbekannt.</summary>
    int Count { get; }
}

public enum ReportOutcome
{
    Accepted,
    Rejected,
    Replay,
    WrongSender,
    NoTrustList,
    TooMany,
}

public sealed record ReportResult(ReportOutcome Outcome, Ablehnungsgrund? Reason = null);

/// <summary>
/// Gesammelte, signierte Update-Meldungen: je Gerät die jüngste. Auf Admin-PCs kommen sie per Meldung an, auf allen PCs holt sie
/// <see cref="UpdateCoordinator"/> von dort ab und prüft jede einzeln selbst. Auch beim Laden von der Platte wird jede Meldung
/// erneut geprüft. Ungeprüfte Geräte werden angezeigt, aber nie in den Wellen gezählt.
/// </summary>
public sealed class ReportBook(
    string file, Func<Vertrauensliste?> trustList, IConfirmedDevices confirmed, Func<Geraeteverzeichnis?>? directory = null,
    Func<UpdateStart, bool>? startAllowed = null, TimeProvider? clock = null)
{
    public const int MaxDevices = 2000;
    private readonly object _lock = new();
    private Dictionary<Guid, Entry>? _entries;

    // Getrennt von den Ergebnissen: Beginn-Meldungen zählen nicht in Wellen und Anhalten und werden nicht weitergegeben.
    private readonly Dictionary<Guid, StartEntry> _starts = [];

    public ReportResult Accept(ReadOnlyMemory<byte> envelope)
    {
        if (trustList() is not { } list)
        {
            return new ReportResult(ReportOutcome.NoTrustList);
        }

        var verified = UmschlagPruefer.Pruefe(envelope, UmschlagArt.Updatemeldung, list, directory?.Invoke());
        if (!verified.Gueltig)
        {
            return new ReportResult(ReportOutcome.Rejected, verified.Grund);
        }

        var report = UpdateReport.Parse(verified.Wert.Inhalt.Span);
        if (report is null)
        {
            return UpdateStart.Parse(verified.Wert.Inhalt.Span) is { } start
                ? AcceptStart(start, verified.Wert.Unterzeichner.GeraeteId, envelope)
                : new ReportResult(ReportOutcome.Rejected, Ablehnungsgrund.InhaltUngueltig);
        }

        if (report.DeviceId != verified.Wert.Unterzeichner.GeraeteId)
        {
            return new ReportResult(ReportOutcome.WrongSender);
        }

        lock (_lock)
        {
            var entries = Entries();
            if (entries.TryGetValue(report.DeviceId, out var known) && known.Report.Sequence >= report.Sequence)
            {
                return new ReportResult(ReportOutcome.Replay);
            }

            if (known is null && entries.Count >= MaxDevices)
            {
                return new ReportResult(ReportOutcome.TooMany);
            }

            entries[report.DeviceId] = new Entry(report, envelope.ToArray());
            if (_starts.TryGetValue(report.DeviceId, out var started) && started.Start.Sequence <= report.Sequence)
            {
                _starts.Remove(report.DeviceId);
            }

            Save(entries);
            return new ReportResult(ReportOutcome.Accepted);
        }
    }

    private ReportResult AcceptStart(UpdateStart start, Guid signer, ReadOnlyMemory<byte> envelope)
    {
        if (start.DeviceId != signer)
        {
            return new ReportResult(ReportOutcome.WrongSender);
        }

        if (startAllowed is not null && !startAllowed(start))
        {
            return new ReportResult(ReportOutcome.Rejected, Ablehnungsgrund.GeltungsbereichFremd);
        }

        lock (_lock)
        {
            var entries = Entries();
            if (entries.TryGetValue(start.DeviceId, out var result) && result.Report.Sequence >= start.Sequence
                || _starts.TryGetValue(start.DeviceId, out var known) && !IsNewer(start, known.Start))
            {
                return new ReportResult(ReportOutcome.Replay);
            }

            if (!_starts.ContainsKey(start.DeviceId) && _starts.Count >= MaxDevices)
            {
                return new ReportResult(ReportOutcome.TooMany);
            }

            _starts[start.DeviceId] = new StartEntry(start, envelope.ToArray(), (clock ?? TimeProvider.System).GetUtcNow());
            Save(entries);
            return new ReportResult(ReportOutcome.Accepted);
        }
    }

    private static bool IsNewer(UpdateStart start, UpdateStart known) =>
        (start.Sequence, start.Attempt, start.Aborted).CompareTo((known.Sequence, known.Attempt, known.Aborted)) > 0;

    /// <summary>Der offene Beginn eines Geräts: weder durch ein Ergebnis abgelöst noch abgebrochen. Sonst <c>null</c>.</summary>
    public OpenStart? StartFor(Guid deviceId)
    {
        lock (_lock)
        {
            Entries();
            return _starts.TryGetValue(deviceId, out var entry) && !entry.Start.Aborted
                ? new OpenStart(entry.Start, entry.ReceivedAt)
                : null;
        }
    }

    /// <summary>Zahl der bestätigten PCs; Grundlage der Prozent-Schwelle beim Anhalten (<see cref="WavePolicy.HaltThreshold"/>).</summary>
    public int ConfirmedDevices => confirmed.Count;

    /// <summary>Alle noch gültigen Meldungen. Gezählt wird nur, was <see cref="IConfirmedDevices"/> bestätigt.</summary>
    public IReadOnlyList<CountedReport> Reports()
    {
        lock (_lock)
        {
            return [.. Entries().Values.Select(e => new CountedReport(e.Report, confirmed.IsConfirmed(e.Report.DeviceId)))];
        }
    }

    public CountedReport? For(Guid deviceId) => Reports().FirstOrDefault(r => r.Report.DeviceId == deviceId);

    /// <summary>Die Meldungen im Original, zur Weitergabe an andere PCs, die sie selbst prüfen. Höchstens <paramref name="max"/> Stück.</summary>
    public IReadOnlyList<byte[]> Envelopes(int max)
    {
        lock (_lock)
        {
            return [.. Entries().Values.OrderByDescending(e => e.Report.Sequence).Take(max).Select(e => e.Envelope)];
        }
    }

    public long NextSequence(Guid deviceId)
    {
        lock (_lock)
        {
            return Entries().TryGetValue(deviceId, out var known) ? known.Report.Sequence + 1 : 1;
        }
    }

    private Dictionary<Guid, Entry> Entries()
    {
        if (_entries is not null)
        {
            return _entries;
        }

        _entries = [];
        try
        {
            var stored = JsonFileStore.Load<Persisted>(file);
            if (stored is null || trustList() is not { } list)
            {
                return _entries;
            }

            foreach (var envelope in stored.Envelopes)
            {
                var verified = UmschlagPruefer.Pruefe(envelope, UmschlagArt.Updatemeldung, list, directory?.Invoke());
                var report = verified.Gueltig ? UpdateReport.Parse(verified.Wert.Inhalt.Span) : null;
                if (report is not null && report.DeviceId == verified.Wert!.Unterzeichner.GeraeteId
                    && (!_entries.TryGetValue(report.DeviceId, out var known) || known!.Report.Sequence < report.Sequence))
                {
                    _entries[report.DeviceId] = new Entry(report, envelope);
                }
            }

            foreach (var saved in stored.Starts)
            {
                var verified = UmschlagPruefer.Pruefe(saved.Envelope, UmschlagArt.Updatemeldung, list, directory?.Invoke());
                var start = verified.Gueltig ? UpdateStart.Parse(verified.Wert.Inhalt.Span) : null;
                if (start is not null && start.DeviceId == verified.Wert!.Unterzeichner.GeraeteId
                    && (!_entries.TryGetValue(start.DeviceId, out var result) || result.Report.Sequence < start.Sequence))
                {
                    _starts[start.DeviceId] = new StartEntry(start, saved.Envelope, saved.ReceivedAt);
                }
            }
        }
        catch (JsonException)
        {
            // Eine beschädigte Datei zählt als leer; die Meldungen kommen bei den nächsten Abgleichen wieder.
        }

        return _entries;
    }

    private void Save(Dictionary<Guid, Entry> entries) =>
        JsonFileStore.Save(file, new Persisted
        {
            Envelopes = [.. entries.Values.Select(e => e.Envelope)],
            Starts = [.. _starts.Values.Select(s => new SavedStart { Envelope = s.Envelope, ReceivedAt = s.ReceivedAt })],
        });

    private sealed record Entry(UpdateReport Report, byte[] Envelope);

    private sealed record StartEntry(UpdateStart Start, byte[] Envelope, DateTimeOffset ReceivedAt);

    private sealed class Persisted
    {
        public List<byte[]> Envelopes { get; init; } = [];

        public List<SavedStart> Starts { get; init; } = [];
    }

    private sealed class SavedStart
    {
        public byte[] Envelope { get; init; } = [];

        public DateTimeOffset ReceivedAt { get; init; }
    }
}

/// <param name="ReceivedAt">Zeitpunkt des Empfangs nach der Uhr dieses PCs; ab ihm läuft die Frist ohne Rückmeldung.</param>
public sealed record OpenStart(UpdateStart Start, DateTimeOffset ReceivedAt);

/// <param name="Confirmed">Das Gerät steht im von einem Admin bestätigten Geräteverzeichnis.</param>
public sealed record CountedReport(UpdateReport Report, bool Confirmed);
