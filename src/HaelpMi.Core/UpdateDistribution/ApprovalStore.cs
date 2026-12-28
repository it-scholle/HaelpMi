using System.Security.Cryptography;
using System.Text.Json;
using HaelpMi.Core.Storage;
using HaelpMi.Core.UpdateService;
using HaelpMi.Core.Vertrauen;

namespace HaelpMi.Core.UpdateDistribution;

public enum OfferOutcome
{
    Accepted,
    Unchanged,
    Rejected,
    NoTrustList,
}

/// <param name="Conflict">Zwei verschiedene Freigaben mit gleichem Stand (zwei Admins gleichzeitig); eine wurde deterministisch gewählt.</param>
public sealed record OfferResult(OfferOutcome Outcome, Ablehnungsgrund? Reason = null, bool Conflict = false)
{
    public bool Ok => Outcome is OfferOutcome.Accepted or OfferOutcome.Unchanged;
}

public sealed record StoredApproval(VerifiedApproval Verified, byte[] Envelope)
{
    public UpdateApproval Approval => Verified.Approval;

    public string ContentSha256 => Convert.ToHexStringLower(Verified.ContentSha256);
}

/// <summary>
/// Die höchste gültige Freigabe auf diesem PC. Jede Freigabe wird beim Annehmen <b>und</b> bei jedem Lesen gegen die geltende
/// Vertrauensliste geprüft, weil der Datenordner für normale Nutzer beschreibbar ist. Eine Freigabe aus einer älteren Epoche gilt
/// nicht mehr, bleibt aber als Vorlage zum Neusignieren erhalten.
/// Bei gleichem Stand und anderem Inhalt (zwei Admins geben gleichzeitig frei) gewinnt der kleinere Inhalts-Hash, damit alle
/// Geräte zum selben Ergebnis kommen; das Dashboard zeigt den Widerspruch an.
/// </summary>
public sealed class ApprovalStore(string file, Func<Vertrauensliste?> trustList, Func<Guid> ownDeviceId, IUpdateAudit? audit = null)
{
    private readonly object _lock = new();
    private readonly IUpdateAudit _audit = audit ?? NullUpdateAudit.Instance;

    /// <summary>Zwei gleich alte, verschiedene Freigaben sind aufeinandergetroffen (gespeicherte, abgelehnte); nur für die Anzeige.</summary>
    public event Action<UpdateApproval, UpdateApproval>? Conflicted;

    /// <summary>Höchster je angenommener Stand, auch wenn die Freigabe selbst inzwischen nicht mehr gilt.</summary>
    public FreigabeStand? Highest
    {
        get
        {
            lock (_lock)
            {
                return Load() is { Epoch: > 0 } data ? new FreigabeStand(data.Epoch, data.Number, data.Stopped) : null;
            }
        }
    }

    /// <summary>Die geltende Freigabe oder <c>null</c> (keine, Datei verfälscht oder Epoche veraltet).</summary>
    public StoredApproval? Current()
    {
        lock (_lock)
        {
            return CurrentUnlocked();
        }
    }

    /// <summary>Echte, aber veraltete Freigabe (Epoche unter der der Vertrauensliste): Vorlage für „neu signieren“.</summary>
    public UpdateApproval? Outdated()
    {
        lock (_lock)
        {
            if (trustList() is not { } list || Load()?.Envelope is not { Length: > 0 } envelope || CurrentUnlocked() is not null)
            {
                return null;
            }

            var verified = UmschlagPruefer.Pruefe(envelope, UmschlagArt.Freigabe, list, verzeichnis: null);
            var parsed = verified.Gueltig ? UpdateApproval.Parse(verified.Wert.Inhalt.Span) : null;
            return parsed is { Gueltig: true } && parsed.Wert.Epoch < list.Epoche ? parsed.Wert : null;
        }
    }

    public OfferResult Offer(ReadOnlyMemory<byte> envelope)
    {
        lock (_lock)
        {
            if (trustList() is not { } list)
            {
                return new OfferResult(OfferOutcome.NoTrustList);
            }

            var data = Load();
            FreigabeStand? highest = data is { Epoch: > 0 } ? new(data.Epoch, data.Number, data.Stopped) : null;
            var checkedApproval = ApprovalChecker.Check(envelope, list, highest, ownDeviceId());
            if (!checkedApproval.Gueltig)
            {
                _audit.Record("update.approval.rejected", "-", checkedApproval.Grund.ToString()!);
                return new OfferResult(OfferOutcome.Rejected, checkedApproval.Grund);
            }

            var verified = checkedApproval.Wert;
            var current = CurrentUnlocked();
            var conflict = false;
            if (current is not null)
            {
                var order = verified.Approval.State.CompareTo(current.Approval.State);
                if (order == 0)
                {
                    var sameContent = verified.ContentSha256.AsSpan().SequenceEqual(current.Verified.ContentSha256);
                    if (sameContent)
                    {
                        return new OfferResult(OfferOutcome.Unchanged);
                    }

                    conflict = true;
                    _audit.Record("update.approval.conflict", Describe(verified.Approval), "GleicherStandAndererInhalt");
                    var losesToCurrent = string.CompareOrdinal(Convert.ToHexStringLower(verified.ContentSha256), current.ContentSha256) >= 0;
                    Conflicted?.Invoke(losesToCurrent ? current.Approval : verified.Approval, losesToCurrent ? verified.Approval : current.Approval);
                    if (losesToCurrent)
                    {
                        return new OfferResult(OfferOutcome.Unchanged, Conflict: true);
                    }
                }
            }

            var state = verified.Approval.State;
            JsonFileStore.Save(file, new Persisted
            {
                Envelope = envelope.ToArray(),
                Epoch = state.Epoche,
                Number = state.Nummer,
                Stopped = state.Gestoppt,
            });
            _audit.Record(state.Gestoppt ? "update.approval.stop-accepted" : "update.approval.accepted", Describe(verified.Approval), "OK");
            return new OfferResult(OfferOutcome.Accepted, Conflict: conflict);
        }
    }

    private StoredApproval? CurrentUnlocked()
    {
        if (trustList() is not { } list || Load() is not { Envelope: { Length: > 0 } envelope } data)
        {
            return null;
        }

        var verified = ApprovalChecker.Check(envelope, list, highest: null, ownDeviceId());
        return verified.Gueltig && verified.Wert.Approval.State == new FreigabeStand(data.Epoch, data.Number, data.Stopped)
            ? new StoredApproval(verified.Wert, envelope)
            : null;
    }

    private Persisted? Load()
    {
        try
        {
            return JsonFileStore.Load<Persisted>(file);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    internal static string Describe(UpdateApproval approval) =>
        $"{string.Join('+', approval.Packages.Select(p => p.Version))}#{approval.Epoch}.{approval.Number}";

    private sealed class Persisted
    {
        public byte[] Envelope { get; init; } = [];

        public long Epoch { get; init; }

        public long Number { get; init; }

        public bool Stopped { get; init; }
    }
}
