using System.Windows;
using System.Windows.Automation;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using HaelpMi.Core.UpdateArea;

namespace HaelpMi.UI.Windows;

/// <summary>
/// Unaufdringliche Meldung unten rechts nach Beginn und Ende eines Updates. Symbol und Text, nie nur Farbe; verschwindet von selbst.
/// </summary>
public partial class UpdateResultToastWindow : Window
{
    private readonly DispatcherTimer _autoClose = new() { Interval = TimeSpan.FromSeconds(10) };

    /// <param name="kind">Beginn, Ende oder Fehler; die Texte stehen in <see cref="UpdateToastModel"/>.</param>
    public UpdateResultToastWindow(UpdateToastKind kind)
    {
        InitializeComponent();
        var text = UpdateToastModel.TextFor(kind);
        MessageText.Text = text;
        AutomationProperties.SetName(this, text);
        AutomationProperties.SetName(CloseButton, UpdateTexts.Get("Btn.Close"));
        if (kind == UpdateToastKind.Failed)
        {
            Card.Background = (Brush)FindResource("BannerBackgroundBrush");
            Icon.Tag = FindResource("Icon.TriangleAlert");
        }
        else if (kind == UpdateToastKind.Starting)
        {
            Icon.Tag = FindResource("Icon.Power");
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
