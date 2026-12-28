using HaelpMi.Core.UpdateDistribution;

namespace HaelpMi.Core.UpdateArea;

/// <param name="Symbol">Name des Design-System-Icons hinter der Version (<c>Icon.</c> plus Name in <c>design/xaml/Design.xaml</c>), leer ohne Symbol; nie nur Farbe.</param>
/// <param name="ScreenReader">Name für Screenreader: Gerät, Raum, Version und Zustand in ganzen Sätzen.</param>
/// <param name="Help">Wartegrund oder Fehlergrund für die Kurzhilfe am Symbol; in der Zeile steht kein Zustandstext.</param>
public sealed record PcRowView(PcRow Row, string Symbol, string VersionText, string ScreenReader, string Help, bool HasSolution);

/// <summary>Die fertigen Texte für die Updatekarte über der Geräteliste: eine Aufgabenzeile mit höchstens zwei Knöpfen, ein Banner und je PC ein Zustandssymbol.</summary>
public sealed record UpdateAreaViewModel(
    string TaskText,
    string? ButtonId,
    string? ButtonText,
    string? Banner,
    IReadOnlyList<PcRowView> Rows,
    bool ThisPcFailedHint,
    string? SecondaryButtonId = null,
    string? SecondaryButtonText = null,
    string? FailedText = null);

public static class UpdateAreaView
{
    private static string T(string key) => UpdateTexts.Get(key);

    private static string T(string key, params object?[] args) => UpdateTexts.Get(key, args);

    public static UpdateAreaViewModel Build(UpdateAreaSnapshot s)
    {
        var (taskText, buttonId, buttonText) = Task(s);
        // Nach „Aktualisieren“ ändert sich die Freigabe für diesen PC nicht sichtbar; ohne eigenen Text bliebe der Klick ohne Antwort.
        if (s.Task is UpdateTask.UpdateThisPc && (s.OwnUpdateRunning || s.OwnUpdateWaiting))
        {
            (taskText, buttonId, buttonText) = (T(s.OwnUpdateRunning ? "Task.Running.Text" : "Task.ThisPcWaiting.Text"), null, null);
        }

        var readMore = CanReadMore(s);
        // Ist kein PC veraltet, gibt es nichts auszurollen: kein Knopf „Alle aktualisieren“, nur das Einlesen neuer Dateien.
        if (s.CanAdminister && s.Task is UpdateTask.ApproveAll && !DeviceUpdateOffer.ShowAllButton(s))
        {
            (taskText, buttonId, buttonText) = (T("Task.AllCurrent.Text", s.InstalledVersion), null, null);
        }

        var ownFailed = s.OwnFailedVersion is not null && s.OwnFailedVersion == s.NewestImported;
        PcRowView[] rows = [.. s.Rows.Select(r => RowView(s, r, ownFailed))];
        var failed = rows.Count(r => r.Row.State == PcState.Failed);
        return new UpdateAreaViewModel(
            taskText, buttonId, buttonText,
            Banner(s),
            rows,
            ownFailed,
            readMore ? "import" : null, readMore ? T("Btn.Import") : null,
            failed == 0 ? null : failed == 1 ? T("Overview.FailedOne") : T("Overview.FailedMany", failed));
    }

    /// <summary>Einlesen ändert auf keinem PC etwas und geht deshalb bei jeder Aufgabe; bei <see cref="UpdateTask.ReadFiles"/> ist es schon der Hauptknopf.</summary>
    private static bool CanReadMore(UpdateAreaSnapshot s) => s.CanAdminister && s.Task is not (UpdateTask.ReadFiles or UpdateTask.NoAdmin);

