using System.Windows;

namespace HaelpMi.InstallCreator;

/// <summary>Nur der Rahmen; Inhalt und Ablauf stecken in <see cref="AnmeldeAnsicht"/>.</summary>
public partial class AnmeldeFenster : Window
{
    public AnmeldeFenster()
    {
        InitializeComponent();
        Ansicht.Angemeldet += (_, _) => DialogResult = true;
        Ansicht.Abgebrochen += (_, _) => DialogResult = false;
        // Während bw läuft, entstünde sonst nach dem Abmelden noch eine offene Sitzung.
        Closing += (_, e) =>
        {
            if (Ansicht.Beschaeftigt)
            {
                e.Cancel = true;
                Ansicht.AnmeldungAbbrechen();
            }
        };
    }
}
