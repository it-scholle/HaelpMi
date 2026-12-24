using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using HaelpMi.Core.Konfiguration;
using HaelpMi.Core.Models;
using HaelpMi.Core.Networking;
using HaelpMi.Core.Networking.Protocol;
using HaelpMi.Core.Storage;
using HaelpMi.Core.Vertrauen;
using Xunit;

namespace HaelpMi.Core.Tests;

/// <summary>
/// AP 4 (#321, #15) über das Netz: Ein User-Gerät kann weder Konfiguration noch Deaktivierung wirksam verteilen. Jeder
/// Angriffstest hat eine Gegenprobe, in der dieselbe Nachricht mit gültiger Signatur wirkt.
/// </summary>
public sealed class SignierteKonfigurationNetzTests : IDisposable
{
    private static readonly JsonSerializerOptions Draht = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
    private static readonly DateTimeOffset T0 = new(2026, 12, 1, 8, 0, 0, TimeSpan.Zero);

    private readonly TestAppDataScope _daten = new();
    private readonly VertrauenTestUmgebung _kunde = new();
    private readonly TestGeraet _admin;
    private readonly TestGeraet _geraetB;
    private readonly KonfigurationsVertrauen _vertrauen;
    private readonly IDisposable _vertrauenAktiv;
    private readonly Guid _kundengruppe;

    public SignierteKonfigurationNetzTests()
    {
        _admin = _kunde.Geraet(Role.Admin);
        _geraetB = _kunde.Geraet(Role.User);
        _kundengruppe = _kunde.Anker.Kundengruppe;
        _vertrauen = new KonfigurationsVertrauen(
            _kunde.Liste(), new Ablage(_admin, _geraetB), zweck => zweck == Schluesselzweck.Admin ? _admin.Ausweis : _geraetB.Ausweis);
        _vertrauenAktiv = KonfigurationsVertrauen.UseForTests(_vertrauen);
    }

    public void Dispose()
    {
        _vertrauenAktiv.Dispose();
        _daten.Dispose();
    }

    private static LiveIdentity Identitaet(Guid kundengruppe, Guid geraeteId) =>
        new(kundengruppe, geraeteId, "PC", "Nutzer", "Raum", "1", Role.User, false, "9.9.9", 0, DateTimeOffset.UtcNow);

    private static int FreierUdpPort()
    {
        using var socket = new UdpClient(0);
        return ((IPEndPoint)socket.Client.LocalEndPoint!).Port;
    }

    private byte[] AdminKonfiguration(int zaehler, Action<SharedConfig>? fuelle = null)
    {
        var konfiguration = new SharedConfig { ConfigVersion = zaehler };
        fuelle?.Invoke(konfiguration);
        return _vertrauen.Signiere(konfiguration, T0.AddMinutes(zaehler), bekannt: null).Umschlag;
    }

    private byte[] GefaelschtVonB(int zaehler)
    {
        var inhalt = Encoding.UTF8.GetString(KonfigurationsInhalt.Schreibe(new KonfigurationsInhalt
        {
            Formatversion = KonfigurationsInhalt.AktuelleFormatversion,
            Zeitpunkt = T0,
            Epoche = 1,
            Konfiguration = new SharedConfig { ConfigVersion = zaehler },
        }));
        return _kunde.SigniereRoh(UmschlagArt.Konfiguration, _geraetB.Schluessel, _geraetB.Ausweis, inhalt);
    }

    // --- Konfiguration abrufen (Empfang) ---

    private async Task<(List<SharedConfig> Angewendet, List<string> Meldungen)> RufeAb(
        byte[] umschlagDesPeers, int angekuendigteVersion, Guid ownDeviceId, Action<ConfigSyncService>? verdrahten = null, long angekuendigteEpoche = 1)
    {
        var settings = new SettingsStore();
        if (!File.Exists(AppPaths.SettingsFilePath))
        {
            settings.Save(new OwnSettings { DeviceId = ownDeviceId, CustomerGroupId = _kundengruppe });
        }

        var peerId = Guid.NewGuid();
        using var peer = new TcpListener(IPAddress.Loopback, AppConstants.ConfigSyncTcpPort);
        peer.Start();
        ConfigSyncPullRequestMessage? anfrage = null;
        var peerTask = Task.Run(async () =>
        {
            using var client = await peer.AcceptTcpClientAsync();
            await using var stream = client.GetStream();
            var zeile = await BoundedLineReader.ReadLineAsync(stream, CancellationToken.None);
            anfrage = JsonSerializer.Deserialize<ConfigSyncPullRequestMessage>(zeile!, Draht);
            var antwort = new ConfigSyncPullResponseMessage(_kundengruppe, SignierteKonfiguration: Convert.ToBase64String(umschlagDesPeers));
            await stream.WriteAsync(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(antwort, Draht) + "\n"));
        });

        var angewendet = new List<SharedConfig>();
        var meldungen = new List<string>();
        var fertig = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var configSync = new ConfigSyncService(
            () => Identitaet(_kundengruppe, ownDeviceId),
            () => [new DeviceEntry { DeviceId = peerId, IpAddress = "127.0.0.1" }],
            meldung =>
            {
                lock (meldungen)
                {
                    meldungen.Add(meldung);
                }

                if (meldung.StartsWith("configsync applied", StringComparison.Ordinal) || meldung.Contains("abgelehnt", StringComparison.Ordinal)
                    || meldung.Contains("nicht neuer", StringComparison.Ordinal))
                {
                    fertig.TrySetResult();
                }
            });
        configSync.ConfigApplied += (_, konfiguration) => angewendet.Add(konfiguration);
        verdrahten?.Invoke(configSync);

        configSync.OnPeerConfigVersionObserved(null, new PeerConfigVersionInfo { DeviceId = peerId, ConfigVersion = angekuendigteVersion, ConfigEpoche = angekuendigteEpoche });
        try
        {
            await fertig.Task.WaitAsync(TimeSpan.FromSeconds(10));
        }
        catch (TimeoutException)
        {
            string[] bisher;
            lock (meldungen)
            {
                bisher = [.. meldungen];
            }

            throw new TimeoutException("Keine Rückmeldung des Config-Abgleichs. Bisher: " + string.Join(" | ", bisher));
        }

