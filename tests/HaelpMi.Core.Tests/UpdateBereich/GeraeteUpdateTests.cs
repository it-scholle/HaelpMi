using HaelpMi.Core.UpdateArea;
using Xunit;

namespace HaelpMi.Core.Tests.UpdateBereich;

/// <summary>Ticket 437: Sichtbarkeitsregeln der Knöpfe „Aktualisieren“ und „Alle aktualisieren“.</summary>
public sealed class GeraeteUpdateTests : IDisposable
{
    private readonly BereichKit _k = new();

    public void Dispose() => _k.Dispose();

    private async Task Import(string version = "1.0.1")
    {
        var (manifest, package) = _k.Files(version);
        Assert.Equal(UpdateAreaCode.Ok, (await _k.Send(UpdateAreaAction.ImportFiles, manifest, package)).Code);
    }

    [Theory]
    [InlineData("0.48.28", "1.0.1", true)]
    [InlineData("1.0.1", "1.0.1", false)]
    [InlineData("1.0.2", "1.0.1", false)]
    [InlineData(null, "1.0.1", false)]
    [InlineData("0.48.28", null, false)]
    [InlineData("unbekannt", "1.0.1", false)]
    public void VeraltetIstNurEinBekanntesGeraetUnterDerNeuestenVersion(string? geraet, string? neueste, bool erwartet) =>
        Assert.Equal(erwartet, DeviceUpdateOffer.IsOutdated(geraet, neueste));

    [Fact]
    public async Task SolangeDerEigenePcAltIst_HatNurErSeinenKnopf_UndObenSteht_AlleAktualisieren()
    {
        await Import();
        var fremd = _k.AddPc("PC-2", "Büro", "0.48.28");

        var s = await _k.Snapshot();

        Assert.True(DeviceUpdateOffer.ShowDeviceButton(s, _k.Admin.Id));
        Assert.False(DeviceUpdateOffer.ShowDeviceButton(s, fremd.Id));
        // Läuft das eigene Update schon, gibt es keinen zweiten Start.
        Assert.False(DeviceUpdateOffer.ShowDeviceButton(s with { OwnUpdateRunning = true }, _k.Admin.Id));
        Assert.True(DeviceUpdateOffer.ShowAllButton(s));
    }

    [Fact]
    public async Task IstDerEigenePcAktuell_StehtNurNochAlleAktualisieren_SolangeEinGeraetFehlt()
    {
        await Import();
        _k.Admin.InstalledVersion = "1.0.1";
        var alt = _k.AddPc("PC-2", "Büro", "0.48.28");
        _k.AddPc("PC-3", "Büro", "1.0.1");

        var s = await _k.Snapshot();

        Assert.False(DeviceUpdateOffer.ShowDeviceButton(s, alt.Id));
        Assert.False(DeviceUpdateOffer.ShowDeviceButton(s, _k.Admin.Id));
        Assert.True(DeviceUpdateOffer.ShowAllButton(s));
    }

    [Fact]
    public async Task SindAlleAktuell_VerschwindenAlleKnoepfe()
    {
        await Import();
        _k.Admin.InstalledVersion = "1.0.1";
        _k.AddPc("PC-3", "Büro", "1.0.1");

        var s = await _k.Snapshot();

        Assert.False(DeviceUpdateOffer.ShowAllButton(s));
        Assert.False(DeviceUpdateOffer.ShowDeviceButton(s, _k.Admin.Id));
    }

    [Fact]
    public async Task IstDieVersionEinesGeraetsUnbekannt_BleibtAlleAktualisieren()
    {
        await Import();
        _k.Admin.InstalledVersion = "1.0.1";
        _k.AddPc("PC-2", "Büro", string.Empty);

        Assert.True(DeviceUpdateOffer.ShowAllButton(await _k.Snapshot()));
    }

    [Fact]
    public async Task OhneEingelesenesUpdate_UndOhneAdminSchluessel_StehenKeineKnoepfe()
    {
        _k.AddPc("PC-2", "Büro", "0.48.28");
        Assert.False(DeviceUpdateOffer.ShowAllButton(await _k.Snapshot()));

        await Import();
        _k.CanAdminister = false;
        var s = await _k.Snapshot();
        Assert.False(DeviceUpdateOffer.ShowDeviceButton(s, _k.Admin.Id));
        Assert.False(DeviceUpdateOffer.ShowAllButton(s));
    }

    [Fact]
    public async Task LaeuftEineFreigabeFuerAlle_StehenKeineKnoepfe()
    {
        await Import();
        _k.Admin.InstalledVersion = "1.0.1";
        _k.AddPc("PC-2", "Büro", "0.48.28");
        await _k.Send(UpdateAreaAction.ApproveAll);

        Assert.False(DeviceUpdateOffer.ShowAllButton(await _k.Snapshot()));
    }
}
