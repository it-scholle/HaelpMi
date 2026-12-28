using HaelpMi.Core.UpdateArea;
using Xunit;

namespace HaelpMi.Core.Tests.UpdateBereich;

/// <summary>Nach „Aktualisieren“ während der Sperrzeit nach einem Alarm sah der Admin nichts: Die Anzeige fiel auf den Knopf zurück.</summary>
public sealed class EigenesUpdateWartetTests : IDisposable
{
    private readonly BereichKit _k = new();

    public void Dispose() => _k.Dispose();

    [Fact]
    public async Task WartetAufAlarmende_ZeigtDasStattDerKnoepfe()
    {
        var (manifest, package) = _k.Files("0.48.29");
        Assert.Equal(UpdateAreaCode.Ok, (await _k.Send(UpdateAreaAction.ImportFiles, manifest, package)).Code);
        _k.Waiting = true;

        var snapshot = await _k.Snapshot();
        var view = UpdateAreaView.Build(snapshot);

        Assert.Equal(UpdateTexts.Get("Task.ThisPcWaiting.Text"), view.TaskText);
        Assert.Null(view.ButtonId);
        Assert.False(DeviceUpdateOffer.ShowDeviceButton(snapshot, _k.Admin.Id));
        Assert.Equal("Hourglass", view.Rows.Single(r => r.Row.IsThisPc).Symbol);
    }

    [Fact]
    public async Task LaeuftDasUpdate_StehtUpdateLaeuftDa()
    {
        var (manifest, package) = _k.Files("0.48.29");
        await _k.Send(UpdateAreaAction.ImportFiles, manifest, package);

        var view = UpdateAreaView.Build(await _k.Snapshot() with { OwnUpdateRunning = true, OwnUpdateWaiting = true });

        Assert.Equal(UpdateTexts.Get("Task.Running.Text"), view.TaskText);
        Assert.Null(view.ButtonId);
    }
}
