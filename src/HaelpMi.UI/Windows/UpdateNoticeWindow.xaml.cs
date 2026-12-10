using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Input;
using System.Windows.Threading;
using HaelpMi.Core.UpdateArea;

using HaelpMi.UI.Helpers;

namespace HaelpMi.UI.Windows;

public enum UpdateNoticeChoice
{
    /// <summary>„In 1 Stunde erinnern“ bzw. beim letzten Mal „In 1 Stunde aktualisieren“; auch Esc und das Schließen-Kreuz.</summary>
    Remind,

    UpdateNow,

    /// <summary>Der Agent hat das Fenster von sich aus geschlossen (zum Beispiel weil ein Alarm beginnt); der Nutzer hat nichts gewählt.</summary>
    Closed,
}

/// <summary>
/// Hinweis „HälpMi wird aktualisiert“ am PC der Nutzer. Der Agent zeigt ihn mit <see cref="Window.Show()"/> und wartet auf
/// <see cref="Completion"/>; nie während eines Alarms (das entscheidet <c>UpdateGate</c>).
/// </summary>
public partial class UpdateNoticeWindow : Window
{
    private static readonly TimeSpan ConfirmationTime = TimeSpan.FromSeconds(4);

    private readonly UpdateNoticeModel _model;
    private readonly DateTimeOffset _confirmAt;
    private readonly TaskCompletionSource<UpdateNoticeChoice> _completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private bool _closeAllowed;

    /// <summary>Wird erfüllt, sobald der Nutzer gewählt hat oder der Agent das Fenster schließt.</summary>
    public Task<UpdateNoticeChoice> Completion => _completion.Task;

    /// <param name="model">Texte und Knöpfe, aus <see cref="UpdateNoticeModel.Build"/>.</param>
    /// <param name="confirmAt">Wann die Erinnerung kommt bzw. das Update beginnt (für die Zeile „Erinnerung um 14:05“).</param>
    public UpdateNoticeWindow(UpdateNoticeModel model, DateTimeOffset confirmAt)
    {
        InitializeComponent();
        _model = model;
        _confirmAt = confirmAt;
        Title = model.Title;
        TitleText.Text = model.Title;
        LeadText.Text = model.Lead;
        CountdownText.Text = model.CountdownLine;
        UpdateLabels.Set(RemindButton, model.Remind.Text);
        UpdateLabels.Set(UpdateNowButton, model.UpdateNow.Text);
        AutomationProperties.SetName(this, model.Title);
        AutomationProperties.SetName(RemindButton, model.Remind.Text);
        AutomationProperties.SetName(UpdateNowButton, model.UpdateNow.Text);
    }

    /// <summary>Schließt das Fenster, ohne dass der Nutzer gewählt hat (<see cref="UpdateNoticeChoice.Closed"/>).</summary>
    public void CloseWithoutAnswer()
    {
        _completion.TrySetResult(UpdateNoticeChoice.Closed);
        _closeAllowed = true;
        Close();
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        var area = SystemParameters.WorkArea;
        Left = area.Right - ActualWidth - 16;
        Top = area.Bottom - ActualHeight - 16;
        RemindButton.Focus();

        // Der Screenreader liest den Hinweis beim Erscheinen vor.
        var peer = UIElementAutomationPeer.CreatePeerForElement(LeadText);
        peer?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }

    private async void RemindButton_Click(object sender, RoutedEventArgs e) => await ChooseAsync(UpdateNoticeChoice.Remind);

    private async void UpdateNowButton_Click(object sender, RoutedEventArgs e) => await ChooseAsync(UpdateNoticeChoice.UpdateNow);

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            _ = ChooseAsync(UpdateNoticeChoice.Remind);
        }
    }

    private void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
    {
        if (!_closeAllowed && !_completion.Task.IsCompleted)
        {
            // Das Schließen-Kreuz zählt als „In 1 Stunde erinnern“.
            _completion.TrySetResult(UpdateNoticeChoice.Remind);
        }
    }

    private async Task ChooseAsync(UpdateNoticeChoice choice)
    {
        if (_completion.Task.IsCompleted)
        {
            return;
        }

        _completion.TrySetResult(choice);
        if (choice == UpdateNoticeChoice.Remind)
        {
            ButtonRow.IsEnabled = false;
            ConfirmText.Text = _model.ConfirmationLine(_confirmAt);
            ConfirmText.Visibility = Visibility.Visible;
            await Task.Delay(ConfirmationTime);
        }

        _closeAllowed = true;
        Close();
    }
}
