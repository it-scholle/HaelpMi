using HaelpMi.Core.Models;
using HaelpMi.Core.UpdateService;

namespace HaelpMi.Core.UpdateDistribution;

public enum DeviceUpdateState
{
    /// <summary>Hat die freigegebene Version.</summary>
    Current,

    /// <summary>Noch nicht dran oder ausgeschaltet; aktualisiert sich selbst, sobald es dran ist bzw. angemeldet wird.</summary>
    Pending,

    Failed,

    /// <summary>Das Gerät nennt die Zielversion (unsigniert), aber der signierte Erfolgsbericht fehlt noch; „aktuell“ gilt erst mit ihm.</summary>
    AwaitingReport,

    /// <summary>Es gibt keine Freigabe für alle Geräte.</summary>
    NoRelease,
}

/// <param name="ProgramVersion">Zuletzt gemeldeter Stand der Software, falls bekannt.</param>
/// <param name="VersionTrusted">Die Version stammt nicht aus einer unsignierten Ankündigung, sondern vom eigenen PC.</param>
public sealed record DeviceView(Guid Id, string Name, string Room, string? ProgramVersion, bool Confirmed, bool Online, bool VersionTrusted = false)
{
    public static DeviceView Aus(DeviceEntry device, bool confirmed, bool online) => new(
        device.DeviceId,
        string.IsNullOrWhiteSpace(device.ComputerName) ? device.DeviceId.ToString("D")[..8] : device.ComputerName,
        string.IsNullOrWhiteSpace(device.RoomName) ? device.RoomNumber : device.RoomName,
        string.IsNullOrEmpty(device.ProgramVersion) ? null : device.ProgramVersion,
        confirmed,
        online);
}

public sealed record DeviceUpdateRow(DeviceView Device, DeviceUpdateState State, string? FailureCode, FailureAdvice? Advice);

/// <summary>Was ein Fehlercode für Anwender bedeutet und was sie tun können; die Technik steht nur im Code selbst.</summary>
public sealed record FailureAdvice(string Summary, string WhatToDo);

public static class UpdateFailureAdvice
{
    public static FailureAdvice For(string code) => code switch
    {
        "SelbsttestFehlgeschlagen" or "AgentStartFehlgeschlagen" or "DienstStartFehlgeschlagen" => new FailureAdvice(
            "Das Update wurde eingespielt, aber das Programm startete danach nicht richtig. Der alte Stand ist wieder da; der Alarm funktioniert.",
            "Starten Sie den PC neu und warten Sie ab. Hilft das nicht, wenden Sie sich an Ihre IT."),
        "InstallerZeitueberschreitung" => new FailureAdvice(
            "Das Update dauerte zu lange. Der alte Stand ist wieder da; der Alarm funktioniert.",
            "Prüfen Sie, ob der PC ausgelastet ist oder ein Virenscanner das Update bremst, und wenden Sie sich an Ihre IT."),
        "PaketVeraendert" => new FailureAdvice(
            "Die Update-Datei auf diesem PC war beschädigt. Es wurde nichts verändert.",
            "Die Datei wird beim nächsten Versuch neu geholt. Tritt das erneut auf, wenden Sie sich an Ihre IT."),
        "InstallationUnterbrochen" or "RueckwegUnterbrochen" => new FailureAdvice(
            "Das Update wurde unterbrochen, zum Beispiel durch Ausschalten. Der alte Stand ist wieder da.",
            "Lassen Sie den PC eingeschaltet. Das Update wird danach erneut angeboten."),
        _ when code.StartsWith("InstallerExit", StringComparison.Ordinal) => new FailureAdvice(
            "Der Installer des Updates meldete einen Fehler. Der alte Stand ist wieder da; der Alarm funktioniert.",
            "Wenden Sie sich an Ihre IT und nennen Sie den Code unter „Technische Details“."),
        _ => new FailureAdvice(
            "Das Update ist auf diesem PC fehlgeschlagen. Der alte Stand ist wieder da; der Alarm funktioniert.",
            "Wenden Sie sich an Ihre IT und nennen Sie den Code unter „Technische Details“."),
    };
}

/// <summary>Daten für den Bereich „Updates“ im Dashboard: Stand je Gerät mit Lösungsweg. Enthält keine Oberfläche.</summary>
public static class UpdateOverview
{
    public static IReadOnlyList<DeviceUpdateRow> Build(UpdateApproval? approval, IReadOnlyList<DeviceView> devices, IReadOnlyList<CountedReport> reports)
    {
        var target = approval is { Stopped: false, Scope: ApprovalScope.AllDevices }
            ? approval.Packages.Select(p => p.Version).Order(VersionComparer.Instance).LastOrDefault()
            : null;
        return [.. devices.Select(d => Row(d, target, reports))];
    }

    private static DeviceUpdateRow Row(DeviceView device, string? target, IReadOnlyList<CountedReport> reports)
    {
        if (target is null)
        {
            return new DeviceUpdateRow(device, DeviceUpdateState.NoRelease, null, null);
        }

        var report = reports.FirstOrDefault(r => r.Report.DeviceId == device.Id)?.Report;
        var hasVersion = device.ProgramVersion is { } v && VersionComparer.Instance.Compare(v, target) >= 0;
        if (report is { Success: true } && report.Version == target || hasVersion && device.VersionTrusted)
        {
            return new DeviceUpdateRow(device, DeviceUpdateState.Current, null, null);
        }

        if (report is { Success: false } && report.Version == target)
        {
            return new DeviceUpdateRow(device, DeviceUpdateState.Failed, report.Code, UpdateFailureAdvice.For(report.Code));
        }

        // Die Ankündigung ist unsigniert: Sie zeigt die Versionsnummer, begründet aber kein „aktuell“.
        return new DeviceUpdateRow(device, hasVersion ? DeviceUpdateState.AwaitingReport : DeviceUpdateState.Pending, null, null);
    }
}
