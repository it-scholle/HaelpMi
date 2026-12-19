using HaelpMi.Core.UpdateArea;
using HaelpMi.Core.UpdateService;
using Xunit;

namespace HaelpMi.Core.Tests.UpdateBereich;

/// <summary>Ticket 437: Aktualisieren je Gerät, „Alle aktualisieren“ und die Regeln, wann die Knöpfe sichtbar sind.</summary>
public sealed class GeraeteUpdateTests : IDisposable
{
    private readonly BereichKit _k = new();

    public void Dispose() => _k.Dispose();

    private async Task Import(string version = "1.0.1")
    {
        var (manifest, package) = _k.Files(version);
        Assert.Equal(UpdateAreaCode.Ok, (await _k.Send(UpdateAreaAction.ImportFiles, manifest, package)).Code);
    }

    private Task<UpdateAreaReply> OfferTo(Guid id) =>
        _k.Service.HandleAsync(new UpdateAreaRequest(UpdateAreaAction.ApproveDevice, DeviceId: id), default);

    [Fact]
    public async Task EinzelnesGeraet_BekommtEineFreigabeNurFuerDiesesGeraet_UndStartetNichtDenEigenenPc()
    {
        await Import();
        _k.Admin.InstalledVersion = "1.0.1";
        var pc = _k.AddPc("PC-2", "Büro", "0.48.28");

        var reply = await OfferTo(pc.Id);

        Assert.Equal(UpdateAreaCode.Ok, reply.Code);
        var approval = _k.Admin.Approvals.Current()!.Approval;
        Assert.Equal(ApprovalScope.ThisDevice, approval.Scope);
        Assert.Equal(pc.Id, approval.DeviceId);
        Assert.Empty(_k.Started);
        Assert.Equal(1, _k.Announced);
    }

    [Fact]
    public async Task EinzelnesGeraet_UnbekanntesOderNichtVerifiziertesGeraet_BleibtOhneFreigabe()
    {
        await Import();
        _k.Admin.InstalledVersion = "1.0.1";
        var unverified = _k.AddPc("PC-3", "Büro", "0.48.28", confirmed: false);

        Assert.Equal(UpdateAreaCode.NothingToDo, (await OfferTo(Guid.NewGuid())).Code);
        Assert.Equal(UpdateAreaCode.NothingToDo, (await OfferTo(unverified.Id)).Code);
        Assert.Null(_k.Admin.Approvals.Current());
    }

    [Fact]
    public async Task EinzelnesGeraet_LaeuftEineFreigabeFuerAlle_WirdSieNichtErsetzt()
    {
        await Import();
        _k.Admin.InstalledVersion = "1.0.1";
        var pc = _k.AddPc("PC-2", "Büro", "0.48.28");
        Assert.Equal(UpdateAreaCode.Ok, (await _k.Send(UpdateAreaAction.ApproveAll)).Code);

        var reply = await OfferTo(pc.Id);

        Assert.Equal(UpdateAreaCode.Refused, reply.Code);
        Assert.Equal(ApprovalScope.AllDevices, _k.Admin.Approvals.Current()!.Approval.Scope);
    }

    [Fact]
    public async Task EinzelnesGeraet_ErstMussDerEigenePcAktuellSein()
    {
        await Import();
        var pc = _k.AddPc("PC-2", "Büro", "0.48.28");

        Assert.Equal(UpdateAreaCode.OwnPcNotUpdated, (await OfferTo(pc.Id)).Code);
        Assert.Null(_k.Admin.Approvals.Current());
    }

    [Fact]
    public async Task EinzelnesGeraet_ZweitesAngebotErsetztDasErsteNicht_SolangeDasErsteGeraetDasUpdateNichtHat()
    {
        await Import();
        _k.Admin.InstalledVersion = "1.0.1";
        var a = _k.AddPc("PC-A", "Büro", "0.48.28");
        var b = _k.AddPc("PC-B", "Büro", "0.48.28");
        Assert.Equal(UpdateAreaCode.Ok, (await OfferTo(a.Id)).Code);

        Assert.Equal(UpdateAreaCode.OfferPending, (await OfferTo(b.Id)).Code);
        Assert.Equal(a.Id, _k.Admin.Approvals.Current()!.Approval.DeviceId);

        _k.Devices[0] = a with { ProgramVersion = "1.0.1" };
        Assert.Equal(UpdateAreaCode.Ok, (await OfferTo(b.Id)).Code);
    }

