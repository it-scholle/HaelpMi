using HaelpMi.Core.Updates;
using HaelpMi.Core.Vertrauen;

namespace HaelpMi.Core.UpdateService;

/// <summary>Dieser PC, wie der Dienst ihn selbst ermittelt hat (nie vom Aufrufer): eigene Geräte-ID und Stand der Installation.</summary>
public sealed record UpdateDevice(Guid DeviceId, UpdateGeraet Properties);

/// <summary>Ergebnis der Vorprüfung: entweder alles Nötige für die nächsten Schritte oder ein Ablehnungsgrund nur für Protokoll und Tests.</summary>
public sealed class PreCheckResult
{
    private PreCheckResult(UpdateManifest? manifest, VerifiedApproval? approval, string? rejection, ReadOnlyMemory<byte> manifestFile)
    {
        Manifest = manifest;
        Approval = approval;
        Rejection = rejection;
        ManifestFile = manifestFile;
    }

    public UpdateManifest? Manifest { get; }

    public VerifiedApproval? Approval { get; }

    /// <summary>Kurzer Grund wie <c>manifest:SignaturUngueltig</c>. Dem Aufrufer wird er nie mitgeteilt.</summary>
    public string? Rejection { get; }

    public ReadOnlyMemory<byte> ManifestFile { get; }

    public bool Accepted => Rejection is null;

    internal static PreCheckResult Ok(UpdateManifest manifest, VerifiedApproval approval, ReadOnlyMemory<byte> manifestFile) =>
        new(manifest, approval, null, manifestFile);

    internal static PreCheckResult Rejected(string reason) => new(null, null, reason, default);
}

/// <summary>
/// Alle Prüfungen, die der Dienst selbst und auf eigener Kopie macht, bevor er irgendetwas ausführt: Anbieter-Signatur,
/// Admin-Freigabe, Paket, Aktualität. Der Aufrufer liefert nur Bytes; Ort, Version und Pfade bestimmt der Dienst.
/// Jede Ablehnung geht mit Grund ins Audit-Protokoll.
/// </summary>
public sealed class UpdateChecker(
    Func<Vertrauensliste?> currentTrustList,
    Func<UpdateDevice> device,
    ServiceStateStore state,
    FreshnessVerifier freshness,
    ServiceAuditLog audit,
    Anbieterschluesselsatz providerKeys)
{
    private const string Module = "UpdateService";

    /// <summary>Manifest und Freigabe, vor dem Hochladen des Pakets. Prüft alles, was ohne das Paket prüfbar ist.</summary>
    public PreCheckResult PreCheck(ReadOnlyMemory<byte> manifestFile, ReadOnlyMemory<byte> approvalEnvelope)
    {
        if (currentTrustList() is not { } list)
        {
            return Reject("-", "trust:KeineVertrauensliste");
        }

        var echt = UpdateManifestPruefer.PruefeEchtheit(manifestFile, providerKeys);
        if (!echt.Gueltig)
        {
            return Reject("-", $"manifest:{echt.Grund}");
        }

        var manifest = echt.Manifest!;
        var thisDevice = device();
        var fit = UpdateManifestPruefer.PruefeFuerGeraet(manifest, thisDevice.Properties);
        if (!fit.Gueltig)
        {
            return Reject(manifest.Version, $"manifest:{fit.Grund}");
        }

        var stateData = state.Load();
        var approval = ApprovalChecker.Check(approvalEnvelope, list, stateData.HighestApproval, thisDevice.DeviceId);
        if (!approval.Gueltig)
        {
            return Reject(manifest.Version, $"freigabe:{approval.Grund}");
        }

        // Auch ein Stopp muss übernommen werden: Ab jetzt gilt er, selbst wenn das Paket nicht passt.
        state.RecordApproval(approval.Wert.Approval.State);
        if (approval.Wert.Approval.Stopped)
        {
            return Reject(manifest.Version, $"freigabe:{Ablehnungsgrund.Gestoppt}");
        }

        if (ApprovalChecker.CheckPackage(approval.Wert, manifest, manifestFile.Span) is { } notApproved)
        {
            return Reject(manifest.Version, $"freigabe:{notApproved}");
        }

        return stateData.FailedVersions.Contains(manifest.Version)
            ? Reject(manifest.Version, "update:VersionSchonGescheitert")
            : PreCheckResult.Ok(manifest, approval.Wert, manifestFile);
    }

    /// <summary>Größe und Hash der vom Dienst selbst abgelegten Kopie des Pakets.</summary>
    public string? CheckPackage(PreCheckResult pre, Stream packageCopy)
    {
        var result = UpdateManifestPruefer.PruefePaket(pre.Manifest!, packageCopy);
        return result.Gueltig ? null : Reject(pre.Manifest!.Version, $"paket:{result.Grund}").Rejection;
    }

    public FreshnessChallenge IssueChallenge() => freshness.Issue();

    public string? VerifyFreshness(FreshnessChallenge challenge, ReadOnlyMemory<byte> response, PreCheckResult pre)
    {
        if (currentTrustList() is not { } list)
        {
            return Reject(pre.Manifest!.Version, "trust:KeineVertrauensliste").Rejection;
        }

        return freshness.Verify(challenge, response, pre.Approval!, device().DeviceId, list) is { } reason
            ? Reject(pre.Manifest!.Version, $"aktualitaet:{reason}").Rejection
            : null;
    }

    private PreCheckResult Reject(string version, string reason)
    {
        audit.Append(Module, "update.rejected", version, "-", "-", reason);
        return PreCheckResult.Rejected(reason);
    }
}
