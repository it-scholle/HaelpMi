using HaelpMi.Core.UpdateDistribution;

namespace HaelpMi.Core.UpdateArea;

/// <param name="Symbol">Name des Design-System-Icons vor dem Zustand (<c>Icon.</c> plus Name in <c>design/xaml/Design.xaml</c>); nie wird ein Zustand nur über Farbe gezeigt.</param>
/// <param name="StateText">Das Zustandswort ohne Symbol, wie es in der Spalte „Zustand“ steht.</param>
/// <param name="ScreenReader">Name für Screenreader: Gerät, Raum, Update und Zustand in ganzen Sätzen.</param>
public sealed record PcRowView(PcRow Row, string Symbol, string StateText, string VersionText, string ScreenReader, bool HasSolution);

/// <summary>Die fertigen Texte für den Reiter „Updates“: eine Aufgabenzeile mit höchstens zwei Knöpfen, ein Banner und die PC-Liste.</summary>
public sealed record UpdateAreaViewModel(
    string TaskText,
    string? ButtonId,
    string? ButtonText,
    string? Banner,
    bool ShowsPcStateColumn,
    string NoDistributionText,
    IReadOnlyList<PcRowView> Rows,
    bool ThisPcFailedHint,
    string? SecondaryButtonId = null,
    string? SecondaryButtonText = null);

public static class UpdateAreaView
{
    private static string T(string key) => UpdateTexts.Get(key);

    private static string T(string key, params object?[] args) => UpdateTexts.Get(key, args);

    public static UpdateAreaViewModel Build(UpdateAreaSnapshot s)
    {
        var (taskText, buttonId, buttonText) = Task(s);
        var allDevices = s.Release is { AllDevices: true, Stopped: false };
        return new UpdateAreaViewModel(
            taskText, buttonId, buttonText,
            Banner(s),
            allDevices || s.Release is { Stopped: true } || s.AutoHalt is not null, T("Overview.NoDistribution"),
            [.. s.Rows.Select(r => RowView(s, r))],
            s.OwnFailedVersion is not null && s.OwnFailedVersion == s.NewestImported,
            CanReadMore(s) ? "import" : null, CanReadMore(s) ? T("Btn.Import") : null);
    }

    /// <summary>Neue Update-Dateien lassen sich einlesen, auch wenn die Aufgabe gerade etwas anderes ist (laufende oder angehaltene Verteilung, Freigabe offen).</summary>
    private static bool CanReadMore(UpdateAreaSnapshot s) =>
        s.CanAdminister && s.Task is UpdateTask.Running or UpdateTask.AutoHalted or UpdateTask.UpdateThisPc or UpdateTask.ApproveAll;

    private static (string Text, string? ButtonId, string? ButtonText) Task(UpdateAreaSnapshot s) => s.Task switch
    {
        UpdateTask.UpdateThisPc => (T("Task.Rollout.Text", s.NewestImported ?? s.InstalledVersion), "this-pc", T("Btn.ThisPc")),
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

    private static PcRowView RowView(UpdateAreaSnapshot s, PcRow row)
    {
        var (symbol, text, name) = row.State switch
        {
            PcState.Current => ("CircleCheck", T("State.Current"), T("State.CurrentName")),
            PcState.Running => ("Play", T("State.Running"), T("State.RunningName")),
            PcState.Pending => ("Hourglass", T("State.Pending"), T("State.PendingName")),
            PcState.Offline => ("Power", T("State.Offline"), T("State.OfflineName")),
            PcState.AlarmRunning => ("Bell", T("State.AlarmRunning"), T("State.AlarmRunningName")),
            PcState.Failed => ("CircleAlert", T("State.Failed"), T("State.FailedName")),
            PcState.AwaitingReport => ("CircleDashed", T("State.AwaitingReport"), T("State.AwaitingReportName")),
            PcState.Halted => ("Square", T("State.Halted"), T("State.HaltedName")),
            PcState.NotConfirmed => ("Circle", T("State.NotConfirmed"), T("State.NotConfirmedName")),
            _ => ("", "", ""),
        };
        var version = row.Version ?? T("Overview.UnknownVersion");
        var shownVersion = row.Version is null ? version : "v " + version;
        return new PcRowView(
            row, symbol, text, shownVersion,
            $"{row.Name}, {row.Room}, {T("Overview.ColUpdate")} {version}" + (name.Length > 0 ? $", {name}" : ""),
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
        _ => "",
    };
}
