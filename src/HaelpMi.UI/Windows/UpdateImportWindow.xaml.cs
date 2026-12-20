using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using HaelpMi.Core.Diagnostics;
using HaelpMi.Core.UpdateArea;
using HaelpMi.UI.Helpers;
using Microsoft.Win32;

namespace HaelpMi.UI.Windows;

public enum UpdateImportKind
{
    /// <summary>Update-Dateien einlesen (Programmdatei und Echtheitsdatei, optional ein Zwischen-Update).</summary>
    UpdateFiles,

    /// <summary>Sicherheitsliste des Anbieters einlesen.</summary>
    TrustList,
}

/// <summary>
/// Dateien prüfen und einlesen. Erst wenn der Agent die Dateien geprüft hat, ist der Knopf mit Folge bedienbar; der Fokus startet
/// auf „Nichts ändern“. Das Ergebnis steht in <see cref="Reply"/> (<c>null</c> bei „Nichts ändern“).
/// </summary>
public partial class UpdateImportWindow : Window
{
    private sealed class FileRow
    {
        public required string Label { get; init; }
        public required string Filter { get; init; }
        public string? Path { get; set; }
        public required TextBlock PathText { get; init; }

        /// <summary>Zweite, nicht sichtbare Zeile: Ihr Pfad ergibt sich aus der gewählten Datei dieser Zeile.</summary>
        public FileRow? Sibling { get; init; }
    }

    private readonly UpdateImportKind _kind;
    private readonly Func<UpdateAreaRequest, Task<UpdateAreaReply?>> _send;
    private readonly string? _contact;
    private readonly FileRow _main1;
    private readonly FileRow? _main2;
    private FileRow? _bridge1;
    private FileRow? _bridge2;
    private bool _busy;
    private bool _checked;
    private int _checkRun;

    /// <summary>Die letzte Antwort des Agents beim Einlesen; <c>null</c>, wenn nichts eingelesen wurde.</summary>
    public UpdateAreaReply? Reply { get; private set; }

    public UpdateImportWindow(UpdateImportKind kind, Func<UpdateAreaRequest, Task<UpdateAreaReply?>> send, string? supportContact)
    {
        InitializeComponent();
        _kind = kind;
        _send = send;
        _contact = supportContact;

        var update = kind == UpdateImportKind.UpdateFiles;
        Title = UpdateTexts.Get(update ? "Import.Title" : "Trust.Title");
        TitleText.Text = Title;
        AutomationProperties.SetName(this, Title);
        LeadText.Text = update ? "" : UpdateTexts.Get("Trust.Lead");
        LeadText.Visibility = update ? Visibility.Collapsed : Visibility.Visible;
        ExplainText.Text = "";
        ExplainText.Visibility = Visibility.Collapsed;
        HelpText.Text = "";
        HelpText.Visibility = Visibility.Collapsed;
        AuditText.Text = update ? "" : UpdateTexts.Get("Audit.TrustList");
        AuditText.Visibility = update ? Visibility.Collapsed : Visibility.Visible;
        UpdateLabels.SetHeader(TechnicalExpander, UpdateTexts.Get("Technical.Title"));
        AutomationProperties.SetName(TechnicalBox, UpdateTexts.Get("Technical.Title"));
        AutomationProperties.SetName(BusyBar, UpdateTexts.Get("Import.Checking"));

        UpdateLabels.Set(CancelButton, UpdateTexts.Get("Btn.Nothing"));
        AutomationProperties.SetName(CancelButton, UpdateTexts.Get("Btn.Nothing"));
        UpdateLabels.Set(PrimaryButton, UpdateTexts.Get(update ? "Btn.Import" : "Btn.ImportList"));
        AutomationProperties.SetName(PrimaryButton, UpdateTexts.Get(update ? "Btn.Import" : "Btn.ImportList"));

        if (update)
        {
            (_main1, _main2) = AddPairRow(FilePanel);
        }
        else
        {
            _main1 = AddRow(FilePanel, "Trust.File", "*.bin|*.bin");
        }
    }

    /// <summary>Eine sichtbare Zeile für Programm- oder Echtheitsdatei; die Schwesterdatei wird beim Wählen selbst gefunden.</summary>
    private (FileRow Exe, FileRow Manifest) AddPairRow(Panel parent)
    {
        var manifest = new FileRow { Label = "", Filter = "", PathText = new TextBlock() };
        var exe = AddRow(parent, "Import.File1", UpdateTexts.Get("Import.FileFilter"), manifest);
        return (exe, manifest);
    }

