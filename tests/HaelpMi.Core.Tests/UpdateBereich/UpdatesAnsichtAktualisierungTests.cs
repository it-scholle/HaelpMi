using HaelpMi.UI.Helpers;
using Xunit;

namespace HaelpMi.Core.Tests.UpdateBereich;

/// <summary>Ticket 437, Punkt 1: Die Versionsliste im Reiter Updates blieb stehen, weil nur der Stand neu geholt, aber nie nach den Geräten gefragt wurde.</summary>
public sealed class UpdatesAnsichtAktualisierungTests
{
    [Fact]
    public async Task ErstDieSucheDannWartenDannDerStand()
    {
        var ablauf = new List<string>();
        var aktualisierung = new UpdatesAnsichtAktualisierung(
            () => { ablauf.Add("suche"); return Task.FromResult(true); },
            () => { ablauf.Add("stand"); return Task.FromResult(true); },
            t => { ablauf.Add("warten"); return Task.CompletedTask; },
            TimeSpan.FromMilliseconds(500));

        Assert.True(await aktualisierung.AktualisierenAsync());

        Assert.Equal(["suche", "warten", "stand"], ablauf);
    }

    [Fact]
    public async Task FehlgeschlagenerSuche_ZeigtTrotzdemDenStand()
    {
        var geladen = false;
        var aktualisierung = new UpdatesAnsichtAktualisierung(
            () => throw new InvalidOperationException("Agent nicht erreichbar"),
            () => { geladen = true; return Task.FromResult(true); },
            _ => Task.CompletedTask,
            TimeSpan.Zero);

        Assert.True(await aktualisierung.AktualisierenAsync());

        Assert.True(geladen);
    }
}
