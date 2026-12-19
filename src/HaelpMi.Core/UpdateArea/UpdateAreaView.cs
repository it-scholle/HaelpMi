using HaelpMi.Core.UpdateDistribution;

namespace HaelpMi.Core.UpdateArea;

/// <param name="Symbol">Das Zeichen vor dem Zustand (✔ ⏳ ⏻ 🔔 ! ■ ◌); nie wird ein Zustand nur über Farbe gezeigt.</param>
/// <param name="StateText">Symbol und Text, wie sie in der Spalte „Zustand“ stehen.</param>
/// <param name="ScreenReader">Name für Screenreader: Gerät, Raum, Update und Zustand in ganzen Sätzen.</param>
public sealed record PcRowView(PcRow Row, string Symbol, string StateText, string VersionText, string ScreenReader, bool HasSolution);

public sealed record StepView(string Title, string Reason, bool Done, bool Current);

/// <summary>Die fertigen Texte für den Reiter „Updates“, nach <see cref="UpdateAreaSnapshot"/> und Entwurf (Abschnitt 1).</summary>
public sealed record UpdateAreaViewModel(
    string Intro,
    string TaskText,
    string? ButtonId,
    string? ButtonText,
    string StatusLine,
    string CurrentStepTitle,
    IReadOnlyList<string> CurrentStepLines,
    string AllStepsTitle,
    IReadOnlyList<StepView> Steps,
    string? WhoWhen,
    string? Banner,
    string? InfoLine,
    string? AdminPcsLine,
    bool ShowsPcStateColumn,
    string NoDistributionText,
    IReadOnlyList<PcRowView> Rows,
    IReadOnlyList<string> Technical,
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
            T("Intro.Steps") + "\n\n" + T("Intro.Explain") + "\n\n" + T("Intro.AlarmStays"),
            taskText, buttonId, buttonText,
            $"{T("Overview.AlarmWorks")} {T("Overview.HaveUpdate", s.UpToDatePcs, s.TotalPcs)}",
            StepTitle(s), StepLines(s), T("Overview.AllSteps") + $" ({AllStepsSummary(s)})", Steps(s),
            WhoWhen(s), Banner(s), s.CanAdminister ? null : T("Overview.NotAdminHint"),
            s.AdminPcCount > 1 ? T("Overview.AdminPcsAvailable", s.AdminPcCount) : null,
            allDevices || s.Release is { Stopped: true } || s.AutoHalt is not null, T("Overview.NoDistribution"),
            [.. s.Rows.Select(r => RowView(s, r))],
            [.. s.TechnicalLines],
            s.OwnFailedVersion is not null && s.OwnFailedVersion == s.NewestImported,
            CanReadMore(s) ? "import" : null, CanReadMore(s) ? T("Btn.Import") : null);
    }

    /// <summary>Neue Update-Dateien lassen sich einlesen, auch wenn die Aufgabe gerade etwas anderes ist (laufende oder angehaltene Verteilung, Freigabe offen).</summary>
    private static bool CanReadMore(UpdateAreaSnapshot s) =>
        s.CanAdminister && s.Task is UpdateTask.Running or UpdateTask.AutoHalted or UpdateTask.UpdateThisPc or UpdateTask.ApproveAll;

    private static (string Text, string? ButtonId, string? ButtonText) Task(UpdateAreaSnapshot s) => s.Task switch
    {
        UpdateTask.ReadFiles => (T("Task.Import.Text"), "import", T("Btn.Import")),
        UpdateTask.UpdateThisPc => (T("Task.ThisPc.Text"), "this-pc", T("Btn.ThisPc")),
        UpdateTask.ApproveAll => (T("Task.All.Text"), "all", T("Btn.All")),
        UpdateTask.Running => (T("Task.Running.Text"), "stop", T("Btn.Stop")),
        UpdateTask.AutoHalted => (T("Task.AutoHalted.Text"), "confirm-stop", T("Btn.ConfirmStop")),
        UpdateTask.Resign => (T("Task.Resign.Text"), "resign", T("Btn.Resign")),
        UpdateTask.Conflict => (T("Task.Conflict.Text"), "all", T("Btn.All")),
        UpdateTask.Syncing => (T("Task.Syncing.Text"), null, null),
        _ => (T("Task.NoAdmin.Text"), null, null),
    };

    private static int StepNumber(UpdateAreaSnapshot s) => s.Task switch
    {
        UpdateTask.ReadFiles => 1,
        UpdateTask.UpdateThisPc => 2,
        _ => 3,
    };

    private static string StepTitle(UpdateAreaSnapshot s) => T("Overview.StepOf", StepNumber(s), StepName(StepNumber(s)));

    private static string StepName(int step) => step switch
    {
        1 => T("Overview.Step1"),
        2 => T("Overview.Step2"),
        _ => T("Overview.Step3"),
    };

    private static IReadOnlyList<string> StepLines(UpdateAreaSnapshot s)
    {
        var lines = new List<string>();
        if (s.OwnRun is { } run && s.Task == UpdateTask.ApproveAll)
        {
            lines.Add(run.RuntimeKnown
                ? run.ErrorCount == 0
                    ? T("Overview.OwnRuns", s.OwnName, s.OwnRoom, UpdateAreaDialogs.Duration(run.RuntimeSeconds), run.InstalledVersion)
                    : T("Overview.OwnRunsErrors", s.OwnName, s.OwnRoom, UpdateAreaDialogs.Duration(run.RuntimeSeconds), run.InstalledVersion, run.ErrorCount)
                : T("Overview.OwnRunsUnknown", s.OwnName, s.OwnRoom, run.InstalledVersion));
        }

        if (s.Task is UpdateTask.ApproveAll or UpdateTask.UpdateThisPc or UpdateTask.ReadFiles)
        {
            lines.Add(T("Overview.ButtonRule"));
        }

        return lines;
    }

    private static string AllStepsSummary(UpdateAreaSnapshot s)
    {
        var done = new List<string>();
        if (s.Task != UpdateTask.ReadFiles)
        {
            done.Add(T("Overview.StepDone1"));
        }

        if (s.Task is UpdateTask.ApproveAll or UpdateTask.Running or UpdateTask.AutoHalted)
        {
            done.Add(T("Overview.StepDone2"));
        }

        return string.Join(", ", done);
    }

    private static IReadOnlyList<StepView> Steps(UpdateAreaSnapshot s)
    {
        var current = StepNumber(s);
        var finished = s.Task is UpdateTask.Running or UpdateTask.AutoHalted;
        return
        [
            new(T("Overview.Step1"), current < 1 ? "" : T("Overview.Step1Reason"), current > 1 || finished, current == 1),
            new(T("Overview.Step2"), current < 2 ? T("Overview.Step1Reason") : "", current > 2 || finished, current == 2),
            new(T("Overview.Step3"), current < 3 ? T("Overview.Step3Reason") : "", finished, current == 3),
        ];
    }

    private static string? WhoWhen(UpdateAreaSnapshot s)
    {
        if (s.AutoHalt is { } halt)
        {
            return halt.FailedDevices == 1
                ? T("Who.AutoHaltedOne", UpdateAreaDialogs.Date(halt.At), UpdateAreaDialogs.Time(halt.At))
                : T("Who.AutoHalted", UpdateAreaDialogs.Date(halt.At), UpdateAreaDialogs.Time(halt.At), halt.FailedDevices);
        }

        if (s.Release is not { IssuedBy: { } by, IssuedAt: { } at } release)
        {
            return null;
        }

        var key = release.Stopped ? "Who.Stopped" : release.AllDevices ? "Who.Released" : "Who.ReleasedThisPc";
        return T(key, by, UpdateAreaDialogs.Date(at), UpdateAreaDialogs.Time(at));
    }

    private static string? Banner(UpdateAreaSnapshot s) =>
        s.AutoHalt is not null ? T("Overview.AutoHaltedBanner")
        : s.Release is { Stopped: true } ? T("Overview.HaltedBanner")
        : null;

    private static PcRowView RowView(UpdateAreaSnapshot s, PcRow row)
    {
        var (symbol, text, name) = row.State switch
        {
            PcState.Current => ("✔", T("State.Current"), T("State.CurrentName")),
            PcState.Pending => ("⏳", T("State.Pending"), T("State.PendingName")),
            PcState.Offline => ("⏻", T("State.Offline"), T("State.OfflineName")),
            PcState.AlarmRunning => ("🔔", T("State.AlarmRunning"), T("State.AlarmRunningName")),
            PcState.Failed => ("!", T("State.Failed"), T("State.FailedName")),
            PcState.Halted => ("■", T("State.Halted"), T("State.HaltedName")),
            PcState.NotConfirmed => ("◌", T("State.NotConfirmed"), T("State.NotConfirmedName")),
            _ => ("", "", ""),
        };
        var version = row.Version ?? T("Overview.UnknownVersion");
        return new PcRowView(
            row, symbol, text, version,
            $"{row.Name}, {row.Room}, {T("Overview.ColUpdate")} {version}" + (name.Length > 0 ? $", {name}" : ""),
            row.State == PcState.Failed);
    }

    /// <summary>Die Erklärung zu einem Zustand für die Kurzhilfe in der Liste.</summary>
    public static string StateHelp(PcState state) => state switch
    {
        PcState.Pending => T("State.PendingHelp"),
        PcState.Offline => T("State.OfflineHelp"),
        PcState.AlarmRunning => T("State.AlarmHelp"),
        PcState.NotConfirmed => T("State.NotConfirmedHelp"),
        PcState.Halted => T("State.HaltedHelp"),
        _ => "",
    };
}
