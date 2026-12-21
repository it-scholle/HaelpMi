using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using HaelpMi.Core.Diagnostics;
using HaelpMi.Core.Storage;
using HaelpMi.Core.UpdateArea;
using HaelpMi.UI.Helpers;
using HaelpMi.UI.Windows;

namespace HaelpMi.UI.Controls;

/// <summary>Eine Zeile der PC-Liste, fertig für die Anzeige.</summary>
public sealed record UpdatesPcItem(
    PcRowView View, string Name, string Room, string VersionText, string StateText, string ScreenReader, string Help, bool HasHelp, string SolutionText,
    System.Windows.Media.Geometry? Icon)
{
    public Visibility SolutionVisibility => View.HasSolution ? Visibility.Visible : Visibility.Collapsed;
}

/// <summary>
/// Reiter „Updates“ im Admin-Dashboard. Zeigt den Stand, den der Agent liefert, und öffnet die Fenster für die einzelnen Schritte;
/// Schlüssel, Dateien und Netz bleiben im Agent. Alle Texte kommen aus Core (<see cref="UpdateAreaView"/>, <see cref="UpdateAreaDialogs"/>).
/// </summary>
public partial class UpdatesTab : UserControl
{
    private Func<UpdateAreaRequest, Task<UpdateAreaReply?>>? _send;
    private Func<string?>? _contact;
    private Window? _owner;
    private UpdateAreaSnapshot? _snapshot;
    private UpdateAreaViewModel? _view;
    private UpdatesAnsichtAktualisierung? _aktualisierung;
    private bool _loading;

    // Kam während des Ladens ein weiterer Anstoß (Geräteliste geändert), wird danach noch einmal geladen statt ihn zu verwerfen.
    private bool _reloadRequested;

    // Letzter erfolgreich angezeigter Stand: wird beim erneuten Öffnen sofort gezeigt und im Hintergrund aufgefrischt.
    private static UpdateAreaSnapshot? _lastSnapshot;

    public UpdatesTab()
    {
        InitializeComponent();
        TaskTitleText.Text = UpdateTexts.Get("Overview.TaskTitle");
        PcsTitleText.Text = UpdateTexts.Get("Overview.PcsTitle");
        TrustListButton.Content = UpdateTexts.Get("Btn.ImportTrustList");
        AutomationProperties.SetName(TrustListButton, UpdateTexts.Get("Btn.ImportTrustList"));
        AutomationProperties.SetName(TaskText, UpdateTexts.Get("Overview.TaskTitle"));
        AutomationProperties.SetName(PcList, UpdateTexts.Get("Overview.PcsTitle"));
        ColPc.Header = UpdateTexts.Get("Overview.ColPc");
        ColRoom.Header = UpdateTexts.Get("Overview.ColRoom");
        ColVersion.Header = UpdateTexts.Get("Overview.ColUpdate");
        ColState.Header = UpdateTexts.Get("Overview.ColState");
        AutomationProperties.SetName(BusyBar, UpdateTexts.Get("Overview.Loading"));
        TrustListButton.Visibility = Visibility.Collapsed;
        Unloaded += (_, _) => StopReportsWatcher();
    }

    // Berichte der Geräte landen im Agent in dieser Datei; der Reiter holt den Stand daraufhin selbst neu (kein Knopf, kein Netz).
    private FileChangeWatcher? _reportsWatcher;

    /// <summary>Ordner und Datei der signierten Berichte im Agent (siehe UpdateDistributionHost).</summary>
    internal static string ReportsFilePath => Path.Combine(AppPaths.RootFolder, "update", "reports.json");

    private void StartReportsWatcher()
    {
        if (_reportsWatcher is not null || !Directory.Exists(Path.GetDirectoryName(ReportsFilePath)))
        {
            return;
        }

        _reportsWatcher = new FileChangeWatcher(ReportsFilePath);
        _reportsWatcher.Changed += async (_, _) =>
        {
            try
            {
                await ReloadAsync();
            }
            catch (Exception ex)
            {
                ActionErrorHandler.Show(_owner, "Updates.Berichte", ex);
            }
        };
    }

    private void StopReportsWatcher()
    {
        _reportsWatcher?.Dispose();
        _reportsWatcher = null;
    }