    private FileRow AddRow(Panel parent, string labelKey, string filter, FileRow? sibling = null)
    {
        var label = UpdateTexts.Get(labelKey);
        var pathText = new TextBlock { TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0) };
        var row = new FileRow { Label = label, Filter = filter, PathText = pathText, Sibling = sibling };
        var button = new Button { Content = new TextBlock { Text = UpdateTexts.Get("Btn.Choose") }, Padding = new Thickness(12, 4, 12, 4) };
        AutomationProperties.SetName(button, UpdateTexts.Get("Btn.Choose") + ": " + label);
        AutomationProperties.SetAutomationId(button, $"{(parent as FrameworkElement)?.Name}_{labelKey}");
        button.Click += async (_, _) => await ChooseAsync(row);

        var head = new DockPanel { Margin = new Thickness(0, 6, 0, 0) };
        DockPanel.SetDock(button, Dock.Right);
        head.Children.Add(button);
        head.Children.Add(new TextBlock { Text = label, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center });
        parent.Children.Add(head);
        pathText.Margin = new Thickness(0, 2, 0, 0);
        AutomationProperties.SetName(pathText, label);
        parent.Children.Add(pathText);
        return row;
    }

    private async Task ChooseAsync(FileRow row)
    {
        var dialog = new OpenFileDialog { Filter = row.Filter, CheckFileExists = true, Title = row.Label };
        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        var chosen = dialog.FileName;
        if (row.Sibling is not null)
        {
            if (UpdateSiblingFile.Pair(chosen) is not { } pair)
            {
                ShowFailure(UpdateTexts.Get("Import.SiblingMissing", System.IO.Path.GetFileName(chosen)), null);
                return;
            }

            var other = pair.Exe.Equals(chosen, StringComparison.OrdinalIgnoreCase) ? pair.Manifest : pair.Exe;
            if (!System.IO.File.Exists(other))
            {
                _checkRun++;
                _checked = false;
                PrimaryButton.IsEnabled = false;
                ShowFailure(UpdateTexts.Get("Import.SiblingMissing", System.IO.Path.GetFileName(other)), null);
                return;
            }

            row.Path = pair.Exe;
            row.Sibling.Path = pair.Manifest;
            row.PathText.Text = pair.Exe;
            row.PathText.ToolTip = pair.Exe + Environment.NewLine + pair.Manifest;
            await CheckAsync();
            return;
        }

        row.Path = chosen;
        row.PathText.Text = chosen;
        row.PathText.ToolTip = chosen;
        await CheckAsync();
    }

    private bool MainChosen => _main1.Path is not null && (_main2 is null || _main2.Path is not null);

    private async Task CheckAsync()
    {
        _checked = false;
        PrimaryButton.IsEnabled = false;
        if (!MainChosen)
        {
            return;
        }

        var run = ++_checkRun;
        SetBusy(true, UpdateTexts.Get(_kind == UpdateImportKind.UpdateFiles ? "Import.Checking" : "Trust.Checking"));
        try
        {
            var reply = await _send(Request(check: true));
            if (run != _checkRun)
            {
                return;
            }

            if (reply is null)
            {
                ShowFailure(UpdateTexts.Get("Import.Fail.Unreachable") + " " + UpdateTexts.NoOwnIt(_contact), null);
                return;
            }

            if (!reply.Ok)
            {
                ShowFailure(UpdateAreaDialogs.ErrorText(reply.Code, _contact), reply.Detail);
                return;
            }

            if (_kind == UpdateImportKind.UpdateFiles)
            {
                ShowBridge(reply.BridgeVersion);
                if (reply.BridgeVersion is not null)
                {
                    if (_bridge1?.Path is null || _bridge2?.Path is null)
                    {
                        ShowHint(UpdateTexts.Get("Import.Bridge.Pending", reply.BridgeVersion));
                        return;
                    }

                    if (!await CheckBridgeAsync(run))
                    {
                        return;
                    }
                }

                ShowOk(UpdateTexts.Get("Import.Ok", reply.Version));
            }
            else
            {
                ShowOk(reply.PreviousTrustNumber is { } before
                    ? UpdateTexts.Get("Trust.Ok", reply.TrustNumber, before)
                    : UpdateTexts.Get("Trust.OkFirst", reply.TrustNumber));
            }

            _checked = true;
            PrimaryButton.IsEnabled = true;
        }
        catch (Exception ex)
        {
            ActionErrorHandler.Show(this, "UpdateImport.Check", ex);
        }
        finally
        {
            if (run == _checkRun)
            {
                SetBusy(false, null);
            }
        }
    }

    private async Task<bool> CheckBridgeAsync(int run)
    {
        var reply = await _send(new UpdateAreaRequest(UpdateAreaAction.CheckFiles, _bridge2!.Path, _bridge1!.Path));
        if (run != _checkRun)
        {
            return false;
        }

        if (reply is { Ok: true })
        {
            return true;
        }

        ShowFailure(reply is null ? UpdateTexts.Get("Import.Fail.Unreachable") + " " + UpdateTexts.NoOwnIt(_contact) : UpdateAreaDialogs.ErrorText(reply.Code, _contact), reply?.Detail);
        return false;
    }

    private UpdateAreaRequest Request(bool check)
    {
        if (_kind == UpdateImportKind.TrustList)
        {
            return new UpdateAreaRequest(check ? UpdateAreaAction.CheckTrustList : UpdateAreaAction.AcceptTrustList, TrustList: _main1.Path);
        }

        return new UpdateAreaRequest(
            check ? UpdateAreaAction.CheckFiles : UpdateAreaAction.ImportFiles, _main2!.Path, _main1.Path,
            _bridge2?.Path, _bridge1?.Path);
    }

    private void ShowBridge(string? version)
    {
        if (version is null)
        {
            BridgePanel.Visibility = Visibility.Collapsed;
            return;
        }

        if (_bridge1 is null)
        {
            BridgeTitle.Text = UpdateTexts.Get("Import.Bridge.Title");
            BridgeExplain.Text = UpdateTexts.Get("Import.Bridge.Explain", version);
            BridgeMissing.Visibility = Visibility.Collapsed;
            (_bridge1, _bridge2) = AddPairRow(BridgeFilePanel);
        }

        BridgePanel.Visibility = Visibility.Visible;
    }

    private void ShowOk(string text) => ShowStatus(text, "CircleCheck", detail: null);

    private void ShowHint(string text) => ShowStatus(text, "Info", detail: null);

    private void ShowFailure(string text, string? detail) => ShowStatus(text, "CircleAlert", detail);

    // Ein Symbol je Meldung aus dem Design-System; die Bedeutung steht im Text, nie nur im Symbol.
    private void ShowStatus(string text, string icon, string? detail)
    {
        StatusText.Text = text;
        StatusText.Foreground = (System.Windows.Media.Brush)FindResource("TextPrimaryBrush");
        StatusIcon.Tag = FindResource("Icon." + icon);
        StatusIcon.Visibility = Visibility.Visible;
        TechnicalBox.Text = detail ?? "";
        TechnicalExpander.Visibility = string.IsNullOrEmpty(detail) ? Visibility.Collapsed : Visibility.Visible;
    }

    private void SetBusy(bool busy, string? text)
    {
        _busy = busy;
        BusyBar.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        if (text is not null)
        {
            StatusIcon.Visibility = Visibility.Collapsed;
            StatusText.Text = text;
            StatusText.Foreground = (System.Windows.Media.Brush)FindResource("TextSecondaryBrush");
        }
    }

    private async void PrimaryButton_Click(object sender, RoutedEventArgs e)
    {
        if (!_checked || _busy)
        {
            return;
        }

        PrimaryButton.IsEnabled = false;
        SetBusy(true, UpdateTexts.Get("Overview.Loading"));
        try
        {
            var reply = await _send(Request(check: false));
            if (reply is null)
            {
                ShowFailure(UpdateTexts.Get("Import.Fail.Unreachable") + " " + UpdateTexts.NoOwnIt(_contact), null);
                PrimaryButton.IsEnabled = true;
                return;
            }

            if (reply.Ok)
            {
                Reply = reply;
                DialogResult = true;
                return;
            }

            ShowFailure(UpdateAreaDialogs.ErrorText(reply.Code, _contact), reply.Detail);
            if (reply.Code == UpdateAreaCode.TrustServiceFailed)
            {
                // Die Liste ist eingelesen; nur die Übergabe an den Dienst steht aus. Weiter geht es nur mit Schließen.
                Reply = reply;
                UpdateLabels.Set(CancelButton, UpdateTexts.Get("Btn.Close"));
                AutomationProperties.SetName(CancelButton, UpdateTexts.Get("Btn.Close"));
                return;
            }

            PrimaryButton.IsEnabled = true;
        }
        catch (Exception ex)
        {
            CrashLogger.Log(nameof(HaelpMi.UI), "UpdateImportWindow.Import", ex);
            ActionErrorHandler.Show(this, "UpdateImport.Import", ex);
            PrimaryButton.IsEnabled = true;
        }
        finally
        {
            SetBusy(false, null);
        }
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = Reply is { } ? true : false;
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            DialogResult = Reply is { } ? true : false;
            e.Handled = true;
        }
    }

    private void Window_Loaded(object sender, RoutedEventArgs e) => CancelButton.Focus();
}