    [Fact]
    public async Task EinzelnesGeraet_OhneAdminSchluessel_WirdAbgelehnt()
    {
        await Import();
        var pc = _k.AddPc("PC-2", "Büro", "0.48.28");
        _k.CanAdminister = false;

        Assert.Equal(UpdateAreaCode.NoAdminKey, (await OfferTo(pc.Id)).Code);
    }

    [Fact]
    public async Task EigenerPc_ImEinzelweg_AktualisiertDenEigenenPc()
    {
        await Import();

        var reply = await OfferTo(_k.Admin.Id);

        Assert.Equal(UpdateAreaCode.Ok, reply.Code);
        Assert.Equal(["1.0.1"], _k.Started);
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
    public async Task Knoepfe_StehenNurBeiVeralteten_UndVerschwindenWennAlleAktuellSind()
    {
        await Import();
        _k.Admin.InstalledVersion = "1.0.1";
        var alt = _k.AddPc("PC-2", "Büro", "0.48.28");
        var neu = _k.AddPc("PC-3", "Büro", "1.0.1");

        var s = await _k.Snapshot();
        Assert.True(DeviceUpdateOffer.ShowDeviceButton(s, alt.Id));
        Assert.False(DeviceUpdateOffer.ShowDeviceButton(s, neu.Id));
        Assert.True(DeviceUpdateOffer.ShowAllButton(s));

        _k.Devices.Clear();
        _k.AddPc("PC-3", "Büro", "1.0.1");
        s = await _k.Snapshot();
        Assert.False(DeviceUpdateOffer.ShowAllButton(s));
        Assert.False(DeviceUpdateOffer.ShowDeviceButton(s, _k.Admin.Id));
    }

    [Fact]
    public async Task Knoepfe_OhneEingelesenesUpdate_UndOhneAdminSchluessel_StehenNicht()
    {
        var alt = _k.AddPc("PC-2", "Büro", "0.48.28");
        Assert.False(DeviceUpdateOffer.ShowAllButton(await _k.Snapshot()));

        await Import();
        _k.CanAdminister = false;
        var s = await _k.Snapshot();
        Assert.False(DeviceUpdateOffer.ShowDeviceButton(s, alt.Id));
        Assert.False(DeviceUpdateOffer.ShowAllButton(s));
    }

    [Fact]
    public async Task Knoepfe_SolangeDerEigenePcAltIst_NurAmEigenenPc()
    {
        await Import();
        var fremd = _k.AddPc("PC-2", "Büro", "0.48.28");

        var s = await _k.Snapshot();

        Assert.True(DeviceUpdateOffer.ShowDeviceButton(s, _k.Admin.Id));
        Assert.False(DeviceUpdateOffer.ShowDeviceButton(s, fremd.Id));
        Assert.True(DeviceUpdateOffer.ShowAllButton(s));
    }

    [Fact]
    public async Task Knoepfe_LaeuftEineFreigabeFuerAlle_StehenKeine()
    {
        await Import();
        _k.Admin.InstalledVersion = "1.0.1";
        var pc = _k.AddPc("PC-2", "Büro", "0.48.28");
        await _k.Send(UpdateAreaAction.ApproveAll);

        var s = await _k.Snapshot();

        Assert.False(DeviceUpdateOffer.ShowDeviceButton(s, pc.Id));
        Assert.False(DeviceUpdateOffer.ShowAllButton(s));
    }

    [Fact]
    public async Task Knoepfe_NichtVerifiziertesGeraet_BekommtKeinenKnopf()
    {
        await Import();
        _k.Admin.InstalledVersion = "1.0.1";
        var pc = _k.AddPc("PC-4", "Büro", "0.48.28", confirmed: false);

        Assert.False(DeviceUpdateOffer.ShowDeviceButton(await _k.Snapshot(), pc.Id));
    }
}
