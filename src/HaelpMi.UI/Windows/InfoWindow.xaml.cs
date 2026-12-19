using System.Windows;
using HaelpMi.Core.Konfiguration;
using HaelpMi.UI.Helpers;

namespace HaelpMi.UI.Windows;

/// <summary>„Info“ im Menü des HälpMi-Symbols: Rechnername und Programmversion. Die Codes zum Verifizieren stehen in <see cref="VerifizierenWindow"/>.</summary>
public partial class InfoWindow : Window
{
    /// <param name="pcName">Rechnername zur Orientierung.</param>
    /// <param name="version">Installierte Programmversion.</param>
    public InfoWindow(string pcName, string version)
    {
        InitializeComponent();
        PcText.Text = pcName;
        VersionText.Text = $"{PruefanzeigeTexte.Version}: {version}";
        Knopftext.Setze(CloseButton, FreigabeTexte.Schliessen);
        Loaded += (_, _) => CloseButton.Focus();
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();
}