    /// <summary>Gibt dem Reiter den Weg zum Agent; einmal beim Aufbau des Dashboards.</summary>
    public void Initialize(Func<UpdateAreaRequest, Task<UpdateAreaReply?>> send, Func<string?> supportContact, Window owner, Func<Task<bool>> searchAgain)
    {
        _send = send;
        _contact = supportContact;
        _owner = owner;
        _aktualisierung = new UpdatesAnsichtAktualisierung(searchAgain, LoadSnapshotAsync, Task.Delay, SearchGrace);
    }

    /// <summary>Wartezeit nach der Suche, in der die Geräte antworten, bevor der Stand neu geholt wird (wie im Reiter Geräte / Lizenz).</summary>
    private static readonly TimeSpan SearchGrace = TimeSpan.FromMilliseconds(500);

    /// <summary>Der Stand wurde neu geholt und angezeigt; der Reiter Geräte / Lizenz richtet seine Knöpfe danach aus.</summary>
    public event EventHandler<UpdateAreaSnapshot>? SnapshotLoaded;

    /// <summary>Der zuletzt geholte Stand, auch wenn der Reiter noch nie geöffnet war.</summary>
    public UpdateAreaSnapshot? LastSnapshot => _snapshot;

    /// <summary>Holt den Stand neu, ohne die Geräte zu fragen (etwa wenn sich die Geräteliste geändert hat).</summary>
    public Task<bool> ReloadAsync() => LoadSnapshotAsync();

    /// <summary>Fragt die Geräte nach ihrer Version und holt danach den Stand.</summary>
    public Task<bool> RefreshWithSearchAsync() => _aktualisierung?.AktualisierenAsync() ?? Task.FromResult(false);

    /// <summary>Beim Wählen des Reiters: Gerüst und letzten Stand sofort zeigen, dann im Hintergrund auffrischen.</summary>
    public async Task ShowAsync()
    {
        if (_send is null)
        {
            return;
        }

        StartReportsWatcher();
        if (_lastSnapshot is { } last)
        {
            Apply(last, stale: false);
        }
        else
        {
            TaskText.Text = UpdateTexts.Get("Overview.Loading");
            TaskButton.Visibility = Visibility.Collapsed;
            SecondaryTaskButton.Visibility = Visibility.Collapsed;
        }

        var ok = await RefreshWithSearchAsync();
        if (ok && _snapshot is { } snapshot)
        {
            await OfferPendingDialogAsync(snapshot);
        }
    }

    private Task<bool> RefreshAsync() => LoadSnapshotAsync();

    private async Task<bool> LoadSnapshotAsync()
    {
        var ok = await LoadOnceAsync();
        while (_reloadRequested && !_loading)
        {
            _reloadRequested = false;
            ok = await LoadOnceAsync();
        }

        return ok;
    }

    private async Task<bool> LoadOnceAsync()
    {
        if (_send is null)
        {
            return false;
        }

        if (_loading)
        {
            _reloadRequested = true;
            return false;
        }

        _loading = true;
        BusyBar.Visibility = Visibility.Visible;
        try
        {
            var reply = await _send(new UpdateAreaRequest(UpdateAreaAction.GetSnapshot));
            if (reply?.Snapshot is { } snapshot)
            {
                _lastSnapshot = snapshot;
                Apply(snapshot, stale: false);
                SnapshotLoaded?.Invoke(this, snapshot);
                return true;
            }

            if (_snapshot is { } shown)
            {
                Apply(shown, stale: true);
            }
            else
            {
                TaskText.Text = UpdateTexts.Get("Overview.ServiceNote");
                TaskButton.Visibility = Visibility.Collapsed;
                SecondaryTaskButton.Visibility = Visibility.Collapsed;
            }

            return false;
        }
        catch (Exception ex)
        {
            ActionErrorHandler.Show(_owner, "Updates.Laden", ex);
            return false;
        }
        finally
        {
            _loading = false;
            BusyBar.Visibility = Visibility.Collapsed;
        }
    }

