using System.Security.Cryptography;
using HaelpMi.Core.Konfiguration;
using HaelpMi.Core.Models;
using HaelpMi.Core.Storage;
using Xunit;
using static HaelpMi.E2E.Tests.HaelpMiApp;
using static HaelpMi.E2E.Tests.ZweiGeraete;

namespace HaelpMi.E2E.Tests;

/// <summary>
/// T43 und T44 (#321, #325): B ist User-Gerät und greift A an; A prüft, dass nichts wirkt. Jeder Angriff hat eine Gegenprobe, in der
/// dieselbe Art Nachricht mit gültiger Signatur von A wirkt. A signiert dabei über den Kern-Weg wie in
/// <see cref="ZweiGeraete.BereiteAlarmprofilVorAsync(Guid, IReadOnlyList{Guid}, int, int, string, bool)"/>.
/// </summary>
internal static class ConfigAttack
{
    public const string ForgeryPrefix = "t43";
    public const string ReplayPrefix = "t44";

    private static readonly TimeSpan PullTimeout = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan EvaluationPause = TimeSpan.FromSeconds(3);
    private const int Attempts = 4;

    /// <summary>Stand von A (oder B) vor dem Angriff, womit danach verglichen wird.</summary>
    private sealed record State(
        bool Removed, LicenseOverride Override, int AppliedVersion, long AppliedEpoch, string SignedHash,
        Dictionary<Guid, (bool Removed, LicenseOverride Override)> Devices);

    private static State Capture(IEnumerable<Guid> devices)
    {
        var settings = LiesEinstellungen() ?? throw new InvalidOperationException("settings.json nicht lesbar.");
        var list = LiesGeraete();
        return new State(settings.Removed, settings.LicenseOverride, settings.AppliedConfigVersion, settings.AppliedConfigEpoche,
            HashOfSigned(),
            devices.ToDictionary(id => id, id => list.FirstOrDefault(d => d.DeviceId == id) is { } d ? (d.Removed, d.LicenseOverride) : (false, LicenseOverride.None)));
    }

    private static void AssertUnchanged(State before, string what)
    {
        var after = Capture(before.Devices.Keys);
        Assert.False(after.Removed, $"{what}: A ist nach dem Angriff als deinstalliert markiert.");
        Assert.Equal(before.Override, after.Override);
        Assert.Equal(before.AppliedVersion, after.AppliedVersion);
        Assert.Equal(before.AppliedEpoch, after.AppliedEpoch);
        Assert.Equal(before.SignedHash, after.SignedHash);
        foreach (var (id, was) in before.Devices)
        {
            Assert.True(was == after.Devices[id],
                $"{what}: Eintrag von {id} in devices.json hat sich geändert (Removed/Override vorher {was}, nachher {after.Devices[id]}).");
        }
    }

