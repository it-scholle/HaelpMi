using System.Globalization;
using HaelpMi.Core.UpdateDistribution;

namespace HaelpMi.Core.UpdateArea;

/// <param name="Id">Kennung, die das Fenster beim Klick zurückgibt.</param>
/// <param name="IsAction">Rechts stehender Knopf mit Folgen; sonst links der Knopf, der nichts ändert.</param>
public sealed record DialogButton(string Id, string Text, bool IsAction, bool IsDefault);

/// <param name="Expanded">Beim Öffnen aufgeklappt.</param>
public sealed record DialogSection(string Title, IReadOnlyList<string> Lines, bool Expanded = false);

/// <summary>
/// Ein Dialog des Bereichs, vollständig als Text beschrieben. Ein einziges Fenster stellt jeden dieser Dialoge dar; so
/// stehen Wortlaut und Reihenfolge an genau einer Stelle (Regeln „Knopfreihenfolge“ und „Sichere Standardknöpfe“ im Entwurf).
/// </summary>
public sealed record UpdateDialog(
    string Id,
    string Title,
    IReadOnlyList<string> Paragraphs,
    IReadOnlyList<DialogButton> Buttons,
    string? Warning = null,
    IReadOnlyList<DialogSection>? Sections = null,
    IReadOnlyList<string>? Technical = null,
    string? AuditLine = null,
    string? Error = null);

public static class UpdateAreaDialogs
{
    private static string T(string key) => UpdateTexts.Get(key);

    private static string T(string key, params object?[] args) => UpdateTexts.Get(key, args);

