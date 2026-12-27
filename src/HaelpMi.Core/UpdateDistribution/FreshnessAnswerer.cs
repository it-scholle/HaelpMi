using System.Security.Cryptography;
using System.Text.Json;
using HaelpMi.Core.UpdateService;
using HaelpMi.Core.Vertrauen;

namespace HaelpMi.Core.UpdateDistribution;

public enum AnswerRefusal
{
    NotSynced,
    Halted,
    NoApproval,
    Stopped,
    NotDistributor,
    OtherApproval,
    ScopeMismatch,
    NoIdentity,
    SigningFailed,
}

public sealed record FreshnessAnswer(byte[]? Envelope, AnswerRefusal? Refusal)
{
    public bool Success => Envelope is not null;
}

/// <summary>
/// Bestätigt als Admin-PC, dass eine Freigabe jetzt noch gilt (Aktualitätsprüfung). Signiert wird mit dem Geräteschlüssel, nie mit
/// dem Admin-Schlüssel; deshalb geht das auch, wenn der berechtigte Nutzer abgemeldet ist. Es wird nie bestätigt, solange der
/// erste Abgleich mit den anderen Admin-PCs läuft, die Verteilung angehalten ist oder die Freigabe gestoppt wurde.
/// </summary>
public sealed class FreshnessAnswerer(
    UmschlagErsteller signer,
    Func<Ausweis?> deviceIdentity,
    Func<Fingerabdruck?> ownFingerprint,
    ApprovalStore approvals,
    ReconcileState sync,
    WaveHalt halt,
    IUpdateAudit audit)
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    /// <param name="requester">Geräte-ID des anfragenden PCs; steht in der Antwort, damit sie nur dort gilt.</param>
    /// <param name="approvalSha256">SHA-256 über den Inhalt der Freigabe, die der Anfragende prüfen will.</param>
    public FreshnessAnswer Answer(ReadOnlySpan<byte> challenge, Guid requester, string approvalSha256)
    {
        if (!sync.MayConfirm)
        {
            return Refuse(AnswerRefusal.NotSynced);
        }

        if (approvals.Current() is not { } current)
        {
            return Refuse(AnswerRefusal.NoApproval);
        }

        var approval = current.Approval;
        if (approval.Stopped)
        {
            return Refuse(AnswerRefusal.Stopped);
        }

        if (halt.IsHalted(approval))
        {
            return Refuse(AnswerRefusal.Halted);
        }

        if (ownFingerprint() is not { } fingerprint || !approval.Distributors.Contains(fingerprint))
        {
            return Refuse(AnswerRefusal.NotDistributor);
        }

        if (!string.Equals(current.ContentSha256, approvalSha256, StringComparison.Ordinal))
        {
            return Refuse(AnswerRefusal.OtherApproval);
        }

        if (approval.Scope == ApprovalScope.ThisDevice && approval.DeviceId != requester)
        {
            return Refuse(AnswerRefusal.ScopeMismatch);
        }

        if (deviceIdentity() is not { } identity)
        {
            return Refuse(AnswerRefusal.NoIdentity);
        }

        var content = JsonSerializer.SerializeToUtf8Bytes(
            new { challenge = challenge.ToArray(), requester, approvalSha256, epoch = approval.Epoch, number = approval.Number }, Options);
        try
        {
            return new FreshnessAnswer(signer.Erstelle(UmschlagArt.Aktualitaetsantwort, content, identity), null);
        }
        catch (CryptographicException)
        {
            return Refuse(AnswerRefusal.SigningFailed);
        }
    }

    private FreshnessAnswer Refuse(AnswerRefusal refusal)
    {
        audit.Record("update.freshness.refused", "-", refusal.ToString());
        return new FreshnessAnswer(null, refusal);
    }
}

/// <summary>
/// Stand des Abgleichs mit den anderen Admin-PCs. Solange der erste Versuch läuft, bestätigt der PC keine Aktualität, sonst könnte
/// er nach einem Neustart eine gestoppte Freigabe bestätigen, obwohl der Stopp gerade abrufbar ist. Antwortet niemand, arbeitet er
/// allein. Restrisiko: Er kennt dann den Stopp eines ausgeschalteten Admin-PCs nicht.
/// </summary>
public sealed class ReconcileState
{
    private volatile bool _synced;
    private volatile bool _alone;

    /// <summary>Mindestens ein anderer Admin-PC hat geantwortet, oder es gibt keinen.</summary>
    public bool IsSynced => _synced;

    /// <summary>Ein Versuch ist abgeschlossen (mit oder ohne Antwort).</summary>
    public bool MayConfirm => _synced || _alone;

    public void MarkSynced() => _synced = true;

    public void MarkAlone() => _alone = true;

    public void Reset()
    {
        _synced = false;
        _alone = false;
    }
}
