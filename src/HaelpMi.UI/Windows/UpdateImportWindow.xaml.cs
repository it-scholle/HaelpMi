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
        public string? Example { get; init; }
        public required string Filter { get; init; }
        public string? Path { get; set; }
        public required TextBlock PathText { get; init; }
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
        LeadText.Text = UpdateTexts.Get(update ? "Import.Lead" : "Trust.Lead");
        ExplainText.Text = update ? UpdateTexts.Get("Import.Explain") : "";
        ExplainText.Visibility = update ? Visibility.Visible : Visibility.Collapsed;
        HelpText.Text = update ? UpdateTexts.Get("Import.NoFiles") + " " + UpdateTexts.NoOwnIt(supportContact) : "";
        HelpText.Visibility = update ? Visibility.Visible : Visibility.Collapsed;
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
            _main1 = AddRow(FilePanel, "Import.File1", "Import.File1Example", "*.exe|*.exe");
            _main2 = AddRow(FilePanel, "Import.File2", "Import.File2Example", "*.manifest|*.manifest");
        }
        else
        {
            _main1 = AddRow(FilePanel, "Trust.File", null, "*.bin|*.bin");
        }
    }

    private FileRow AddRow(Panel parent, string labelKey, string? exampleKey, string filter)
    {
        var label = UpdateTexts.Get(labelKey);
        var pathText = new TextBlock { TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0) };
        var row = new FileRow { Label = label, Example = exampleKey is null ? null : UpdateTexts.Get(exampleKey), Filter = filter, PathText = pathText };
        var button = new Button { Content = new TextBlock { Text = UpdateTexts.Get("Btn.Choose") }, Padding = new Thickness(12, 4, 12, 4) };
        AutomationProperties.SetName(button, UpdateTexts.Get("Btn.Choose") + ": " + label);
        AutomationProperties.SetAutomationId(button, $"{(parent as FrameworkElement)?.Name}_{labelKey}");
        button.Click += async (_, _) => await ChooseAsync(row);

        var head = new DockPanel { Margin = new Thickness(0, 6, 0, 0) };
        DockPanel.SetDock(button, Dock.Right);
        head.Children.Add(button);
        head.Children.Add(new TextBlock { Text = label, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center });
        parent.Children.Add(head);
        if (row.Example is not null)
        {
            parent.Children.Add(new TextBlock { Text = row.Example, Foreground = (System.Windows.Media.Brush)FindResource("TextSecondaryBrush"), FontSize = 12 });
        }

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

        row.Path = dialog.FileName;
        row.PathText.Text = dialog.FileName;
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
                ShowOk(UpdateTexts.Get("Import.Ok", reply.Version));
                ShowBridge(reply.BridgeVersion);
                if (_bridge1?.Path is not null && _bridge2?.Path is not null && !await CheckBridgeAsync(run))
                {
                    return;
                }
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
            BridgeMissing.Text = UpdateTexts.Get("Import.Bridge.Missing");
            _bridge1 = AddRow(BridgeFilePanel, "Import.File1", "Import.File1Example", "*.exe|*.exe");
            _bridge2 = AddRow(BridgeFilePanel, "Import.File2", "Import.File2Example", "*.manifest|*.manifest");
        }

        BridgePanel.Visibility = Visibility.Visible;
    }

    private void ShowOk(string text)
    {
        StatusText.Text = text;
        StatusText.Foreground = (System.Windows.Media.Brush)FindResource("TextPrimaryBrush");
        TechnicalExpander.Visibility = Visibility.Collapsed;
    }

    private void ShowFailure(string text, string? detail)
    {
        StatusText.Text = "✖ " + text;
        StatusText.Foreground = (System.Windows.Media.Brush)FindResource("TextPrimaryBrush");
        TechnicalBox.Text = detail ?? "";
        TechnicalExpander.Visibility = string.IsNullOrEmpty(detail) ? Visibility.Collapsed : Visibility.Visible;
    }

    private void SetBusy(bool busy, string? text)
    {
        _busy = busy;
        BusyBar.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        if (text is not null)
        {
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
