using HaelpMi.Core.Models;
using HaelpMi.Core.UpdateArea;
using Xunit;
using static HaelpMi.E2E.Tests.HaelpMiApp;
using static HaelpMi.E2E.Tests.ZweiGeraete;

namespace HaelpMi.E2E.Tests;

/// <summary>
/// T65: Nach einem Neustart seines Agents hört A von B zuerst einen alten Stand und danach den echten, der dem von A gleicht.
/// Die Liste im Reiter „Updates“ muss den echten zeigen. Den alten Stand meldet B als Boot-Call aus dem Testprozess, ein Update-Paket
/// ist dafür nicht nötig.
/// </summary>
internal static class Versionsanzeige
{
    public const string Prefix = "t65";

    private const string AlterStand = "0.0.1";

    private static string? VersionInDerListe(Guid geraet) =>
        LiesGeraete().FirstOrDefault(d => d.DeviceId == geraet)?.ProgramVersion;

    public static async Task AufAdminAsync()
    {
        var b = await DeviceIdDerGegenseiteAsync("b");
        await AgentNeustartAsync();
        await Task.Delay(AgentAnlaufzeit);
        Rendezvous.Signal("t65-a-neu");

        await WarteBisAsync(() => VersionInDerListe(b) == AlterStand, SchrittTimeout,
            () => $"Vorbedingung: A hat den alten Stand von B nicht gespeichert (devices.json: {VersionInDerListe(b)}).");
        Rendezvous.Signal("t65-a-alt");

        var echt = (await Rendezvous.WaitForAsync("t65-b-echt", SchrittTimeout)).Trim();
        // Nur bei gleichem Stand auf A und B tritt der Fehler auf; sonst wäre der Fall ohne Aussage.
        Assert.Equal(UpdateKette.InstallierteVersion(), echt);
        await WarteBisAsync(() => VersionInDerListe(b) == echt, DiscoveryTimeout,
            () => $"Vorbedingung: A hat den echten Stand {echt} von B nicht gespeichert (devices.json: {VersionInDerListe(b)}).");

        var antwort = await UpdateKette.SendeAsync(new UpdateAreaRequest(UpdateAreaAction.GetSnapshot), "T65");
        var zeile = antwort.Snapshot?.Rows.SingleOrDefault(r => r.DeviceId == b);
        Assert.True(zeile?.Version == echt, $"[T65V] Die Liste zeigt für B die Version {zeile?.Version ?? "keine"}, gemeldet ist {echt}.");
        Rendezvous.Signal("t65-a-fertig");
    }

    public static async Task AufUserAsync()
    {
        var a = await DeviceIdDerGegenseiteAsync("a");
        var ip = (await WarteAufGeraetAsync(a, DiscoveryTimeout)).IpAddress;
        var echt = UpdateKette.InstallierteVersion();
        await Rendezvous.WaitForAsync("t65-a-neu", GegenseiteTimeout);

        BeendeAlles();
        try
        {
            var meldung = AttackSupport.BuildBootCall(LiesEinstellungen()!.AppliedConfigVersion, [], null) with { ProgramVersion = AlterStand };
            // UDP kann verloren gehen: wiederholen, bis A den Stand gespeichert hat.
            var bestaetigt = Rendezvous.WaitForAsync("t65-a-alt", SchrittTimeout);
            while (!bestaetigt.IsCompleted)
            {
                AttackSupport.SendBootCall(meldung, ip);
                await Task.WhenAny(bestaetigt, Task.Delay(TimeSpan.FromSeconds(2)));
            }

            await bestaetigt;
        }
        finally
        {
            await StarteAgentAsync();
        }

        Rendezvous.Signal("t65-b-echt", echt);
        await Rendezvous.WaitForAsync("t65-a-fertig", SchrittTimeout);
    }
}
