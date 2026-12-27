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
    private readonly UpdateToastKind _kind;

    /// <param name="kind">Beginn, Ende oder Fehler; die Texte stehen in <see cref="UpdateToastModel"/>.</param>
    /// <param name="details">Zweite Zeile; nur bei einem Fehlschlag.</param>
    public UpdateResultToastWindow(UpdateToastKind kind, string? details = null)
    {
        // Höchstens eine Update-Meldung: Die neue ersetzt die vorige.
        // Der Fenster-Konstruktor hat dieses Fenster schon in Application.Windows eingetragen.
        foreach (var other in Open().Where(t => t != this))
        {
            other.Close();
        }

        InitializeComponent();
        _kind = kind;
        var text = UpdateToastModel.TextFor(kind);
        MessageText.Text = text;
        AutomationProperties.SetName(this, details is null ? text : $"{text} {details}");
        if (details is not null)
        {
            DetailText.Text = details;
            DetailText.Visibility = Visibility.Visible;
        }

        AutomationProperties.SetName(CloseButton, UpdateTexts.Get("Btn.Close"));
        if (kind == UpdateToastKind.Failed)
        {
            Card.Background = (Brush)FindResource("BannerBackgroundBrush");
            Icon.Tag = FindResource("Icon.TriangleAlert");
        }
        else if (kind == UpdateToastKind.Starting)
        {
            Icon.Tag = FindResource("Icon.Power");
            // Der Dienst beendet den Agent meist vorher; bei langsamer Sicherung soll die Meldung bis dahin stehen.
            _autoClose.Interval = TimeSpan.FromMinutes(1);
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
        // Andere Meldungen stehen an derselben Ecke; diese setzt sich darüber, statt sie zu verdecken oder verdeckt zu werden.
        var bottom = Application.Current?.Windows.OfType<Window>()
            .Where(w => w != this && w.IsVisible && w is LicenseReminderToastWindow or LicenseLimitToastWindow or DeviceRemovedToastWindow or UpdateResultToastWindow)
            .Select(w => w.Top)
            .DefaultIfEmpty(area.Bottom)
            .Min() ?? area.Bottom;
        var target = Math.Max(area.Top, bottom - ActualHeight - (bottom < area.Bottom ? 8 : 16));
        Top = target + 36;
        Opacity = 0;
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        BeginAnimation(TopProperty, new DoubleAnimation(Top, target, TimeSpan.FromMilliseconds(280)) { EasingFunction = ease });
        BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(280)));
        // Eine Fehlermeldung bleibt stehen, auch bei gesperrtem PC, bis jemand sie schließt.
        if (_kind != UpdateToastKind.Failed)
        {
            _autoClose.Start();
        }
    }

    /// <summary>Der Beginn wurde doch nicht ausgeführt.</summary>
    public static void CloseStarting()
    {
        foreach (var toast in Open().Where(t => t._kind == UpdateToastKind.Starting))
        {
            toast.Close();
        }
    }

    private static List<UpdateResultToastWindow> Open() =>
        Application.Current?.Windows.OfType<UpdateResultToastWindow>().ToList() ?? [];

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