    private static (string Text, string? ButtonId, string? ButtonText) Task(UpdateAreaSnapshot s) => s.Task switch
    {
        // „Aktualisieren“ für den eigenen PC allein steht in dessen Zeile; die Karte hat nur den Knopf für alle.
        UpdateTask.UpdateThisPc => (T("Task.Rollout.Text", s.NewestImported ?? s.InstalledVersion), "this-pc", T("Btn.All")),
        UpdateTask.ApproveAll => (T("Task.Rollout.Text", s.NewestImported ?? s.InstalledVersion), "all", T("Btn.All")),
        UpdateTask.ReadFiles => (T("Task.Import.Text"), "import", T("Btn.Import")),
        UpdateTask.Running => (T("Task.Running.Text"), "stop", T("Btn.Stop")),
        UpdateTask.AutoHalted => (T("Task.AutoHalted.Text"), "confirm-stop", T("Btn.ConfirmStop")),
        UpdateTask.Resign => (T("Task.Resign.Text"), "resign", T("Btn.Resign")),
        UpdateTask.Conflict => (T("Task.Conflict.Text"), "all", T("Btn.All")),
        UpdateTask.Syncing => (T("Task.Syncing.Text"), null, null),
        _ => (T("Task.NoAdmin.Text"), null, null),
    };

    private static string? Banner(UpdateAreaSnapshot s) =>
        s.AutoHalt is not null ? T("Overview.AutoHaltedBanner")
        : s.Release is { Stopped: true } ? T("Overview.HaltedBanner")
        : null;

    private static PcRowView RowView(UpdateAreaSnapshot s, PcRow row, bool ownFailed)
    {
        // Eine Freigabe nur für diesen PC taucht in der Zeile sonst nicht auf: Lauf und Fehlschlag kennt nur der eigene Stand.
        if (row.IsThisPc && s.OwnUpdateRunning)
        {
            row = row with { State = PcState.Running };
        }
        else if (row.IsThisPc && s is { OwnUpdateWaiting: true, Task: UpdateTask.UpdateThisPc })
        {
            row = row with { State = PcState.Pending };
        }
        else if (row.IsThisPc && ownFailed && row.State != PcState.Current)
        {
            row = row with { State = PcState.Failed, FailureCode = s.OwnFailureCode };
        }

        var (symbol, name) = row.State switch
        {
            PcState.Current => ("", T("State.CurrentName")),
            PcState.Running => ("RefreshCw", T("State.RunningName")),
            PcState.Pending => ("Hourglass", T("State.PendingName")),
            PcState.Offline => ("Hourglass", T("State.OfflineName")),
            PcState.AlarmRunning => ("Hourglass", T("State.AlarmRunningName")),
            PcState.AwaitingReport => ("Hourglass", T("State.AwaitingReportName")),
            PcState.Halted => ("Hourglass", T("State.HaltedName")),
            PcState.NotConfirmed => ("Hourglass", T("State.NotConfirmedName")),
            PcState.Failed => ("TriangleAlert", T("State.FailedName")),
            PcState.NoResponse => ("TriangleAlert", T("State.NoResponseName")),
            _ => ("", ""),
        };
        var version = row.Version ?? T("Overview.UnknownVersion");
        var shownVersion = row.Version is null ? version : "v " + version;
        var help = row.State == PcState.Failed && row.FailureCode is { } code
            ? UpdateFailureAdvice.For(code).Summary
            : symbol.Length == 0 ? "" : StateHelp(row.State);
        return new PcRowView(
            row, symbol, shownVersion,
            $"{row.Name}, {row.Room}, {T("Overview.ColUpdate")} {version}" + (name.Length > 0 ? $", {name}" : ""),
            help,
            row.State == PcState.Failed);
    }

    /// <summary>Die Erklärung zu einem Zustand für die Kurzhilfe in der Liste.</summary>
    public static string StateHelp(PcState state) => state switch
    {
        PcState.Offline => T("State.OfflineHelp"),
        PcState.AlarmRunning => T("State.AlarmHelp"),
        PcState.NotConfirmed => T("State.NotConfirmedHelp"),
        PcState.Halted => T("State.HaltedHelp"),
        PcState.AwaitingReport => T("State.AwaitingReportHelp"),
        PcState.Current => T("State.CurrentHelp"),
        PcState.Pending => T("State.PendingHelp"),
        PcState.Running => T("State.RunningHelp"),
        PcState.Failed => T("State.FailedHelp"),
        PcState.NoResponse => T("State.NoResponseHelp"),
        _ => "",
    };
}
