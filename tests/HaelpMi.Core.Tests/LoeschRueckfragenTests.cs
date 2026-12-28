using HaelpMi.Core.Konfiguration;
using HaelpMi.Core.Licensing;
using HaelpMi.Core.UpdateArea;
using Xunit;

namespace HaelpMi.Core.Tests;

public class LoeschRueckfragenTests
{
    public static TheoryData<string> Arten => new() { "Geraet", "Gruppe", "Profil" };

    private static UpdateDialog Dialog(string art) => art switch
    {
        "Geraet" => LoeschRueckfragen.Geraet("PC-0815"),
        "Gruppe" => LoeschRueckfragen.Gruppe("PC-0815"),
        _ => LoeschRueckfragen.Profil("PC-0815"),
    };

    [Theory]
    [MemberData(nameof(Arten))]
    public void AbbrechenIstStandard_UndDerTextNenntNameUndFolge(string art)
    {
        var dialog = Dialog(art);

        var standard = Assert.Single(dialog.Buttons, b => b.IsDefault);
        Assert.Equal("cancel", standard.Id);
        Assert.False(standard.IsAction);
        Assert.False(standard.IsDestructive);
        Assert.True(dialog.Buttons.Single(b => b.IsAction).IsDestructive);
        Assert.Equal(LoeschRueckfragen.LoeschenId, Assert.Single(dialog.Buttons, b => b.IsAction).Id);
        Assert.Contains("PC-0815", dialog.Title, StringComparison.Ordinal);
        Assert.Contains("nicht rückgängig", dialog.Warning, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(LicenseBlockReason.NoLicense, 1)]
    [InlineData(LicenseBlockReason.LimitExceeded, 1)]
    [InlineData(LicenseBlockReason.LimitExceeded, 3)]
    public void Lizenzbanner_NenntFolgeUndAusweg(LicenseBlockReason reason, int count)
    {
        var text = LicenseBlockTexts.DashboardBannerHint(reason, count);

        Assert.Contains("weder alarmieren noch Alarme empfangen", text, StringComparison.Ordinal);
        Assert.Contains("Lizenz einspielen", text, StringComparison.Ordinal);
        Assert.StartsWith(count == 1 ? "Dieser PC kann" : "Diese PCs können", text, StringComparison.Ordinal);
    }
}