    private static string HashOfSigned()
    {
        using var stream = new FileStream(AppPaths.SignedConfigFilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        return Convert.ToHexString(SHA256.HashData(stream));
    }

    private static IEnumerable<Guid> OtherDevicesOf(Guid peer)
    {
        yield return peer;
        if (Rendezvous.Existiert("c-installiert"))
        {
            yield return Guid.Parse(File.ReadAllText(Path.Combine(Rendezvous.Ordner, "c-installiert")).Trim());
        }
    }

    private static async Task<string> IpOfAsync(Guid device) => (await WarteAufGeraetAsync(device, DiscoveryTimeout)).IpAddress;

    /// <summary>
    /// Schickt A so lange denselben Boot-Call, bis A die angebotene Konfiguration abgerufen hat (UDP kann verloren gehen).
    /// B muss vorher seinen Agent beendet haben.
    /// </summary>
    private static async Task OfferConfigurationAsync(AttackSupport.FakeConfigPeer peer, Func<HaelpMi.Core.Networking.Protocol.BootCallMessage> message, string ip, string what)
    {
        for (var attempt = 1; ; attempt++)
        {
            AttackSupport.SendBootCall(message(), ip);
            try
            {
                await peer.WaitForPullAsync(TimeSpan.FromSeconds(10), $"{what}: A ruft die angebotene Konfiguration nicht ab.");
                break;
            }
            catch (Exception) when (attempt < Attempts)
            {
            }
        }

        // A prüft nach dem Abruf; ohne Pause wäre ein „nichts geschehen“ von „noch nicht geprüft“ nicht zu unterscheiden.
        await Task.Delay(EvaluationPause);
    }

    // --- T43: gefälschte Konfiguration und Deaktivierung ---

    /// <summary>A prüft, B greift an.</summary>
    public static async Task ForgeryOnAdminAsync()
    {
        var b = await DeviceIdDerGegenseiteAsync("b");
        await WarteAufGeraetAsync(b, DiscoveryTimeout);
        var seit = DateTimeOffset.UtcNow;
        var before = Capture(OtherDevicesOf(b));
        Rendezvous.Signal("t43-a-bereit");

        await Rendezvous.WaitForAsync("t43-b-gesendet", SchrittTimeout);
        await WarteBisAsync(
            () => AuditLogZeilen(seit).Any(z => z.Contains($"Konfiguration von device={b} abgelehnt (", StringComparison.Ordinal)),
            TimeSpan.FromSeconds(15),
            () => $"audit.log auf A enthält keine Zeile „Konfiguration von device={b} abgelehnt (…)“ (Zeilen seit dem Angriff: " +
                  $"{string.Join(" | ", AuditLogZeilen(seit).Where(z => z.Contains("configsync", StringComparison.Ordinal)))}).");
        Assert.DoesNotContain(AuditLogZeilen(seit), z => z.Contains($"configsync applied version={AttackSupport.ClaimedConfigVersion}", StringComparison.Ordinal));
        Assert.Contains(AuditLogZeilen(seit), z => z.Contains($"Abmeldung von device={b} abgelehnt", StringComparison.Ordinal));
        AssertUnchanged(before, "T43");
        Rendezvous.Signal("t43-a-geprueft");

        // Gegenprobe: dieselbe Deaktivierung mit Signatur von A wirkt auf B.
        await Rendezvous.WaitForAsync("t43-b-bereit-gegenprobe", SchrittTimeout);
        await SignAndRestartAsync(c => GeraeteDaten.SetzeOverride(c, b, LicenseOverride.ForceDisabled, DateTimeOffset.UtcNow));
        Rendezvous.Signal("t43-a-aus");
        await Rendezvous.WaitForAsync("t43-b-aus", SchrittTimeout);

        await SignAndRestartAsync(c => GeraeteDaten.SetzeOverride(c, b, LicenseOverride.None, DateTimeOffset.UtcNow));
        Rendezvous.Signal("t43-a-an");
        await Rendezvous.WaitForAsync("t43-b-fertig", SchrittTimeout);
    }

    /// <summary>B greift an, danach prüft B die Gegenprobe.</summary>
    public static async Task ForgeryOnUserAsync()
    {
        var a = await DeviceIdDerGegenseiteAsync("a");
        var ip = await IpOfAsync(a);
        var self = EigeneDeviceId();
        var group = LiesEinstellungen()!.CustomerGroupId;
        await Rendezvous.WaitForAsync("t43-a-bereit", GegenseiteTimeout);

        BeendeAlles();
        try
        {
            var envelope = AttackSupport.ForgeConfigurationAsUser(AttackSupport.ClaimedConfigVersion);
            var gossip = new List<HaelpMi.Core.Networking.Protocol.KnownDeviceSummary>
            {
                // Deaktivierung und „deinstalliert“ für A und für C, dazu der Selbstbericht „deinstalliert“ von B (der alte Weg).
                AttackSupport.ForgedStatus(a, ip, Role.Admin, AppConstants.AlarmTcpPort),
                AttackSupport.ForgedStatus(self, ip, Role.User, 0),
            };
            if (Rendezvous.Existiert("c-installiert"))
            {
                gossip.Add(AttackSupport.ForgedStatus(Guid.Parse(File.ReadAllText(Path.Combine(Rendezvous.Ordner, "c-installiert")).Trim()), ip, Role.User, AppConstants.AlarmTcpPort));
            }

            var deregistration = AttackSupport.SignDeregistrationFor(a);
            using var peer = new AttackSupport.FakeConfigPeer(envelope, group);
            await OfferConfigurationAsync(peer,
                () => AttackSupport.BuildBootCall(AttackSupport.ClaimedConfigVersion, gossip, deregistration), ip, "T43");
        }
        finally
        {
            Rendezvous.Signal("t43-b-gesendet");
        }

        await Rendezvous.WaitForAsync("t43-a-geprueft", SchrittTimeout);
        await StarteAgentAsync();
        await Task.Delay(AgentAnlaufzeit);
        Rendezvous.Signal("t43-b-bereit-gegenprobe");

        await Rendezvous.WaitForAsync("t43-a-aus", SchrittTimeout);
        await WarteBisAsync(() => LiesEinstellungen()?.LicenseOverride == LicenseOverride.ForceDisabled, KonfigSyncTimeout,
            () => $"Gegenprobe: Die von A signierte Deaktivierung wirkt auf B nicht (settings.json: LicenseOverride={LiesEinstellungen()?.LicenseOverride}).");
        Rendezvous.Signal("t43-b-aus");

        await Rendezvous.WaitForAsync("t43-a-an", SchrittTimeout);
        await WarteBisAsync(() => LiesEinstellungen()?.LicenseOverride == LicenseOverride.None, KonfigSyncTimeout,
            () => $"Gegenprobe: Das von A signierte Aktivieren wirkt auf B nicht (settings.json: LicenseOverride={LiesEinstellungen()?.LicenseOverride}).");
        Rendezvous.Signal("t43-b-fertig");
    }

    /// <summary>Wie die Vorbereitung der Alarmprofile: Agent beenden, als Admin signieren, Agent starten, anlaufen lassen.</summary>
    private static async Task SignAndRestartAsync(Func<SharedConfig, SharedConfig> change)
    {
        BeendeAlles();
        SigniereAlsAdmin(change);
        await StarteAgentAsync();
        await Task.Delay(AgentAnlaufzeit);
    }

    // --- T44: Replay einer alten Konfiguration ---

    private const string Second = "E2E-Alarm T44 zweiter Stand";
    private const string Third = "E2E-Alarm T44 dritter Stand";

    public static async Task ReplayOnAdminAsync()
    {
        var a = EigeneDeviceId();
        var b = await DeviceIdDerGegenseiteAsync("b");
        await WarteAufGeraetAsync(b, DiscoveryTimeout);
        await Rendezvous.WaitForAsync("t44-b-snapshot", SchrittTimeout);

        // Zweiter Stand: A signiert ihn, B übernimmt ihn. Ab hier ist der Stand von vorher ein „alter“.
        await BereiteAlarmprofilVorAsync(a, [b], 0, 1, Second);
        var seit = DateTimeOffset.UtcNow;
        var before = Capture(OtherDevicesOf(b));
        Rendezvous.Signal("t44-a-zweiter-stand");

        await Rendezvous.WaitForAsync("t44-b-replay-gesendet", SchrittTimeout);
        await WarteBisAsync(
            () => AuditLogZeilen(seit).Any(z => z.Contains($"Konfiguration von device={b} abgelehnt (Veraltet)", StringComparison.Ordinal)),
            TimeSpan.FromSeconds(15),
            () => $"audit.log auf A enthält keine Zeile „Konfiguration von device={b} abgelehnt (Veraltet)“ " +
                  $"(configsync-Zeilen seit dem Replay: {string.Join(" | ", AuditLogZeilen(seit).Where(z => z.Contains("configsync", StringComparison.Ordinal)))}).");
        AssertUnchanged(before, "T44");
        Rendezvous.Signal("t44-a-geprueft");

        // Gegenprobe: ein neuer, von A signierter Stand ersetzt auf B die alte Datei, die B auf die Platte gelegt hat.
        await Rendezvous.WaitForAsync("t44-b-platte-ersetzt", SchrittTimeout);
        await BereiteAlarmprofilVorAsync(a, [b], 0, 1, Third);
        Rendezvous.Signal("t44-a-dritter-stand", HashOfSigned());
        await Rendezvous.WaitForAsync("t44-b-fertig", SchrittTimeout);
    }

    public static async Task ReplayOnUserAsync()
    {
        var a = await DeviceIdDerGegenseiteAsync("a");
        var ip = await IpOfAsync(a);
        var self = EigeneDeviceId();
        var group = LiesEinstellungen()!.CustomerGroupId;

        Assert.True(SharedConfigStore.HatSignierte, "Vorbedingung fehlt: B hat keine signierte Konfiguration (T47 lief nicht).");
        var old = File.ReadAllBytes(AppPaths.SignedConfigFilePath);
        Rendezvous.Signal("t44-b-snapshot");

        await BereiteAlarmprofilVorAsync(a, [self], 0, 1, Second);
        await Rendezvous.WaitForAsync("t44-a-zweiter-stand", SchrittTimeout);
        var applied = LiesEinstellungen()!;
        Assert.NotEqual(Convert.ToHexString(SHA256.HashData(old)), HashOfSigned());

        BeendeAlles();
        try
        {
            using var peer = new AttackSupport.FakeConfigPeer(old, group);
            await OfferConfigurationAsync(peer,
                () => AttackSupport.BuildBootCall(AttackSupport.ClaimedConfigVersion, [], null), ip, "T44");
        }
        finally
        {
            Rendezvous.Signal("t44-b-replay-gesendet");
        }

        await Rendezvous.WaitForAsync("t44-a-geprueft", SchrittTimeout);

        // Die alte, echt signierte Datei liegt jetzt auf der Platte. Der übernommene Stand in settings.json darf davon nicht sinken.
        File.WriteAllBytes(AppPaths.SignedConfigFilePath, old);
        await StarteAgentAsync();
        await Task.Delay(AgentAnlaufzeit);
        var after = LiesEinstellungen()!;
        Assert.Equal(applied.AppliedConfigVersion, after.AppliedConfigVersion);
        Assert.Equal(applied.AppliedConfigEpoche, after.AppliedConfigEpoche);
        Rendezvous.Signal("t44-b-platte-ersetzt");

        var hashA = (await Rendezvous.WaitForAsync("t44-a-dritter-stand", SchrittTimeout)).Trim();
        await WarteAufAlarmprofilAsync(a, [self], 1, Third);
        await WarteBisAsync(() => string.Equals(HashOfSigned(), hashA, StringComparison.OrdinalIgnoreCase), KonfigSyncTimeout,
            () => $"Die signierte Datei von B ist nach dem neuen Stand von A nicht dieselbe wie auf A (B: {HashOfSigned()}, A: {hashA}); " +
                  "der Abgleich hat die zurückgespielte alte Datei nicht ersetzt.");
        Rendezvous.Signal("t44-b-fertig");
    }
}