    private void Apply(UpdateAreaSnapshot snapshot, bool stale)
    {
        _snapshot = snapshot;
        var view = UpdateAreaView.Build(snapshot);
        _view = view;

        SetOptional(BannerBorder, BannerText, view.Banner);
        TaskText.Text = view.TaskText;
        TaskButton.Visibility = view.ButtonId is null || !snapshot.CanAdminister ? Visibility.Collapsed : Visibility.Visible;
        TaskButton.Content = view.ButtonText;
        AutomationProperties.SetName(TaskButton, view.ButtonText ?? "");
        SecondaryTaskButton.Visibility = view.SecondaryButtonId is null ? Visibility.Collapsed : Visibility.Visible;
        SecondaryTaskButton.Content = view.SecondaryButtonText;
        AutomationProperties.SetName(SecondaryTaskButton, view.SecondaryButtonText ?? "");
        FailedHintButton.Visibility = view.ThisPcFailedHint ? Visibility.Visible : Visibility.Collapsed;
        FailedHintButton.Content = UpdateTexts.Get("Btn.ViewFailed");
        AutomationProperties.SetName(FailedHintButton, UpdateTexts.Get("Btn.ViewFailed"));

        TrustListButton.Visibility = snapshot.CanAdminister ? Visibility.Visible : Visibility.Collapsed;
        UpdatedAtText.Text = "(" + UpdateTexts.Get("Overview.UpdatedAt", UpdateAreaDialogs.Time(snapshot.CreatedAt)) + ")";
        SetOptional(StaleText, stale ? UpdateTexts.Get("Overview.ShownState", UpdateAreaDialogs.Time(snapshot.CreatedAt)) : null);

        ColState.Width = view.ShowsPcStateColumn ? StateColumnWidth : 0;
        SetOptional(NoDistributionText, view.ShowsPcStateColumn ? null : view.NoDistributionText);
        PcList.ItemsSource = view.Rows.Select(ToItem).ToList();
        ShowCompletion(snapshot);
        UpdateWatch(snapshot);
    }

    private const double StateColumnWidth = 380;

    private UpdatesPcItem ToItem(PcRowView r)
    {
        var help = UpdateAreaView.StateHelp(r.Row.State);
        return new UpdatesPcItem(
            r, r.Row.Name, r.Row.Room, r.VersionText, r.StateText, r.ScreenReader, help, !string.IsNullOrEmpty(help),
            UpdateTexts.Get("Btn.ViewSolution"), r.Symbol.Length == 0 ? null : FindResource("Icon." + r.Symbol) as System.Windows.Media.Geometry);
    }

    private static void SetOptional(TextBlock block, string? text)
    {
        block.Text = text ?? "";
        block.Visibility = string.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible;
    }

    private static void SetOptional(Border border, TextBlock block, string? text)
    {
        block.Text = text ?? "";
        border.Visibility = string.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible;
    }

    // ---- Aufgaben und Fenster
    private string? Contact => _contact?.Invoke();

