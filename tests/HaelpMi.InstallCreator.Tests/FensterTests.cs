using System.Windows;
using HaelpMi.InstallCreator.Kundendaten;
using HaelpMi.InstallCreator.Tests.Kundendaten;
using Xunit;

namespace HaelpMi.InstallCreator.Tests;

/// <summary>Fehler in XAML (fehlende Ressourcen, falsche Namen) zeigen sich erst beim Laden, nicht beim Bauen.</summary>
public class FensterTests
{
    [Fact]
    public void AnmeldeFenster_LaesstSichAufbauen() => StaFact.Run(() =>
    {
        var fenster = new AnmeldeFenster();

        Assert.False(fenster.Ansicht.Beschaeftigt);
        Assert.Equal(Visibility.Collapsed, fenster.Ansicht.FaktorPanel.Visibility);
    });

    [Fact]
    public async Task HauptUndImportFenster_ZeigenDieDatenAusDemTresor()
    {
        var rechner = await TestRechner.AnmeldenAsync(new TresorServer());
        var kreis = await rechner.KundeAnlegenAsync(10001, "Musterwerk");
        await rechner.Speicher.AendernAsync(d =>
        {
            d.BuildEintragen(false, kreis.CustomerGroupId, "1.0.0", DateTime.Now);
            return true;
        });

        StaFact.Run(() =>
        {
            var fenster = new MainWindow(rechner.Speicher, TresorServer.Adresse);
            fenster.LicenseCustomerListBox.SelectedIndex = 0;

            Assert.Contains("1 Kunden", fenster.TresorStandText.Text);
            Assert.Equal("T0001", fenster.CustomerNumberBox.Text);
            Assert.Contains("Version 1.0.0", Assert.Single(fenster.BuildHistoryListBox.Items.Cast<string>()));
            // Das Passwort entsteht erst beim Bauen; vorher gibt es nichts anzuzeigen und nichts einzugeben.
            Assert.Equal(Visibility.Collapsed, fenster.LastBuildPanel.Visibility);
            Assert.True(fenster.LastBuildPasswordBox.IsReadOnly);
            Assert.NotNull(new ImportFenster(rechner.Speicher).Inhalt.Content);
        });
    }
}
