using HaelpMi.Core.Vertrauen;

namespace HaelpMi.Core.UpdateDistribution;

public enum TrustListOutcome
{
    Accepted,
    Unchanged,
    Rejected,
}

public sealed record TrustListResult(TrustListOutcome Outcome, Ablehnungsgrund? Reason, bool ServiceUpdated, long Number, long Epoch);

/// <summary>
/// Nimmt die von der Kundenwurzel signierte Vertrauensliste an (aus einer Datei im Dashboard oder von einem anderen PC),
/// bewahrt die höchste auf und übergibt sie dem Update-Dienst. Die Liste im Programmordner (Installation) und die eigene Kopie im
/// Datenordner gelten gleichermaßen; es zählt die höhere. Jede Liste wird bei jedem Laden neu geprüft.
/// Der Dienst entscheidet unabhängig; auch eine schon bekannte Liste wird ihm erneut angeboten, falls die erste Übergabe scheiterte.
/// </summary>
public sealed class TrustListSync(
    Func<Vertrauensanker?> anchor,
    Func<byte[]?> installedFile,
    string ownFile,
    Func<ReadOnlyMemory<byte>, CancellationToken, Task<bool>> submitToService,
    IUpdateAudit audit)
{
    private readonly object _lock = new();

    /// <summary>Die höchste gültige Liste und ihre Original-Bytes.</summary>
    public (Vertrauensliste List, byte[] Bytes)? Current()
    {
        lock (_lock)
        {
            return Load();
        }
    }

    public Vertrauensliste? CurrentList() => Current()?.List;

    public byte[]? CurrentBytes() => Current()?.Bytes;

    /// <summary>Prüft eine Liste, ohne sie zu übernehmen (Vorschau im Dashboard, bevor „Liste einlesen“ bedienbar wird).</summary>
    public TrustListResult Check(ReadOnlyMemory<byte> bytes)
    {
        if (anchor() is not { } trustAnchor)
        {
            return new TrustListResult(TrustListOutcome.Rejected, Ablehnungsgrund.AusweisUngueltig, false, 0, 0);
        }

        lock (_lock)
        {
            var known = Load();
            var checkedList = Vertrauensliste.Pruefe(bytes, trustAnchor, known?.List);
            if (!checkedList.Gueltig)
            {
                return new TrustListResult(TrustListOutcome.Rejected, checkedList.Grund, false, known?.List.Nummer ?? 0, known?.List.Epoche ?? 0);
            }

            var unchanged = ReferenceEquals(checkedList.Wert, known?.List);
            return new TrustListResult(
                unchanged ? TrustListOutcome.Unchanged : TrustListOutcome.Accepted, null, false, checkedList.Wert.Nummer, checkedList.Wert.Epoche);
        }
    }

    public async Task<TrustListResult> AcceptAsync(ReadOnlyMemory<byte> bytes, CancellationToken ct)
    {
        if (anchor() is not { } trustAnchor)
        {
            return new TrustListResult(TrustListOutcome.Rejected, Ablehnungsgrund.AusweisUngueltig, false, 0, 0);
        }

        Vertrauensliste list;
        TrustListOutcome outcome;
        lock (_lock)
        {
            var known = Load();
            var checkedList = Vertrauensliste.Pruefe(bytes, trustAnchor, known?.List);
            if (!checkedList.Gueltig)
            {
                audit.Record("update.trustlist.rejected", "-", checkedList.Grund.ToString()!);
                return new TrustListResult(TrustListOutcome.Rejected, checkedList.Grund, false, known?.List.Nummer ?? 0, known?.List.Epoche ?? 0);
            }

            list = checkedList.Wert;
            outcome = ReferenceEquals(list, known?.List) ? TrustListOutcome.Unchanged : TrustListOutcome.Accepted;
            if (outcome == TrustListOutcome.Accepted)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ownFile)!);
                File.WriteAllBytes(ownFile + ".neu", bytes.ToArray());
                File.Move(ownFile + ".neu", ownFile, overwrite: true);
                var epochRaised = known is null || list.Epoche > known.Value.List.Epoche;
                audit.Record(epochRaised && known is not null ? "update.trustlist.revocation" : "update.trustlist.accepted", $"{list.Epoche}.{list.Nummer}", "OK");
            }
        }

        var handedOver = await submitToService(bytes.ToArray(), ct);
        if (!handedOver)
        {
            audit.Record("update.trustlist.service-handover-failed", $"{list.Epoche}.{list.Nummer}", "Dienst");
        }

        return new TrustListResult(outcome, null, handedOver, list.Nummer, list.Epoche);
    }

    private (Vertrauensliste List, byte[] Bytes)? Load()
    {
        if (anchor() is not { } trustAnchor)
        {
            return null;
        }

        (Vertrauensliste List, byte[] Bytes)? best = null;
        foreach (var bytes in new[] { installedFile(), ReadOwn() })
        {
            if (bytes is null)
            {
                continue;
            }

            var result = Vertrauensliste.Pruefe(bytes, trustAnchor, best?.List);
            if (result.Gueltig && !ReferenceEquals(result.Wert, best?.List))
            {
                best = (result.Wert, bytes);
            }
        }

        return best;
    }

    private byte[]? ReadOwn()
    {
        try
        {
            return File.Exists(ownFile) ? File.ReadAllBytes(ownFile) : null;
        }
        catch (IOException)
        {
            return null;
        }
    }
}