        await peerTask.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.True(anfrage!.Signiert, "Ein Gerät mit Kundenwurzel muss den signierten Umschlag anfordern.");
        return (angewendet, meldungen);
    }

    [Fact]
    public async Task GefaelschteKonfigurationVonUserGeraetB_WirdNichtUebernommen_DieEchteSchon()
    {
        var ich = Guid.NewGuid();

        var (angewendet, meldungen) = await RufeAb(GefaelschtVonB(999), 999, ich);
        Assert.Empty(angewendet);
        Assert.Contains(meldungen, m => m.Contains("abgelehnt (FalscheRolle)", StringComparison.Ordinal));
        Assert.Equal(0, new SettingsStore().Load().AppliedConfigVersion);
        Assert.False(File.Exists(AppPaths.SignedConfigFilePath));

        // Gegenprobe: dieselbe Art Nachricht mit der Signatur eines Admins wirkt.
        var (angewendet2, _) = await RufeAb(AdminKonfiguration(999), 999, ich);
        Assert.Equal(999, Assert.Single(angewendet2).ConfigVersion);
        Assert.Equal(999, new SettingsStore().Load().AppliedConfigVersion);
        Assert.True(File.Exists(AppPaths.SignedConfigFilePath));
    }

    [Fact]
    public async Task EinAlsDeinstalliertMarkiertesGeraet_RuftMitKundenwurzelDieSignierteKonfigurationWeiterAb()
    {
        var ich = Guid.NewGuid();
        new SettingsStore().Save(new OwnSettings { DeviceId = ich, CustomerGroupId = _kundengruppe, Removed = true });

        // Nur die vom Admin signierte Konfiguration kann die Markierung wieder aufheben.
        var (angewendet, _) = await RufeAb(AdminKonfiguration(7), 7, ich);

        Assert.Equal(7, Assert.Single(angewendet).ConfigVersion);
        Assert.Equal(7, new SettingsStore().Load().AppliedConfigVersion);
    }

    [Fact]
    public async Task ReplayEinerAltenKonfiguration_WirdAufEinemLaufendenPcAbgelehnt()
    {
        var ich = Guid.NewGuid();
        var (erste, _) = await RufeAb(AdminKonfiguration(9), 9, ich);
        Assert.Single(erste);

        // Ein Angreifer spielt eine echte, alte Konfiguration noch einmal ein und behauptet eine hohe Version.
        var (replay, meldungen) = await RufeAb(AdminKonfiguration(4), 50, ich);

        Assert.Empty(replay);
        Assert.Contains(meldungen, m => m.Contains("abgelehnt (Veraltet)", StringComparison.Ordinal));
        Assert.Equal(9, new SharedConfigStore().LadeSigniert()!.Konfiguration.ConfigVersion);
    }

    [Fact]
    public async Task ReplayEinerAltenKonfiguration_WirdAufEinemFrischenPcAkzeptiert_UndSpaeterErsetzt()
    {
        var ich = Guid.NewGuid();
        var (alt, _) = await RufeAb(AdminKonfiguration(4), 4, ich);
        Assert.Single(alt);

        var (neu, _) = await RufeAb(AdminKonfiguration(9), 9, ich);
        Assert.Equal(9, Assert.Single(neu).ConfigVersion);
    }

    [Fact]
    public async Task EineSignierteKonfiguration_SchlaegtDieUnsignierte_AuchBeiKleinerenZaehler()
    {
        var ich = Guid.NewGuid();
        JsonFileStore.Save(AppPaths.SharedConfigFilePath, new SharedConfig { ConfigVersion = 57 });
        new SettingsStore().Save(new OwnSettings { DeviceId = ich, CustomerGroupId = _kundengruppe, AppliedConfigVersion = 57 });

        // Epoche 1 (signiert) steht über Epoche 0 (unsigniert), der kleinere Zähler 5 spielt keine Rolle.
        var (angewendet, _) = await RufeAb(AdminKonfiguration(5), 5, ich);

        Assert.Equal(5, Assert.Single(angewendet).ConfigVersion);
        var settings = new SettingsStore().Load();
        Assert.Equal(5, settings.AppliedConfigVersion);
        Assert.Equal(1, settings.AppliedConfigEpoche);
    }

    [Fact]
    public async Task SignierteDeaktivierung_WirdFuerDasEigeneGeraetGemeldet_UndInDieGeraeteListeUebernommen()
    {
        var ich = Guid.NewGuid();
        var anderes = Guid.NewGuid();
        new DeviceStore().Save([new DeviceEntry { DeviceId = anderes, ComputerName = "PC-2" }]);
        var umschlag = AdminKonfiguration(3, c =>
        {
            GeraeteDaten.SetzeOverride(c, ich, LicenseOverride.ForceDisabled, T0);
            GeraeteDaten.SetzeOverride(c, anderes, LicenseOverride.ForceDisabled, T0);
        });

        OwnLicenseOverrideInfo? eigener = null;
        var (angewendet, _) = await RufeAb(umschlag, 3, ich, dienst => dienst.OwnLicenseOverrideObserved += (_, info) => eigener = info);

        Assert.Single(angewendet);
        Assert.Equal(LicenseOverride.ForceDisabled, eigener!.Override);
        Assert.Equal(LicenseOverride.ForceDisabled, new DeviceStore().Load().Single(d => d.DeviceId == anderes).LicenseOverride);
    }

    [Fact]
    public async Task AltgeraetMitRiesigerUnsignierterVersion_BlockiertDenAdminNicht()
    {
        var ich = Guid.NewGuid();
        var (erste, _) = await RufeAb(AdminKonfiguration(9), 9, ich);
        Assert.Single(erste);

        // 0.46.1 kennt keine Epoche: Version riesig, Epoche 0. Das darf weder einen Abruf auslösen noch den Admin ausbremsen.
        using var peer = new TcpListener(IPAddress.Loopback, AppConstants.ConfigSyncTcpPort);
        peer.Start();
        var altgeraet = Guid.NewGuid();
        await using var configSync = new ConfigSyncService(
            () => Identitaet(_kundengruppe, ich),
            () => [new DeviceEntry { DeviceId = altgeraet, IpAddress = "127.0.0.1" }]);
        configSync.OnPeerConfigVersionObserved(null, new PeerConfigVersionInfo { DeviceId = altgeraet, ConfigVersion = int.MaxValue - 5 });
        await Task.Delay(750);
        Assert.False(peer.Pending(), "Eine unsignierte Version darf keinen Abruf auslösen.");

        var veroeffentlicht = await configSync.PublishDeviceDataAsync(c => c);

        Assert.Equal(10, veroeffentlicht.ConfigVersion);
        var settings = new SettingsStore().Load();
        Assert.Equal(10, settings.AppliedConfigVersion);
        Assert.Equal(1, settings.AppliedConfigEpoche);
    }

    [Fact]
    public void AnkuendigungOhneEpoche_AusEinemAltgeraet_GiltAlsUnsigniert()
    {
        var json = $$"""{"customerGroupId":"{{_kundengruppe}}","originDeviceId":"{{Guid.NewGuid()}}","configVersion":2000000000,"sentAtUtc":"2026-12-01T08:00:00+00:00"}""";

        var ankuendigung = JsonSerializer.Deserialize<ConfigSyncAnnounceMessage>(json, Draht)!;

        Assert.Equal(0, ankuendigung.Epoche);
        Assert.True(ConfigStand.Vergleiche(ankuendigung.Epoche, ankuendigung.ConfigVersion, 1, 3) < 0);
        Assert.True(ConfigStand.Vergleiche(2, 1, 1, 900) > 0);
    }

    // --- Abruf bedienen (gemischter Betrieb) ---

    private async Task<ConfigSyncPullResponseMessage> FrageAn(int port, ConfigSyncPullRequestMessage anfrage)
    {
        using var client = new TcpClient();
        await client.ConnectAsync(IPAddress.Loopback, port);
        await using var stream = client.GetStream();
        await stream.WriteAsync(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(anfrage, Draht) + "\n"));
        var zeile = await BoundedLineReader.ReadLineAsync(stream, BoundedLineReader.MaxSignierteKonfigurationsZeile, CancellationToken.None);
        return JsonSerializer.Deserialize<ConfigSyncPullResponseMessage>(zeile!, Draht)!;
    }

    [Fact]
    public async Task GemischterBetrieb_NeueGeraeteBekommenNurDenUmschlag_AlteNurDieAlteForm()
    {
        var ich = Guid.NewGuid();
        new SettingsStore().Save(new OwnSettings { DeviceId = ich, CustomerGroupId = _kundengruppe });
        var speicher = new SharedConfigStore();
        speicher.Speichere(_vertrauen.PruefeEmpfangene(AdminKonfiguration(7, c =>
        {
            c.AlarmProfiles.Add(new AlarmProfile { Id = Guid.NewGuid(), Name = "Notfall" });
            GeraeteDaten.Bestaetige(c, _geraetB.Id, _geraetB.Fingerabdruck);
            GeraeteDaten.SetzeOverride(c, Guid.NewGuid(), LicenseOverride.ForceDisabled, T0);
        }), null).Wert!);

        var port = FreierTcpPort();
        await using var dienst = new ConfigSyncService(() => Identitaet(_kundengruppe, ich), () => []);
        dienst.Start(port);

        var neu = await FrageAn(port, new ConfigSyncPullRequestMessage(_kundengruppe, Guid.NewGuid(), Signiert: true));
        Assert.Null(neu.Config);
        Assert.False(string.IsNullOrEmpty(neu.SignierteKonfiguration));
        Assert.Null(_vertrauen.PruefeEmpfangene(Convert.FromBase64String(neu.SignierteKonfiguration!), null).Grund);

        // 0.46.1 kennt das Kennzeichen nicht (fehlt in der Anfrage) und bekommt ausschließlich die alte Form.
        var alt = await FrageAn(port, new ConfigSyncPullRequestMessage(_kundengruppe, Guid.NewGuid()));
        Assert.Null(alt.SignierteKonfiguration);
        Assert.Equal(7, alt.Config!.ConfigVersion);
        Assert.Contains(alt.Config.AlarmProfiles, p => p.Name == "Notfall");
        Assert.Empty(alt.Config.DeviceDirectory);
        Assert.Empty(alt.Config.DeviceStatus);
    }

    [Fact]
    public async Task KonfigurationEinesGesperrtenAdmins_WirdNichtWeitergegeben()
    {
        var ich = Guid.NewGuid();
        new SettingsStore().Save(new OwnSettings { DeviceId = ich, CustomerGroupId = _kundengruppe });
        new SharedConfigStore().Speichere(_vertrauen.PruefeEmpfangene(AdminKonfiguration(7), null).Wert!);
        var gesperrt = new KonfigurationsVertrauen(
            _kunde.Liste(nummer: 2, epoche: 2, ausweise: [_admin.Fingerabdruck]), new Ablage(_admin, _geraetB), _ => _geraetB.Ausweis);
        using var _ = KonfigurationsVertrauen.UseForTests(gesperrt);

        var port = FreierTcpPort();
        await using var dienst = new ConfigSyncService(() => Identitaet(_kundengruppe, ich), () => []);
        dienst.Start(port);

        var antwort = await FrageAn(port, new ConfigSyncPullRequestMessage(_kundengruppe, Guid.NewGuid(), Signiert: true));

        Assert.Null(antwort.SignierteKonfiguration);
        Assert.Null(antwort.Config);
    }

    [Fact]
    public async Task GeraeteAusweis_KannAbgerufenUndGeprueftWerden()
    {
        var ich = Guid.NewGuid();
        var port = FreierTcpPort();
        await using var dienst = new ConfigSyncService(() => Identitaet(_kundengruppe, ich), () => []);
        dienst.Start(port);

        var antwort = await FrageAn(port, new ConfigSyncPullRequestMessage(_kundengruppe, Guid.NewGuid(), Signiert: true, NurAusweis: true));

        var ausweis = new Ausweis(Convert.FromBase64String(antwort.Geraeteausweis!), Convert.FromBase64String(antwort.Zwischenstelle!));
        Assert.Equal(_geraetB.Fingerabdruck, _vertrauen.PruefeFremdenAusweis(ausweis)!.Value.Fingerabdruck);
        Assert.Null(antwort.SignierteKonfiguration);
    }

    private static int FreierTcpPort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    // --- Deaktivierung und Abmeldung über Boot-Calls (Discovery) ---

    private sealed record Empfaenger(DiscoveryService Dienst, int Port, Guid Id, TaskCompletionSource Aktualisiert);

    private async Task<Empfaenger> StarteEmpfaenger(Action<DiscoveryService>? verdrahten = null)
    {
        var id = Guid.NewGuid();
        var port = FreierUdpPort();
        var aktualisiert = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var dienst = new DiscoveryService(() => Identitaet(_kundengruppe, id), discoveryPort: port);
        dienst.DeviceUpdated += (_, _) => aktualisiert.TrySetResult();
        verdrahten?.Invoke(dienst);
        dienst.StartListening();
        await Task.CompletedTask;
        return new Empfaenger(dienst, port, id, aktualisiert);
    }

    private async Task Sende(int port, BootCallMessage nachricht)
    {
        using var socket = new UdpClient(0);
        var bytes = JsonSerializer.SerializeToUtf8Bytes(nachricht, Draht);
        await socket.SendAsync(bytes, bytes.Length, new IPEndPoint(IPAddress.Loopback, port));
    }

    private BootCallMessage Ankuendigung(Guid absender, Role rolle, IReadOnlyList<KnownDeviceSummary>? bekannte = null, string? abmeldung = null) =>
        new(MessageKind.Announce, _kundengruppe, absender, "PC-B", "B", "Raum", "1", rolle, false, 51999, "9.9.9", 0,
            DateTimeOffset.UtcNow, bekannte, SignierteAbmeldung: abmeldung);

    private async Task WarteAufNaechsteMeldung(Empfaenger empfaenger)
    {
        // Nachrichten werden nacheinander verarbeitet: Ist eine spätere durch, ist die frühere es auch.
        var marker = Guid.NewGuid();
        var signal = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        empfaenger.Dienst.DeviceUpdated += (_, e) =>
        {
            if (e.DeviceId == marker)
            {
                signal.TrySetResult();
            }
        };
        await Sende(empfaenger.Port, Ankuendigung(marker, Role.User));
        await signal.Task.WaitAsync(TimeSpan.FromSeconds(10));
    }

    [Fact]
    public async Task GefaelschteDeaktivierungDurchB_BleibtOhneWirkung_AufDemOpferUndAufDritten()
    {
        OwnLicenseOverrideInfo? eigeneOverride = null;
        OwnDeviceRemovedInfo? eigenesRemoved = null;
        var opfer = await StarteEmpfaenger(d =>
        {
            d.OwnLicenseOverrideObserved += (_, info) => eigeneOverride = info;
            d.OwnDeviceRemovedObserved += (_, info) => eigenesRemoved = info;
        });
        await using var _ = opfer.Dienst;
        var dritter = Guid.NewGuid();
        var jetzt = DateTimeOffset.UtcNow;

        // B gibt sich als Admin aus und deaktiviert das Opfer (A), einen Dritten und lässt ein Gerät endgültig löschen.
        var tombstone = Guid.NewGuid();
        var nachricht = Ankuendigung(_geraetB.Id, Role.Admin, new List<KnownDeviceSummary>
        {
            new(opfer.Id, "PC-A", "A", "Raum", "1", Role.User, "127.0.0.1", 51501, null, LicenseOverride.ForceDisabled, jetzt, true, jetzt),
            new(dritter, "PC-C", "C", "Raum", "3", Role.User, "127.0.0.1", 51503, null, LicenseOverride.ForceDisabled, jetzt, true, jetzt),
            new(_geraetB.Id, "PC-B", "B", "Raum", "1", Role.Admin, "", 51999, null, LicenseOverride.ForceDisabled, jetzt),
        }) with { PermanentlyRemovedDevices = [new PermanentlyRemovedDeviceSummary(tombstone, jetzt)] };
        await Sende(opfer.Port, nachricht);
        await opfer.Aktualisiert.Task.WaitAsync(TimeSpan.FromSeconds(10));
        await WarteAufNaechsteMeldung(opfer);

        Assert.Null(eigeneOverride);
        Assert.Null(eigenesRemoved);
        var geraete = new DeviceStore().Load();
        Assert.All(geraete.Where(d => d.DeviceId != Guid.Empty), d =>
        {
            Assert.Equal(LicenseOverride.None, d.LicenseOverride);
            Assert.False(d.Removed);
        });
        Assert.False(RemovedDeviceStore.Contains(new RemovedDeviceStore().Load(), tombstone));
    }

    [Fact]
    public async Task GefaelschteDeaktivierung_WirktOhneKundenwurzel_WieBisher_AlsNegativprobe()
    {
        using var _ = KonfigurationsVertrauen.UseForTests(null);
        OwnLicenseOverrideInfo? eigeneOverride = null;
        var opfer = await StarteEmpfaenger(d => d.OwnLicenseOverrideObserved += (_, info) => eigeneOverride = info);
        await using var __ = opfer.Dienst;

        await Sende(opfer.Port, Ankuendigung(_geraetB.Id, Role.Admin, new List<KnownDeviceSummary>
        {
            new(opfer.Id, "PC-A", "A", "Raum", "1", Role.User, "127.0.0.1", 51501, null, LicenseOverride.ForceDisabled, DateTimeOffset.UtcNow),
        }));
        await opfer.Aktualisiert.Task.WaitAsync(TimeSpan.FromSeconds(10));
        await WarteAufNaechsteMeldung(opfer);

        Assert.Equal(LicenseOverride.ForceDisabled, eigeneOverride!.Override);
    }

    [Fact]
    public async Task DieUnsignierteSelbstabmeldung_ZaehltNicht_DieSignierteBestaetigterGeraeteSchon()
    {
        var empfaenger = await StarteEmpfaenger();
        await using var _ = empfaenger.Dienst;
        new SettingsStore().Save(new OwnSettings { DeviceId = empfaenger.Id, CustomerGroupId = _kundengruppe });
        new SharedConfigStore().Speichere(_vertrauen.PruefeEmpfangene(AdminKonfiguration(4, c => GeraeteDaten.Bestaetige(c, _geraetB.Id, _geraetB.Fingerabdruck)), null).Wert!);
        var jetzt = DateTimeOffset.UtcNow;
        var selbst = new List<KnownDeviceSummary>
        {
            new(_geraetB.Id, "PC-B", "B", "Raum", "1", Role.User, "", 0, null, LicenseOverride.None, null, true, jetzt),
        };

        // Nur der alte Weg (nur 0.46.1 versteht ihn): ohne Wirkung.
        await Sende(empfaenger.Port, Ankuendigung(_geraetB.Id, Role.User, selbst));
        await empfaenger.Aktualisiert.Task.WaitAsync(TimeSpan.FromSeconds(10));
        await WarteAufNaechsteMeldung(empfaenger);
        Assert.False(new DeviceStore().Load().Single(d => d.DeviceId == _geraetB.Id).Removed);

        // Gegenprobe: mit der signierten Abmeldung wirkt dieselbe Meldung.
        var abmeldung = Convert.ToBase64String(_vertrauen.SigniereAbmeldung(_geraetB.Id, jetzt));
        await Sende(empfaenger.Port, Ankuendigung(_geraetB.Id, Role.User, selbst, abmeldung));
        await WarteAufNaechsteMeldung(empfaenger);
        var eintrag = new DeviceStore().Load().Single(d => d.DeviceId == _geraetB.Id);
        Assert.True(eintrag.Removed);
        Assert.Equal(jetzt, eintrag.RemovedSetAtUtc);
    }

    [Fact]
    public async Task SignierteAbmeldung_EinesUnbestaetigtenGeraets_ZaehltNicht()
    {
        var empfaenger = await StarteEmpfaenger();
        await using var _ = empfaenger.Dienst;
        new SettingsStore().Save(new OwnSettings { DeviceId = empfaenger.Id, CustomerGroupId = _kundengruppe });
        new SharedConfigStore().Speichere(_vertrauen.PruefeEmpfangene(AdminKonfiguration(4), null).Wert!);

        var abmeldung = Convert.ToBase64String(_vertrauen.SigniereAbmeldung(_geraetB.Id, DateTimeOffset.UtcNow));
        await Sende(empfaenger.Port, Ankuendigung(_geraetB.Id, Role.User, abmeldung: abmeldung));
        await empfaenger.Aktualisiert.Task.WaitAsync(TimeSpan.FromSeconds(10));
        await WarteAufNaechsteMeldung(empfaenger);

        Assert.False(new DeviceStore().Load().Single(d => d.DeviceId == _geraetB.Id).Removed);
    }

    [Fact]
    public async Task FremdeAbmeldung_DieBAlsAbsenderAnA_Haengt_ZaehltNicht()
    {
        var empfaenger = await StarteEmpfaenger();
        await using var _ = empfaenger.Dienst;
        var a = _kunde.Geraet(Role.User);
        new SettingsStore().Save(new OwnSettings { DeviceId = empfaenger.Id, CustomerGroupId = _kundengruppe });
        new SharedConfigStore().Speichere(_vertrauen.PruefeEmpfangene(AdminKonfiguration(4, c =>
        {
            GeraeteDaten.Bestaetige(c, a.Id, a.Fingerabdruck);
            GeraeteDaten.Bestaetige(c, _geraetB.Id, _geraetB.Fingerabdruck);
        }), null).Wert!);

        // Echte, von A signierte Abmeldung, die B aufgezeichnet hat und unter seiner eigenen Absender-ID erneut sendet.
        var vonA = Convert.ToBase64String(new KonfigurationsVertrauen(_kunde.Liste(), a, zweck => a.Ausweis).SigniereAbmeldung(a.Id, DateTimeOffset.UtcNow));
        await Sende(empfaenger.Port, Ankuendigung(a.Id, Role.User));
        await empfaenger.Aktualisiert.Task.WaitAsync(TimeSpan.FromSeconds(10));
        await Sende(empfaenger.Port, Ankuendigung(_geraetB.Id, Role.User, abmeldung: vonA));
        await WarteAufNaechsteMeldung(empfaenger);

        Assert.All(new DeviceStore().Load(), d => Assert.False(d.Removed));
    }

    [Fact]
    public async Task SignierterStatus_WirdBeiJedemBootCallErneutEingetragen_AuchWennDerAbgleichEinSchreibenVerlor()
    {
        var empfaenger = await StarteEmpfaenger();
        await using var _ = empfaenger.Dienst;
        new SettingsStore().Save(new OwnSettings { DeviceId = empfaenger.Id, CustomerGroupId = _kundengruppe });
        new SharedConfigStore().Speichere(_vertrauen.PruefeEmpfangene(
            AdminKonfiguration(5, c => GeraeteDaten.SetzeOverride(c, _geraetB.Id, LicenseOverride.ForceDisabled, T0)), null).Wert!);

        await Sende(empfaenger.Port, Ankuendigung(_geraetB.Id, Role.User));
        await empfaenger.Aktualisiert.Task.WaitAsync(TimeSpan.FromSeconds(10));
        await WarteAufNaechsteMeldung(empfaenger);

        Assert.Equal(LicenseOverride.ForceDisabled, new DeviceStore().Load().Single(d => d.DeviceId == _geraetB.Id).LicenseOverride);
    }

    [Fact]
    public async Task ErsteSignatur_VonUnsignierterAltkonfiguration_GehtStillUndStehtImProtokoll()
    {
        // Ausgangszustand wie nach 0.46.x: unsignierte Konfiguration mit Inhalt, nie bestätigt.
        var ich = _admin.Id;
        new SettingsStore().Save(new OwnSettings { DeviceId = ich, CustomerGroupId = _kundengruppe });
        JsonFileStore.Save(AppPaths.SharedConfigFilePath, new SharedConfig
        {
            ConfigVersion = 3,
            AlarmProfiles = { new AlarmProfile { Id = Guid.NewGuid(), Name = "Vom Vorgänger" } },
        });
        await using var dienst = new ConfigSyncService(() => Identitaet(_kundengruppe, ich), () => []);
        Assert.NotNull(ConfigSyncService.ErsteSignaturKonfiguration());

        await dienst.PublishAsync(c => c, EditScopeKind.Profile, Guid.NewGuid(), "Empfänger", "", "Raum 1");

        Assert.True(SharedConfigStore.HatSignierte);
        Assert.Null(ConfigSyncService.ErsteSignaturKonfiguration());
        Assert.Contains(new ConfigHistoryStore().Load(), e => e.FieldPath == "Vorhandene Einstellungen übernommen" && e.ChangedByDeviceId == ich);
        Assert.Contains(new SharedConfigStore().LoadOrCreate().AlarmProfiles, p => p.Name == "Vom Vorgänger");
    }

    [Fact]
    public async Task ErsteSignatur_OhneAdminSchluessel_SignierenNichtMoeglichUndKeinProtokolleintrag()
    {
        using var ohneSchluessel = KonfigurationsVertrauen.UseForTests(null);
        var ich = _admin.Id;
        new SettingsStore().Save(new OwnSettings { DeviceId = ich, CustomerGroupId = _kundengruppe });
        JsonFileStore.Save(AppPaths.SharedConfigFilePath, new SharedConfig { ConfigVersion = 3, AlarmProfiles = { new AlarmProfile { Id = Guid.NewGuid(), Name = "X" } } });
        await using var dienst = new ConfigSyncService(() => Identitaet(_kundengruppe, ich), () => []);

        Assert.Null(ConfigSyncService.ErsteSignaturKonfiguration());
        await dienst.PublishAsync(c => c, EditScopeKind.Profile, Guid.NewGuid(), "x", "", "");

        Assert.DoesNotContain(new ConfigHistoryStore().Load(), e => e.FieldPath == "Vorhandene Einstellungen übernommen");
    }

    [Fact]
    public async Task AufgezeichneteAbmeldung_AusserhalbDerFrist_WirdAbgelehnt()
    {
        var empfaenger = await StarteEmpfaenger();
        await using var _ = empfaenger.Dienst;
        new SettingsStore().Save(new OwnSettings { DeviceId = empfaenger.Id, CustomerGroupId = _kundengruppe });
        new SharedConfigStore().Speichere(_vertrauen.PruefeEmpfangene(AdminKonfiguration(4, c => GeraeteDaten.Bestaetige(c, _geraetB.Id, _geraetB.Fingerabdruck)), null).Wert!);
        var selbst = new List<KnownDeviceSummary>
        {
            new(_geraetB.Id, "PC-B", "B", "Raum", "1", Role.User, "", 0, null, LicenseOverride.None, null, true, DateTimeOffset.UtcNow),
        };
        var alt = DateTimeOffset.UtcNow - DiscoveryService.AbmeldungMaxAbweichung - TimeSpan.FromMinutes(5);
        var abmeldung = Convert.ToBase64String(_vertrauen.SigniereAbmeldung(_geraetB.Id, alt));

        await Sende(empfaenger.Port, Ankuendigung(_geraetB.Id, Role.User, selbst, abmeldung));
        await WarteAufNaechsteMeldung(empfaenger);

        Assert.False(new DeviceStore().Load().Single(d => d.DeviceId == _geraetB.Id).Removed);
        // Gegenprobe: dieselbe Abmeldung mit frischem Zeitpunkt wirkt.
        var frisch = Convert.ToBase64String(_vertrauen.SigniereAbmeldung(_geraetB.Id, DateTimeOffset.UtcNow));
        await Sende(empfaenger.Port, Ankuendigung(_geraetB.Id, Role.User, selbst, frisch));
        await WarteAufNaechsteMeldung(empfaenger);
        Assert.True(new DeviceStore().Load().Single(d => d.DeviceId == _geraetB.Id).Removed);
    }

    // --- #343: Protokoll von Verifizieren und Sperren ---

    private GeraeteZulassungAnfrage Zulassung(DeviceApprovalAction aktion, TestGeraet geraet, bool neuBestaetigt = false) =>
        new(aktion, geraet.Id, "PC-0107", geraet.Fingerabdruck, neuBestaetigt, _admin.Id, "ADMIN-PC", "a.leiter");

    [Fact]
    public async Task ZulassenUndSperren_StehenSigniertImProtokoll_UndUeberstehenNeustartUndKette()
    {
        var ich = _admin.Id;
        new SettingsStore().Save(new OwnSettings { DeviceId = ich, CustomerGroupId = _kundengruppe });
        await using var dienst = new ConfigSyncService(() => Identitaet(_kundengruppe, ich), () => []);

        await dienst.PublishDeviceApprovalAsync(Zulassung(DeviceApprovalAction.Approve, _geraetB));
        await dienst.PublishDeviceApprovalAsync(Zulassung(DeviceApprovalAction.Block, _geraetB));

        var geladen = _vertrauen.LadeGespeicherte();
        Assert.Null(geladen!.Grund);
        var log = geladen.Wert!.Konfiguration.DeviceApprovalLog;
        Assert.Equal([DeviceApprovalAction.Approve, DeviceApprovalAction.Block], log.Entries.Select(e => e.Action));
        Assert.All(log.Entries, e =>
        {
            Assert.Equal(_geraetB.Fingerabdruck.ToString(), e.Fingerprint);
            Assert.Equal(_admin.Id, e.ActorDeviceId);
            Assert.Equal(_geraetB.Id, e.DeviceId);
        });
        Assert.True(GeraeteProtokoll.IstUnversehrt(log));
        Assert.False(GeraeteDaten.IstBestaetigt(geladen.Wert.Konfiguration, _geraetB.Id));
        Assert.True(geladen.Wert.Konfiguration.DeviceStatus[_geraetB.Id].Blocked);
    }

    [Fact]
    public async Task ZulassenOhneProtokoll_UeberDieAllgemeineVeroeffentlichung_WirdAbgelehnt_UndDerAkteurKommtVomEigenenPc()
    {
        var ich = _admin.Id;
        new SettingsStore().Save(new OwnSettings { DeviceId = ich, CustomerGroupId = _kundengruppe });
        await using var dienst = new ConfigSyncService(() => Identitaet(_kundengruppe, ich), () => []);

        await Assert.ThrowsAsync<GeraeteZulassungException>(() => dienst.PublishDeviceDataAsync(c =>
        {
            c.DeviceDirectory[_geraetB.Id] = _geraetB.Fingerabdruck.ToString();
            return c;
        }));
        Assert.False(SharedConfigStore.HatSignierte);

        // Ein falscher Akteur in der Anfrage wird durch die Identität dieses PCs ersetzt.
        var vorgetaeuscht = Zulassung(DeviceApprovalAction.Approve, _geraetB) with { AdminGeraeteId = Guid.NewGuid(), AdminBenutzer = "fremd" };
        await dienst.PublishDeviceApprovalAsync(vorgetaeuscht);
        var eintrag = _vertrauen.LadeGespeicherte()!.Wert!.Konfiguration.DeviceApprovalLog.Entries.Single();
        Assert.Equal(ich, eintrag.ActorDeviceId);
        Assert.Equal(string.Empty, eintrag.ActorUser);
    }

    [Fact]
    public async Task UnzulaessigeZulassung_AendertNichts_UndStehtImAuditLog()
    {
        var ich = _admin.Id;
        new SettingsStore().Save(new OwnSettings { DeviceId = ich, CustomerGroupId = _kundengruppe });
        var audit = new List<string>();
        await using var dienst = new ConfigSyncService(() => Identitaet(_kundengruppe, ich), () => [], audit.Add);
        await dienst.PublishDeviceApprovalAsync(Zulassung(DeviceApprovalAction.Approve, _geraetB));
        var vorher = _vertrauen.LadeGespeicherte()!.Wert!.Konfiguration.ConfigVersion;

        // Ein Admin-PC lässt sich nicht selbst zu; das scheitert, bevor etwas signiert wird.
        var selbst = new GeraeteZulassungAnfrage(DeviceApprovalAction.Approve, ich, "ADMIN-PC", _admin.Fingerabdruck, false, ich, "ADMIN-PC", "a.leiter");
        await Assert.ThrowsAsync<GeraeteZulassungException>(() => dienst.PublishDeviceApprovalAsync(selbst));

        var nachher = _vertrauen.LadeGespeicherte()!.Wert!.Konfiguration;
        Assert.Equal(vorher, nachher.ConfigVersion);
        Assert.Single(nachher.DeviceApprovalLog.Entries);
        Assert.Contains(audit, m => m.StartsWith("geraetezulassung fehlgeschlagen aktion=Approve", StringComparison.Ordinal));
        // Gegenprobe: die erfolgreiche Zulassung hat keinen Fehlereintrag erzeugt.
        Assert.Single(audit, m => m.StartsWith("geraetezulassung fehlgeschlagen", StringComparison.Ordinal));
    }

    [Fact]
    public async Task RueckgaengigMachenEinerGruppenaenderung_LaesstDasProtokollStehen()
    {
        var ich = _admin.Id;
        new SettingsStore().Save(new OwnSettings { DeviceId = ich, CustomerGroupId = _kundengruppe });
        await using var dienst = new ConfigSyncService(() => Identitaet(_kundengruppe, ich), () => []);
        await dienst.PublishDeviceApprovalAsync(Zulassung(DeviceApprovalAction.Approve, _geraetB));
        var profil = Guid.NewGuid();
        await dienst.PublishAsync(c =>
        {
            c.AlarmProfiles.Add(new AlarmProfile { Id = profil, Name = "Notfall" });
            return c;
        }, EditScopeKind.Profile, profil, "AlarmProfil.Name", "", "Notfall");

        Assert.True(await dienst.UndoLastChangeAsync(EditScopeKind.Profile, profil));

        var konfiguration = _vertrauen.LadeGespeicherte()!.Wert!.Konfiguration;
        Assert.Empty(konfiguration.AlarmProfiles);
        Assert.Single(konfiguration.DeviceApprovalLog.Entries);
        Assert.True(GeraeteDaten.IstBestaetigt(konfiguration, _geraetB.Id));
    }

    [Fact]
    public async Task Rueckgaengig_NimmtNurDieGewaehlteGruppeZurueck_UndBleibtImVerlauf()
    {
        var ich = _admin.Id;
        new SettingsStore().Save(new OwnSettings { DeviceId = ich, CustomerGroupId = _kundengruppe });
        await using var dienst = new ConfigSyncService(() => Identitaet(_kundengruppe, ich), () => []);
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        Task Aendere(Guid id, Action<SharedConfig> was) => dienst.PublishAsync(c =>
        {
            was(c);
            return c;
        }, EditScopeKind.Group, id, "Gruppe", null, null);
        string Name(Guid id) => _vertrauen.LadeGespeicherte()!.Wert!.Konfiguration.DeviceGroups.Single(g => g.Id == id).Name;

        await Aendere(a, c => c.DeviceGroups.Add(new DeviceGroup { Id = a, Name = "A1" }));
        await Aendere(a, c => c.DeviceGroups.Single(g => g.Id == a).Name = "A2");
        await Aendere(b, c => c.DeviceGroups.Add(new DeviceGroup { Id = b, Name = "B1" }));

        Assert.True(await dienst.UndoLastChangeAsync(EditScopeKind.Group, a));

        Assert.Equal("A1", Name(a));
        Assert.Equal("B1", Name(b));
        var verlauf = new ConfigHistoryStore().Load();
        Assert.Equal(4, verlauf.Count);
        Assert.Single(verlauf, e => e.FieldPath == "Undo: Gruppe" && e.RevertsEntryId is not null);

        // Der nächste Schritt geht weiter zurück, statt das Rückgängig wieder umzudrehen: Die Gruppe war davor noch nicht da.
        Assert.True(await dienst.UndoLastChangeAsync(EditScopeKind.Group, a));
        Assert.DoesNotContain(_vertrauen.LadeGespeicherte()!.Wert!.Konfiguration.DeviceGroups, g => g.Id == a);
        Assert.Equal("B1", Name(b));
        Assert.False(await dienst.UndoLastChangeAsync(EditScopeKind.Group, a));
    }

    [Fact]
    public void VeraendertesProtokoll_ImUmschlag_WirdAbgelehnt_AuchMitBeiBehaltenerLaenge()
    {
        var umschlag = AdminKonfiguration(5, c => GeraeteZulassung.Anwenden(c, Zulassung(DeviceApprovalAction.Approve, _geraetB), T0));
        Assert.Null(_vertrauen.PruefeEmpfangene(umschlag, null).Grund);

        var verfaelscht = (byte[])umschlag.Clone();
        var stelle = verfaelscht.AsSpan().IndexOf("PC-0107"u8);
        Assert.True(stelle >= 0);
        verfaelscht[stelle + "PC-010".Length] = (byte)'8';

        Assert.Equal(Ablehnungsgrund.SignaturUngueltig, _vertrauen.PruefeEmpfangene(verfaelscht, null).Grund);
    }

    [Fact]
    public async Task EmpfangenesProtokoll_DasBisherigeEintraegeVerliert_WirdImLogGemeldet_EinFortgeschriebenesNicht()
    {
        var ich = Guid.NewGuid();
        void Zweimal(SharedConfig c)
        {
            GeraeteZulassung.Anwenden(c, Zulassung(DeviceApprovalAction.Approve, _geraetB), T0);
            GeraeteZulassung.Anwenden(c, Zulassung(DeviceApprovalAction.Block, _geraetB), T0.AddMinutes(1));
        }

        var (erste, _) = await RufeAb(AdminKonfiguration(4, Zweimal), 4, ich);
        Assert.Single(erste);

        // Gegenprobe zuerst: Eine Konfiguration, die das Protokoll fortschreibt, löst keine Meldung aus.
        var (fort, meldungenFort) = await RufeAb(AdminKonfiguration(5, c =>
        {
            Zweimal(c);
            GeraeteZulassung.Anwenden(c, Zulassung(DeviceApprovalAction.Unblock, _geraetB), T0.AddMinutes(2));
        }), 5, ich);
        Assert.Single(fort);
        Assert.DoesNotContain(meldungenFort, m => m.Contains("auffällig", StringComparison.Ordinal));

        // Ein Admin-PC liefert eine neuere Konfiguration, in der die bisherigen Einträge fehlen.
        var (ohne, meldungenOhne) = await RufeAb(AdminKonfiguration(6), 6, ich);
        Assert.Single(ohne);
        Assert.Contains(meldungenOhne, m => m.Contains("Protokoll von Verifizieren und Sperren", StringComparison.Ordinal) && m.Contains("auffällig", StringComparison.Ordinal));
    }

    // --- Wirkung der Sperre (#321) ---

    [Fact]
    public async Task GesperrtesGeraet_BekommtKeineEinstellungen_EinNichtGesperrtesSchon()
    {
        var ich = _admin.Id;
        new SettingsStore().Save(new OwnSettings { DeviceId = ich, CustomerGroupId = _kundengruppe });
        var audit = new List<string>();
        await using var dienst = new ConfigSyncService(() => Identitaet(_kundengruppe, ich), () => [], audit.Add);
        await dienst.PublishDeviceApprovalAsync(Zulassung(DeviceApprovalAction.Approve, _geraetB));
        var port = FreierTcpPort();
        dienst.Start(port);

        // Gegenprobe zuerst: Solange B nur zugelassen ist, bekommt es den Umschlag.
        var vorher = await FrageAn(port, new ConfigSyncPullRequestMessage(_kundengruppe, _geraetB.Id, Signiert: true));
        Assert.False(string.IsNullOrEmpty(vorher.SignierteKonfiguration));

        await dienst.PublishDeviceApprovalAsync(Zulassung(DeviceApprovalAction.Block, _geraetB));

        var gesperrt = await FrageAn(port, new ConfigSyncPullRequestMessage(_kundengruppe, _geraetB.Id, Signiert: true));
        Assert.Null(gesperrt.SignierteKonfiguration);
        Assert.Null(gesperrt.Config);
        var gesperrtAlt = await FrageAn(port, new ConfigSyncPullRequestMessage(_kundengruppe, _geraetB.Id));
        Assert.Null(gesperrtAlt.Config);
        Assert.Contains(audit, m => m.Contains("gesperrten Geräts abgewiesen", StringComparison.Ordinal));

        // Ein anderes, nicht gesperrtes Gerät bekommt weiter die Konfiguration, und das gesperrte Gerät kann seinen Ausweis zeigen (Wieder-Zulassen).
        var anderes = await FrageAn(port, new ConfigSyncPullRequestMessage(_kundengruppe, Guid.NewGuid(), Signiert: true));
        Assert.False(string.IsNullOrEmpty(anderes.SignierteKonfiguration));
        var ausweis = await FrageAn(port, new ConfigSyncPullRequestMessage(_kundengruppe, _geraetB.Id, Signiert: true, NurAusweis: true));
        Assert.False(string.IsNullOrEmpty(ausweis.Geraeteausweis));

        // Nach dem Wieder-Zulassen bekommt B wieder die Konfiguration.
        await dienst.PublishDeviceApprovalAsync(Zulassung(DeviceApprovalAction.Unblock, _geraetB));
        var danach = await FrageAn(port, new ConfigSyncPullRequestMessage(_kundengruppe, _geraetB.Id, Signiert: true));
        Assert.False(string.IsNullOrEmpty(danach.SignierteKonfiguration));
    }

    [Fact]
    public async Task EigeneSperre_WirdAusDerSigniertenKonfigurationUebernommen_UndMitDemWiederZulassenAufgehoben()
    {
        var ich = _geraetB.Id;
        new SettingsStore().Save(new OwnSettings { DeviceId = ich, CustomerGroupId = _kundengruppe });

        var (gesperrt, _) = await RufeAb(AdminKonfiguration(3, c =>
        {
            GeraeteZulassung.Anwenden(c, Zulassung(DeviceApprovalAction.Approve, _geraetB), T0);
            GeraeteZulassung.Anwenden(c, Zulassung(DeviceApprovalAction.Block, _geraetB), T0.AddMinutes(1));
        }), 3, ich);
        Assert.Single(gesperrt);
        Assert.True(new SettingsStore().Load().Blocked);

        var (frei, _) = await RufeAb(AdminKonfiguration(4, c =>
        {
            GeraeteZulassung.Anwenden(c, Zulassung(DeviceApprovalAction.Approve, _geraetB), T0);
            GeraeteZulassung.Anwenden(c, Zulassung(DeviceApprovalAction.Block, _geraetB), T0.AddMinutes(1));
            GeraeteZulassung.Anwenden(c, Zulassung(DeviceApprovalAction.Unblock, _geraetB), T0.AddMinutes(2));
        }), 4, ich);
        Assert.Single(frei);
        Assert.False(new SettingsStore().Load().Blocked);
    }

    [Fact]
    public async Task GesperrterPeer_WirdInDerGeraeteListeVermerkt_AusGesperrtenWirdAnderesNicht()
    {
        var ich = Guid.NewGuid();
        new SettingsStore().Save(new OwnSettings { DeviceId = ich, CustomerGroupId = _kundengruppe });
        var devices = new DeviceStore();
        devices.Save([new DeviceEntry { DeviceId = _geraetB.Id, IpAddress = "10.0.0.2" }, new DeviceEntry { DeviceId = Guid.NewGuid(), IpAddress = "10.0.0.3" }]);

        await RufeAb(AdminKonfiguration(3, c =>
        {
            GeraeteZulassung.Anwenden(c, Zulassung(DeviceApprovalAction.Approve, _geraetB), T0);
            GeraeteZulassung.Anwenden(c, Zulassung(DeviceApprovalAction.Block, _geraetB), T0.AddMinutes(1));
        }), 3, ich);

        var liste = devices.Load();
        Assert.True(liste.Single(d => d.DeviceId == _geraetB.Id).Blocked);
        Assert.Single(liste, d => d.Blocked);
        Assert.Single(RecipientResolver.OnlyActive(liste, new HashSet<Guid>()));
    }

    private sealed class Ablage(TestGeraet admin, TestGeraet geraet) : ISchluesselablage
    {
        public System.Security.Cryptography.ECDsa Oeffne(Schluesselzweck zweck) => (zweck == Schluesselzweck.Admin ? admin : geraet).Oeffne(zweck);
    }
}
