using System.Security.Cryptography;
using HaelpMi.Core.UpdateService;
using HaelpMi.Core.Updates;
using HaelpMi.Core.Vertrauen;

namespace HaelpMi.Core.UpdateDistribution;

public sealed record ApprovalRequest(
    ApprovalScope Scope, Guid? DeviceId, IReadOnlyList<ApprovedPackage> Packages, IReadOnlyList<Fingerabdruck> Distributors);

public enum IssueFailure
{
    NoTrustList,
    NoAdminIdentity,

    /// <summary>Für alle Geräte gibt es nur frei, wenn der eigene PC die neueste Version der Freigabe schon betreibt.</summary>
    OwnPcNotUpdated,

    InvalidRequest,
    NothingToStop,
    NothingToResign,

    /// <summary>Der Admin-Schlüssel ließ sich nicht nutzen (anderes Windows-Konto, Schlüssel fehlt).</summary>
    SigningFailed,

    /// <summary>Die eigene Prüfung lehnt die frisch signierte Freigabe ab; es wird nichts verteilt.</summary>
    SelfCheckFailed,
}

public sealed record IssueResult(byte[]? Envelope, IssueFailure? Failure)
{
    public bool Success => Envelope is not null;
}

/// <summary>
/// Erstellt und signiert Freigaben mit dem Admin-Schlüssel dieses PCs. Aufgerufen wird sie nur aus dem Dashboard nach
/// ausdrücklicher Bestätigung des Admins, nie automatisch. Die Nummer ist immer höher als jede dem PC bekannte; ein Ersatz-Admin-PC
/// übernimmt sie vorher per Abgleich (<see cref="ApprovalReconciler"/>). Die Epoche ist die der geltenden Vertrauensliste.
/// </summary>
public sealed class ApprovalIssuer(
    UmschlagErsteller signer,
    Func<Ausweis?> adminIdentity,
    Func<Vertrauensliste?> trustList,
    ApprovalStore store,
    Func<string> ownInstalledVersion,
    IUpdateAudit audit,
    Func<string> adminPcName,
    TimeProvider clock)
{
    /// <summary>Neue Freigabe. Für <see cref="ApprovalScope.AllDevices"/> muss der eigene PC schon die neueste Version betreiben.</summary>
    public IssueResult Issue(ApprovalRequest request)
    {
        if (trustList() is not { } list)
        {
            return Fail(IssueFailure.NoTrustList, "-");
        }

        if (request.Scope == ApprovalScope.AllDevices && !OwnPcRunsNewest(request.Packages))
        {
            return Fail(IssueFailure.OwnPcNotUpdated, Describe(request.Packages));
        }

        var content = ApprovalContent.Serialize(
            request.Scope, request.DeviceId, request.Packages, list.Epoche, NextNumber(), stopped: false, request.Distributors, IssuerName(), clock.GetUtcNow());
        return Sign(content, request.Packages.Count > 0 ? Describe(request.Packages) : "-", "update.approval.issued");
    }

    /// <summary>Stopp der geltenden Freigabe. Geht auch, wenn die Verteilung schon automatisch angehalten wurde.</summary>
    public IssueResult Stop()
    {
        if (trustList() is null)
        {
            return Fail(IssueFailure.NoTrustList, "-");
        }

        if (store.Current() is not { } current || current.Approval.Stopped)
        {
            return Fail(IssueFailure.NothingToStop, "-");
        }

        return Sign(
            ApprovalContent.From(current.Approval, current.Approval.Epoch, NextNumber(), stopped: true, IssuerName(), clock.GetUtcNow()),
            ApprovalStore.Describe(current.Approval), "update.approval.stopped");
    }

    /// <summary>Nach einer neuen Epoche: dieselbe Freigabe noch einmal, mit der neuen Epoche. Eine gestoppte wird nie neu signiert.</summary>
    public IssueResult Resign()
    {
        if (trustList() is not { } list)
        {
            return Fail(IssueFailure.NoTrustList, "-");
        }

        if (store.Outdated() is not { Stopped: false } outdated)
        {
            return Fail(IssueFailure.NothingToResign, "-");
        }

        return Sign(
            ApprovalContent.From(outdated, list.Epoche, NextNumber(), stopped: false, IssuerName(), clock.GetUtcNow()), ApprovalStore.Describe(outdated), "update.approval.resigned");
    }

    /// <summary>Ob die Freigabe nach einer neuen Epoche neu signiert werden muss (Hinweis im Dashboard).</summary>
    public bool NeedsResign => store.Outdated() is { Stopped: false };

    /// <summary>Rechnername, gekürzt und von Steuerzeichen befreit; ein Name, den die Prüfung ablehnen würde, ließe die Freigabe scheitern.</summary>
    private string IssuerName()
    {
        var name = new string([.. adminPcName().Where(c => !UpdateApproval.IsInvisible(c))]).Trim();
        return name.Length == 0 ? "?" : name[..Math.Min(name.Length, UpdateApproval.MaxIssuerNameLength)].TrimEnd();
    }

    private long NextNumber() => (store.Highest?.Nummer ?? 0) + 1;

    private bool OwnPcRunsNewest(IReadOnlyList<ApprovedPackage> packages)
    {
        if (packages.Count == 0 || !Programmversion.TryParse(ownInstalledVersion(), out var own))
        {
            return false;
        }

        return packages.All(p => Programmversion.TryParse(p.Version, out var version) && version.CompareTo(own) <= 0)
            && packages.Any(p => Programmversion.TryParse(p.Version, out var version) && version.CompareTo(own) == 0);
    }

    private IssueResult Sign(byte[] content, string target, string action)
    {
        if (UpdateApproval.Parse(content) is not { Gueltig: true })
        {
            return Fail(IssueFailure.InvalidRequest, target);
        }

        if (adminIdentity() is not { } identity)
        {
            return Fail(IssueFailure.NoAdminIdentity, target);
        }

        byte[] envelope;
        try
        {
            envelope = signer.Erstelle(UmschlagArt.Freigabe, content, identity);
        }
        catch (CryptographicException)
        {
            return Fail(IssueFailure.SigningFailed, target);
        }

        if (!store.Offer(envelope).Ok)
        {
            return Fail(IssueFailure.SelfCheckFailed, target);
        }

        audit.Record(action, target, "OK");
        return new IssueResult(envelope, null);
    }

    private IssueResult Fail(IssueFailure failure, string target)
    {
        audit.Record("update.approval.refused", target, failure.ToString());
        return new IssueResult(null, failure);
    }

    private static string Describe(IReadOnlyList<ApprovedPackage> packages) => string.Join('+', packages.Select(p => p.Version));
}
