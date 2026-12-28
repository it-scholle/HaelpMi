using System.Windows;
using HaelpMi.InstallCreator.Kundendaten;

namespace HaelpMi.InstallCreator;

/// <summary>Nur der Rahmen; Inhalt und Ablauf stecken in <see cref="ImportAnsicht"/>.</summary>
public partial class ImportFenster : Window
{
    internal ImportFenster(KundenSpeicher speicher)
    {
        InitializeComponent();
        Height = Math.Min(Height, SystemParameters.WorkArea.Height);
        Width = Math.Min(Width, SystemParameters.WorkArea.Width);
        var ansicht = new ImportAnsicht(speicher);
        Inhalt.Content = ansicht;
        ansicht.Fertig += (_, _) => Close();
        Closing += (_, e) => e.Cancel = ansicht.Beschaeftigt;
    }
}
