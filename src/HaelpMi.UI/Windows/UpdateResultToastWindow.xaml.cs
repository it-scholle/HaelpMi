using System.Windows;
using System.Windows.Automation;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using HaelpMi.Core.UpdateArea;

namespace HaelpMi.UI.Windows;

/// <summary>
/// Unaufdringliche Meldung unten rechts nach einem Update (Entwurf Abschnitt 8). Symbol und Text, nie nur Farbe; verschwindet von selbst.
/// </summary>
public partial class UpdateResultToastWindow : Window
{
    private readonly DispatcherTimer _autoClose = new() { Interval = TimeSpan.FromSeconds(10) };

    /// <param name="success"><c>true</c>: „HälpMi wurde auf Update … aktualisiert.“; <c>false</c>: Hinweis auf den alten Zustand.</param>
    /// <param name="version">Die neue Version bei Erfolg; bei <c>null</c> steht die Meldung ohne Nummer.</param>
    public UpdateResultToastWindow(bool success, string? version = null)
    {
        InitializeComponent();
        var text = success ? UpdateNoticeModel.DoneText(version) : UpdateNoticeModel.FailedText();
        MessageText.Text = text;
        AutomationProperties.SetName(this, text);
        AutomationProperties.SetName(CloseButton, UpdateTexts.Get("Btn.Close"));
        if (!success)
        {
            Card.Background = (Brush)FindResource("BannerBackgroundBrush");
            Icon.Tag = FindResource("Icon.TriangleAlert");
        }

        _autoClose.Tick += (_, _) =>
        {
            _autoClose.Stop();
            AnimateOutAndClose();
        };
        Loaded += (_, _) => AnimateIn();
    }

    private void AnimateIn()
    {
        var area = SystemParameters.WorkArea;
        Left = area.Right - Width - 16;
        var target = area.Bottom - ActualHeight - 16;
        Top = target + 36;
        Opacity = 0;
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        BeginAnimation(TopProperty, new DoubleAnimation(Top, target, TimeSpan.FromMilliseconds(280)) { EasingFunction = ease });
        BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(280)));
        _autoClose.Start();
    }

    private void AnimateOutAndClose()
    {
        var fade = new DoubleAnimation(Opacity, 0, TimeSpan.FromMilliseconds(200));
        fade.Completed += (_, _) => Close();
        BeginAnimation(OpacityProperty, fade);
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        _autoClose.Stop();
        AnimateOutAndClose();
    }
}
