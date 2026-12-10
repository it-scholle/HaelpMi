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
    string file, Func<Vertrauensliste?> trustList, IConfirmedDevices confirmed, Func<Geraeteverzeichnis?>? directory = null)
{
    public const int MaxDevices = 2000;
    private readonly object _lock = new();
    private Dictionary<Guid, Entry>? _entries;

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
            return new ReportResult(ReportOutcome.Rejected, Ablehnungsgrund.InhaltUngueltig);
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
            Save(entries);
            return new ReportResult(ReportOutcome.Accepted);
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
        }
        catch (JsonException)
        {
            // Eine beschädigte Datei zählt als leer; die Meldungen kommen bei den nächsten Abgleichen wieder.
        }

        return _entries;
    }

    private void Save(Dictionary<Guid, Entry> entries) =>
        JsonFileStore.Save(file, new Persisted { Envelopes = [.. entries.Values.Select(e => e.Envelope)] });

    private sealed record Entry(UpdateReport Report, byte[] Envelope);

    private sealed class Persisted
    {
        public List<byte[]> Envelopes { get; init; } = [];
    }
}

/// <param name="Confirmed">Das Gerät steht im von einem Admin bestätigten Geräteverzeichnis.</param>
public sealed record CountedReport(UpdateReport Report, bool Confirmed);
