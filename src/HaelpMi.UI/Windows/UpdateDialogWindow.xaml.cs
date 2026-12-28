using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using HaelpMi.Core.Diagnostics;
using HaelpMi.Core.UpdateArea;
using HaelpMi.UI.Helpers;

namespace HaelpMi.UI.Windows;

/// <summary>
/// Stellt jeden <see cref="UpdateDialog"/> des Bereichs „Updates“ dar. Knöpfe ohne Folge stehen links, der Knopf mit Folge rechts;
/// den Fokus bekommt der Knopf mit <see cref="DialogButton.IsDefault"/>, nie automatisch „Für alle PCs freigeben“.
/// </summary>
public partial class UpdateDialogWindow : Window
{
    public const string CancelId = "cancel";

    private readonly UpdateDialog _dialog;
    private readonly Func<string, Task<string?>>? _onAction;
    private readonly List<Button> _buttons = [];
    private bool _busy;

    /// <summary>Kennung des gedrückten Knopfs; <see cref="CancelId"/> bei Esc oder Schließen.</summary>
    public string ResultId { get; private set; } = CancelId;

    /// <param name="onAction">
    /// Wird für Knöpfe mit Folge (<see cref="DialogButton.IsAction"/>) aufgerufen. Liefert sie einen Text, bleibt das Fenster offen und
    /// zeigt ihn als Fehler; bei <c>null</c> schließt das Fenster. Ohne sie schließt jeder Knopf sofort.
    /// </param>
    public UpdateDialogWindow(UpdateDialog dialog, Func<string, Task<string?>>? onAction = null)
    {
        InitializeComponent();
        _dialog = dialog;
        _onAction = onAction;

        Title = dialog.Title;
        TitleText.Text = dialog.Title;
        AutomationProperties.SetName(this, dialog.Title);

        if (dialog.Warning is { } warning)
        {
            WarningText.Text = warning;
            AutomationProperties.SetName(WarningBorder, warning);
            WarningBorder.Visibility = Visibility.Visible;
        }

        foreach (var paragraph in dialog.Paragraphs)
        {
            ParagraphPanel.Children.Add(new TextBlock { Text = paragraph, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 10) });
        }

        foreach (var section in dialog.Sections ?? [])
        {
            var lines = new StackPanel { Margin = new Thickness(0, 6, 0, 0) };
            foreach (var line in section.Lines)
            {
                lines.Children.Add(new TextBlock { Text = line, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 6) });
            }

            SectionPanel.Children.Add(new Expander { Header = new TextBlock { Text = section.Title }, IsExpanded = section.Expanded, Content = lines, Margin = new Thickness(0, 0, 0, 6) });
        }

        if (dialog.Technical is { Count: > 0 } technical)
        {
            UpdateLabels.SetHeader(TechnicalExpander, UpdateTexts.Get("Technical.Title"));
            TechnicalBox.Text = string.Join(Environment.NewLine, technical);
            AutomationProperties.SetName(TechnicalBox, UpdateTexts.Get("Technical.Title"));
            CopyButtonText.Text = UpdateTexts.Get("Technical.Copy");
            TechnicalExpander.Visibility = Visibility.Visible;
        }

        AuditText.Text = dialog.AuditLine ?? "";
        AuditText.Visibility = dialog.AuditLine is null ? Visibility.Collapsed : Visibility.Visible;
        ShowError(dialog.Error);

        foreach (var button in dialog.Buttons)
        {
            var control = new Button { Content = new TextBlock { Text = button.Text }, Padding = new Thickness(16, 7, 16, 7), Margin = new Thickness(0, 0, 8, 0), Tag = button };
            AutomationProperties.SetName(control, button.Text);
            AutomationProperties.SetAutomationId(control, "UpdateDialogButton_" + button.Id);
            if (button.IsAction)
            {
                control.Margin = new Thickness(8, 0, 0, 0);
                control.Style = (Style)FindResource(button.IsDestructive ? "DangerButtonStyle" : "AccentButtonStyle");
                RightButtons.Children.Add(control);
            }
            else
            {
                LeftButtons.Children.Add(control);
            }

            control.Click += Button_Click;
            _buttons.Add(control);
        }
    }

    /// <summary>Zeigt oder löscht den Fehlertext im Fenster.</summary>
    public void ShowError(string? text)
    {
        ErrorText.Text = text ?? "";
        ErrorBorder.Visibility = string.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible;
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        var focus = _buttons.FirstOrDefault(b => ((DialogButton)b.Tag).IsDefault) ?? _buttons.FirstOrDefault();
        focus?.Focus();
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && !_busy)
        {
            ResultId = CancelId;
            Close();
            e.Handled = true;
        }
    }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        // Während eine Aktion läuft, bleibt das Fenster offen, damit das Ergebnis nicht verloren geht.
        e.Cancel = _busy;
        base.OnClosing(e);
    }

    private async void Button_Click(object sender, RoutedEventArgs e)
    {
        var button = (DialogButton)((Button)sender).Tag;
        if (!button.IsAction || _onAction is null)
        {
            ResultId = button.Id;
            Close();
            return;
        }

        SetBusy(true);
        try
        {
            var error = await _onAction(button.Id);
            if (error is null)
            {
                ResultId = button.Id;
                SetBusy(false);
                Close();
                return;
            }

            ShowError(error);
        }
        catch (Exception ex)
        {
            ActionErrorHandler.Show(this, _dialog.Id, ex);
        }

        SetBusy(false);
        _buttons.FirstOrDefault(b => ReferenceEquals(b, sender))?.Focus();
    }

    private void SetBusy(bool busy)
    {
        _busy = busy;
        BusyBar.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        AutomationProperties.SetName(BusyBar, UpdateTexts.Get("Overview.Loading"));
        foreach (var button in _buttons)
        {
            button.IsEnabled = !busy;
        }
    }

    private async void CopyButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var ok = await ClipboardCopier.TryCopyAsync(TechnicalBox.Text);
            CopyStatusText.Text = UpdateTexts.Get(ok ? "Technical.Copied" : "Technical.CopyFailed");
        }
        catch (Exception ex)
        {
            CrashLogger.Log(nameof(HaelpMi.UI), "UpdateDialogWindow.Copy", ex);
            CopyStatusText.Text = UpdateTexts.Get("Technical.CopyFailed");
        }
    }
}