    public static string Date(DateTimeOffset value) => value.ToLocalTime().ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);

    public static string Time(DateTimeOffset value) => value.ToLocalTime().ToString("HH:mm", CultureInfo.InvariantCulture);

    /// <summary>„1 Std. 23 Min.“ bzw. „12 Min.“.</summary>
    public static string Duration(long seconds)
    {
        var minutes = (int)(seconds / 60);
        return minutes >= 60 ? T("Duration.Hours", minutes / 60, minutes % 60) : T("Duration.Minutes", minutes);
    }

    private static string Pcs(int count) => count == 1 ? T("All.PcsOne") : T("All.PcsMany", count);

    private static DialogButton Safe(string key, string id = "cancel", bool isDefault = true) => new(id, T(key), IsAction: false, isDefault);

    private static DialogButton Act(string key, string id, bool isDefault = false) => new(id, T(key), IsAction: true, isDefault);

    // ------------------------------------------------------------------ Dieser PC

    public static UpdateDialog ThisPc(UpdateAreaSnapshot s) => new(
        "this-pc",
        T("ThisPc.Title"),
        [T("ThisPc.Lead", s.OwnName, s.OwnRoom), T("ThisPc.NoRelease")],
        [Safe("Btn.Nothing"), Act("Btn.ThisPc", "ok")],
        AuditLine: T("Audit.Update"));

    public static UpdateDialog ThisPcFailed(UpdateAreaSnapshot s, string? failureCode)
    {
        var technical = new List<string>();
        if (failureCode is not null)
        {
            technical.Add(T("Solution.ErrorCode", FailureInfo(failureCode).Code));
        }

        return new UpdateDialog(
            "this-pc-failed",
            T("ThisPc.Failed.Title"),
            [T("ThisPc.Failed.What"), UpdateTexts.NoOwnIt(s.SupportContact), T("ThisPc.Failed.Next")],
            [Safe("Btn.Close", isDefault: true), Act("Btn.Import", "import")],
            Warning: T("ThisPc.Failed.Lead"),
            Technical: technical);
    }

    // ------------------------------------------------------------------ Ein anderes Gerät

    public static UpdateDialog Device(UpdateAreaSnapshot s, PcRow row) => new(
        "device",
        T("Device.Title", row.Name),
        [T("Device.Lead", row.Name, row.Room, s.NewestImported ?? s.InstalledVersion)],
        [Safe("Btn.Nothing"), Act("Btn.Update", "ok")],
        AuditLine: T("Audit.Update"));

    // ------------------------------------------------------------------ Für alle PCs

    public static UpdateDialog All(UpdateAreaSnapshot s)
    {
        var version = s.NewestImported ?? s.InstalledVersion;
        var paragraphs = new List<string> { T("All.Lead", s.TotalPcs, version, Pcs(s.HaltThreshold)) };
        if (s.OwnRun is { RuntimeKnown: true } run)
        {
            paragraphs.Add(T("All.OwnRun", s.OwnName) + " " + T("All.OwnRunLine", Duration(run.RuntimeSeconds), run.ErrorCount));
        }
        else
        {
            paragraphs.Add(T("All.OwnRun", s.OwnName) + " " + T("All.OwnRunUnknown"));
        }

        paragraphs.Add(T("Overview.ButtonRule"));
        if (s.OwnRun is { ShouldWarn: true } || s.OwnRun is null)
        {
            paragraphs.Add(T("All.Recommend"));
        }

        var open = Math.Max(0, s.TotalPcs - s.ConfirmedPcs);
        paragraphs.Add(open == 1
            ? T("All.ConfirmedOne", s.ConfirmedPcs)
            : open == 0 ? T("All.OfflineNote") : T("All.Confirmed", s.ConfirmedPcs, open));
        if (s.Imported.FirstOrDefault(i => i.Version == version) is { } newest && s.Imported.Any(i => i.Version == newest.MinimumStartVersion && i.Version != version))
        {
            paragraphs.Add(T("All.Bridge", newest.MinimumStartVersion, version));
        }

        return new UpdateDialog(
            "all",
            T("All.Title"),
            paragraphs,
            [Safe("Btn.Nothing"), Act("Btn.All", "ok")],
            Warning: T("All.Irreversible"),
            Sections: [HaltRules(s)],
            Technical: [.. s.TechnicalLines],
            AuditLine: T("Audit.Update"));
    }

    private static DialogSection HaltRules(UpdateAreaSnapshot s) => new(
        T("All.WhenHalts"),
        [
            T("All.HaltsTable"),
            T("All.HaltsRow1"),
            T("All.HaltsRow2"),
            T("All.HaltsRow3"),
            T("All.HaltsExample", s.ConfirmedPcs, Pcs(s.HaltThreshold)),
            T("All.WhatStopDoes"),
            T("All.NoReentry"),
        ]);

    // ------------------------------------------------------------------ Anhalten

    public static UpdateDialog Stop(UpdateAreaSnapshot s) => new(
        "stop",
        T("Stop.Title"),
        [T("Stop.Lead")],
        [Safe("Btn.Nothing", isDefault: false), Act("Btn.Stop", "ok", isDefault: true)],
        Warning: T("Stop.Restart"),
        AuditLine: T("Audit.Update"));

    public static UpdateDialog AutoHalted(UpdateAreaSnapshot s)
    {
        var halt = s.AutoHalt!;
        return new UpdateDialog(
            "auto-halted",
            T("Auto.Title"),
            [
                T("Auto.Confirm"),
                T("Auto.Restart"),
                T("Who.AutoHaltedDialog", Date(halt.At), Time(halt.At)),
            ],
            [Safe("Btn.Later", "later", isDefault: false), new("failed", T("Btn.ViewFailed"), IsAction: false, IsDefault: false), Act("Btn.ConfirmStop", "ok", isDefault: true)],
            Warning: T("Auto.Lead", Pcs(halt.FailedDevices)),
            AuditLine: T("Audit.Update"));
    }

    // ------------------------------------------------------------------ Erneut freigeben, Widerspruch

    public static UpdateDialog Resign(UpdateAreaSnapshot s) => new(
        "resign",
        T("Resign.Title"),
        [T("Resign.What")],
        [Safe("Btn.Later", "later"), Act("Btn.Resign", "ok")],
        Warning: T("Resign.Lead", s.Release?.Version ?? s.NewestImported ?? s.InstalledVersion),
        Technical: [.. s.TechnicalLines],
        AuditLine: T("Audit.Update"));

    public static UpdateDialog Conflict(UpdateAreaSnapshot s)
    {
        var c = s.Conflict!;
        string Row(string label, ReleaseInfo r) => T(
            "Conflict.Row", label, r.IssuedBy ?? "?", r.IssuedAt is { } at ? Date(at) : "-", r.IssuedAt is { } t ? Time(t) : "-", r.Version);
        return new UpdateDialog(
            "conflict",
            T("Conflict.Title"),
            [Row("Freigabe A", c.A), Row("Freigabe B", c.B), T("Conflict.Follow")],
            [Safe("Btn.Later", "later"), Act("Btn.All", "all")],
            Warning: T("Conflict.Lead"),
            Technical: [$"A: {c.A.Number}.{c.A.Epoch}", $"B: {c.B.Number}.{c.B.Epoch}", .. s.TechnicalLines]);
    }

    // ------------------------------------------------------------------ Lösung je PC

    public sealed record FailureTexts(string Summary, string Code);

    /// <summary>Text für alle und Fehlercode in den „Technischen Details“ (Entwurf, Abschnitt 7).</summary>
    public static FailureTexts FailureInfo(string code) => code switch
    {
        "SelbsttestFehlgeschlagen" or "AgentStartFehlgeschlagen" or "DienstStartFehlgeschlagen" =>
            new(T("Fail.Selftest"), T("Fail.Selftest.Code")),
        "InstallerZeitueberschreitung" => new(T("Fail.Timeout"), T("Fail.Timeout.Code")),
        "PaketVeraendert" => new(T("Fail.Changed"), T("Fail.Changed.Code")),
        "InstallationUnterbrochen" or "RueckwegUnterbrochen" => new(T("Fail.Interrupted"), T("Fail.Interrupted.Code")),
        _ => new(T("Fail.Unknown"), T("Fail.Unknown.Code")),
    };

    public static UpdateDialog Solution(UpdateAreaSnapshot s, PcRow row)
    {
        var info = FailureInfo(row.FailureCode ?? "");
        var technical = new List<string> { T("Solution.ErrorCode", info.Code) };
        if (row.FailureCode is { Length: > 0 } raw)
        {
            technical.Add(raw);
        }

        if (row.ReportedAt is { } at)
        {
            technical.Add(T("Solution.ReportedAt", Date(at) + " " + Time(at)));
        }

        return new UpdateDialog(
            "solution",
            T("Solution.Title", row.Name, row.Room),
            [
                row.Version is { } v ? T("Solution.Lead", v) : T("Solution.LeadUnknown"),
                info.Summary,
                UpdateTexts.NoOwnIt(s.SupportContact),
                T("Solution.NotAgain"),
                T("Solution.HowBack"),
            ],
            [Safe("Btn.Close", "cancel", isDefault: true)],
            Technical: technical);
    }

    // ------------------------------------------------------------------ Fehlermeldungen je Antwort

    /// <summary>Die Meldung zu einer Antwort des Agents; jede nennt zuerst den Alarm und endet mit dem Hilfe-Satz.</summary>
    public static string ErrorText(UpdateAreaCode code, string? contact) => code switch
    {
        UpdateAreaCode.ImportMismatch => WithHelp(T("Import.Fail.Mismatch"), contact),
        UpdateAreaCode.ImportInvalid => WithHelp(T("Import.Fail.Invalid"), contact),
        UpdateAreaCode.ImportDifferent => WithHelp(T("Import.Fail.Different"), contact),
        UpdateAreaCode.ImportIo => WithHelp(T("Import.Fail.Io"), contact),
        UpdateAreaCode.NotAdmin or UpdateAreaCode.NoAdminKey => WithHelp(T("ThisPc.NotSaved"), contact),
        UpdateAreaCode.OwnPcNotUpdated => WithHelp(T("All.Failed.NotUpdated"), contact),
        UpdateAreaCode.TrustOld => WithHelp(T("Trust.Fail.Old") + " " + T("Trust.Fail.Tail"), contact),
        UpdateAreaCode.TrustInvalid => WithHelp(T("Trust.Fail.Invalid") + " " + T("Trust.Fail.Tail"), contact),
        UpdateAreaCode.TrustForeign => WithHelp(T("Trust.Fail.Foreign") + " " + T("Trust.Fail.Tail"), contact),
        UpdateAreaCode.TrustServiceFailed => WithHelp(T("Trust.ServiceFail"), contact),
        UpdateAreaCode.Refused => WithHelp(T("ThisPc.Refused", T("ThisPc.Refused.Other")), contact),
        _ => WithHelp(T("Err.Generic"), contact),
    };

    public static string ErrorTextForAction(UpdateAreaAction action, UpdateAreaCode code, string? contact) => (action, code) switch
    {
        (UpdateAreaAction.ApproveAll, UpdateAreaCode.OwnPcNotUpdated) => ErrorText(code, contact),
        (UpdateAreaAction.ApproveDevice, UpdateAreaCode.Refused) => WithHelp(T("Device.Refused"), contact),
        (UpdateAreaAction.ApproveDevice, UpdateAreaCode.OfferPending) => WithHelp(T("Device.Pending"), contact),
        (UpdateAreaAction.ApproveAll or UpdateAreaAction.ApproveThisPc or UpdateAreaAction.ApproveDevice, UpdateAreaCode.NotAdmin or UpdateAreaCode.NoAdminKey) => ErrorText(code, contact),
        (UpdateAreaAction.ApproveAll, _) => WithHelp(T("All.Failed"), contact),
        (UpdateAreaAction.Stop, _) => WithHelp(T("Stop.Failed"), contact),
        (UpdateAreaAction.Resign, _) => WithHelp(T("Resign.Failed"), contact),
        (UpdateAreaAction.ApproveThisPc, UpdateAreaCode.Refused) => WithHelp(T("ThisPc.Refused", T("ThisPc.Refused.Service")), contact),
        _ => ErrorText(code, contact),
    };

    private static string WithHelp(string text, string? contact) =>
        $"{text} {UpdateTexts.NoOwnIt(contact)}".Replace("  ", " ", StringComparison.Ordinal);
}