    private async void TaskButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (_snapshot is { } s && _view?.ButtonId is { } id)
            {
                await RunTaskAsync(s, id);
            }
        }
        catch (Exception ex)
        {
            ActionErrorHandler.Show(_owner, "Updates.Aufgabe", ex);
        }
    }

    private async void SecondaryTaskButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (_snapshot is { } s && _view?.SecondaryButtonId is { } id)
            {
                await RunTaskAsync(s, id);
            }
        }
        catch (Exception ex)
        {
            ActionErrorHandler.Show(_owner, "Updates.Aufgabe", ex);
        }
    }

    private async Task RunTaskAsync(UpdateAreaSnapshot s, string id)
    {
        switch (id)
        {
            case "import":
                await ImportAsync(UpdateImportKind.UpdateFiles);
                break;
            case "this-pc":
                if (s.OwnFailedVersion is { } failed && failed == s.NewestImported)
                {
                    await ConfirmAsync(UpdateAreaDialogs.ThisPcFailed(s, null), UpdateAreaAction.ApproveThisPc);
                }
                else
                {
                    await StartDirectAsync(UpdateAreaAction.ApproveThisPc);
                }

                break;
            case "all":
                await StartDirectAsync(UpdateAreaAction.ApproveAll);
                break;
            case "stop":
                await ConfirmAsync(UpdateAreaDialogs.Stop(s), UpdateAreaAction.Stop);
                break;
            case "confirm-stop":
                await ShowAutoHaltedAsync(s);
                break;
            case "resign":
                await ShowResignAsync(s);
                break;
        }
    }

    /// <summary>Ein Schritt ohne Rückfrage: Knopf, dann die Zeile „Update läuft.“ (keine zweite Meldung) oder der Fehler mit Lösungsweg.</summary>
    private async Task StartDirectAsync(UpdateAreaAction action)
    {
        var reply = await _send!(new UpdateAreaRequest(action));
        if (reply is { Ok: true })
        {
            _expectDone = true;
            FeedbackPanel.Visibility = Visibility.Collapsed;
        }
        else
        {
            ShowFeedback(reply is null
                ? UpdateTexts.Get("Import.Fail.Unreachable") + " " + UpdateTexts.NoOwnIt(Contact)
                : UpdateAreaDialogs.ErrorTextForAction(action, reply.Code, Contact));
        }

        await RefreshAsync();
    }

    // Ein Symbol je Meldung aus dem Design-System; die Bedeutung steht im Text, nie nur im Symbol.
    private void ShowFeedback(string text, bool ok = false)
    {
        FeedbackText.Text = text;
        FeedbackIcon.Tag = FindResource(ok ? "Icon.CircleCheck" : "Icon.CircleAlert");
        FeedbackPanel.Visibility = Visibility.Visible;
    }

    // Nach einem gestarteten Update meldet der Reiter das Ende (alle aktuell oder ein Fehler), sobald der Stand es zeigt.
    private bool _expectDone;

    private void ShowCompletion(UpdateAreaSnapshot snapshot)
    {
        if (!_expectDone)
        {
            return;
        }

        if (snapshot.Rows.Any(r => r.State == PcState.Failed))
        {
            _expectDone = false;
            ShowFeedback(UpdateTexts.Get("Feedback.Failed"));
        }
        else if (snapshot.Task == UpdateTask.ApproveAll)
        {
            _expectDone = false;
            ShowFeedback(UpdateTexts.Get("Feedback.DoneThisPc", snapshot.InstalledVersion), ok: true);
        }
        else if (snapshot.Rows.Any(r => r.State == PcState.Current)
            && snapshot.Rows.All(r => r.State is PcState.Current or PcState.NotConfirmed or PcState.Offline))
        {
            _expectDone = false;
            ShowFeedback(UpdateTexts.Get("Feedback.Done", snapshot.NewestImported ?? snapshot.InstalledVersion), ok: true);
        }
    }

    // Während einer Verteilung wird der Stand alle 10 Sekunden lokal neu gelesen (kein Netzverkehr); sonst ruht der Zeitgeber.
    private static readonly TimeSpan WatchInterval = TimeSpan.FromSeconds(10);
    private System.Windows.Threading.DispatcherTimer? _watch;

    private void UpdateWatch(UpdateAreaSnapshot snapshot)
    {
        var active = IsVisible && (snapshot.OwnUpdateRunning || snapshot.Task == UpdateTask.Running
            || (snapshot.Release is { AllDevices: true, Stopped: false } && snapshot.Rows.Any(r => r.State is PcState.Pending or PcState.Running or PcState.AwaitingReport)));
        if (!active)
        {
            _watch?.Stop();
            return;
        }

        if (_watch is null)
        {
            _watch = new System.Windows.Threading.DispatcherTimer { Interval = WatchInterval };
            _watch.Tick += async (_, _) =>
            {
                try
                {
                    await LoadSnapshotAsync();
                }
                catch (Exception ex)
                {
                    _watch?.Stop();
                    ActionErrorHandler.Show(_owner, "Updates.Neu laden", ex);
                }
            };
        }

        _watch.Start();
    }

    /// <summary>„Aktualisieren“ am eigenen PC im Reiter Geräte / Lizenz: der Schritt „dieser PC“.</summary>
    public async Task OfferToThisPcAsync()
    {
        if (_snapshot is { Task: UpdateTask.UpdateThisPc } s)
        {
            await RunTaskAsync(s, "this-pc");
        }
    }

    /// <summary>„Alle aktualisieren“: zuerst der eigene PC, danach die Freigabe für alle (Regel „erst eigener PC“).</summary>
    public async Task OfferToAllAsync()
    {
        if (_snapshot is not { } s)
        {
            return;
        }

        if (s.Task is UpdateTask.UpdateThisPc or UpdateTask.ApproveAll)
        {
            await RunTaskAsync(s, s.Task == UpdateTask.UpdateThisPc ? "this-pc" : "all");
        }
    }

    private async Task ImportAsync(UpdateImportKind kind)
    {
        if (_send is null)
        {
            return;
        }

        var window = new UpdateImportWindow(kind, _send, Contact) { Owner = _owner };
        window.ShowDialog();
        var reply = window.Reply;
        await RefreshAsync();
        if (kind == UpdateImportKind.TrustList && reply is { Ok: true } && _snapshot is { Task: UpdateTask.Resign } s)
        {
            await ShowResignAsync(s);
        }
    }

    /// <summary>Zeigt einen Dialog; bei „Folge“-Knopf läuft <paramref name="action"/> im Dialog mit Ladeanzeige.</summary>
    private async Task<string> ConfirmAsync(UpdateDialog dialog, UpdateAreaAction action)
    {
        var contact = Contact;
        var window = new UpdateDialogWindow(dialog, async buttonId =>
        {
            if (buttonId == "import")
            {
                return null;
            }

            var reply = await _send!(new UpdateAreaRequest(action));
            return reply is null
                ? UpdateTexts.Get("Import.Fail.Unreachable") + " " + UpdateTexts.NoOwnIt(contact)
                : reply.Ok ? null : UpdateAreaDialogs.ErrorTextForAction(action, reply.Code, contact);
        })
        { Owner = _owner };
        window.ShowDialog();
        await RefreshAsync();
        if (window.ResultId == "import")
        {
            await ImportAsync(UpdateImportKind.UpdateFiles);
        }

        return window.ResultId;
    }

    private async Task ShowAutoHaltedAsync(UpdateAreaSnapshot s)
    {
        var contact = Contact;
        var window = new UpdateDialogWindow(UpdateAreaDialogs.AutoHalted(s), async buttonId =>
        {
            if (buttonId != "ok")
            {
                return null;
            }

            var reply = await _send!(new UpdateAreaRequest(UpdateAreaAction.Stop));
            return reply is null
                ? UpdateTexts.Get("Import.Fail.Unreachable") + " " + UpdateTexts.NoOwnIt(contact)
                : reply.Ok ? null : UpdateAreaDialogs.ErrorTextForAction(UpdateAreaAction.Stop, reply.Code, contact);
        })
        { Owner = _owner };
        window.ShowDialog();
        await RefreshAsync();
        if (window.ResultId == "failed")
        {
            var failed = PcList.Items.OfType<UpdatesPcItem>().FirstOrDefault(i => i.View.Row.State == PcState.Failed);
            if (failed is not null)
            {
                PcList.SelectedItem = failed;
                PcList.ScrollIntoView(failed);
                PcList.Focus();
            }
        }
    }

    private async Task ShowResignAsync(UpdateAreaSnapshot s) =>
        await ConfirmAsync(UpdateAreaDialogs.Resign(s), UpdateAreaAction.Resign);

    /// <summary>Beim Öffnen: Anhalten, neu signieren und Streit werden einmal von selbst angeboten.</summary>
    private async Task OfferPendingDialogAsync(UpdateAreaSnapshot s)
    {
        if (!s.CanAdminister)
        {
            return;
        }

        switch (s.Task)
        {
            case UpdateTask.AutoHalted:
                await ShowAutoHaltedAsync(s);
                break;
            case UpdateTask.Resign:
                await ShowResignAsync(s);
                break;
            case UpdateTask.Conflict:
                var window = new UpdateDialogWindow(UpdateAreaDialogs.Conflict(s)) { Owner = _owner };
                window.ShowDialog();
                if (window.ResultId == "all")
                {
                    await StartDirectAsync(UpdateAreaAction.ApproveAll);
                }

                break;
        }
    }

    private async void FailedHintButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (_snapshot is { } s)
            {
                await ConfirmAsync(UpdateAreaDialogs.ThisPcFailed(s, null), UpdateAreaAction.ApproveThisPc);
            }
        }
        catch (Exception ex)
        {
            ActionErrorHandler.Show(_owner, "Updates.PcFehler", ex);
        }
    }

    private void SolutionButton_Click(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is UpdatesPcItem item && _snapshot is { } s)
        {
            new UpdateDialogWindow(UpdateAreaDialogs.Solution(s, item.View.Row)) { Owner = _owner }.ShowDialog();
        }
    }

    private async void TrustListButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            await ImportAsync(UpdateImportKind.TrustList);
        }
        catch (Exception ex)
        {
            ActionErrorHandler.Show(_owner, "Updates.Sicherheitsliste", ex);
        }
    }

}
