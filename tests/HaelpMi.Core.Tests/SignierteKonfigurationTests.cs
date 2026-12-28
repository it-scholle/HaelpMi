using System.Security.Cryptography;
using System.Text;
using HaelpMi.Core.Konfiguration;
using HaelpMi.Core.Models;
using HaelpMi.Core.Storage;
using HaelpMi.Core.Vertrauen;
using Xunit;

namespace HaelpMi.Core.Tests;

/// <summary>AP 4 (#321, #15): Prüfung, Reihenfolge und Speicherung der signierten Konfiguration.</summary>
public sealed class SignierteKonfigurationTests : IDisposable
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 1, 8, 0, 0, TimeSpan.Zero);

    private readonly TestAppDataScope _daten = new();
    private readonly VertrauenTestUmgebung _kunde = new();
    private readonly TestGeraet _admin;
    private readonly TestGeraet _user;

    public SignierteKonfigurationTests()
    {
        _admin = _kunde.Geraet(Role.Admin);
        _user = _kunde.Geraet(Role.User);
    }

    public void Dispose() => _daten.Dispose();

    private KonfigurationsVertrauen Vertrauen(Vertrauensliste? liste = null, TestGeraet? admin = null, TestGeraet? geraet = null) =>
        new(liste ?? _kunde.Liste(), new Ablage(admin ?? _admin, geraet ?? _user), zweck => zweck == Schluesselzweck.Admin ? (admin ?? _admin).Ausweis : (geraet ?? _user).Ausweis);

    private string Inhalt(int zaehler, long epoche = 1, DateTimeOffset? zeitpunkt = null, Action<SharedConfig>? fuelle = null)
    {
        var konfiguration = new SharedConfig { ConfigVersion = zaehler };
        fuelle?.Invoke(konfiguration);
        return Encoding.UTF8.GetString(KonfigurationsInhalt.Schreibe(new KonfigurationsInhalt
        {
            Formatversion = KonfigurationsInhalt.AktuelleFormatversion,
            Zeitpunkt = zeitpunkt ?? T0,
            Epoche = epoche,
            Konfiguration = konfiguration,
        }));
    }

    private byte[] VomAdmin(int zaehler, long epoche = 1, DateTimeOffset? zeitpunkt = null, TestGeraet? admin = null, Action<SharedConfig>? fuelle = null) =>
        _kunde.Signiere(UmschlagArt.Konfiguration, admin ?? _admin, Inhalt(zaehler, epoche, zeitpunkt, fuelle));

    /// <summary>Eine Fälschung, wie sie ein Gerät mit dem User-Installer und eigenem Programm baut.</summary>
    private byte[] VomUserGeraet(int zaehler) =>
        _kunde.SigniereRoh(UmschlagArt.Konfiguration, _user.Schluessel, _user.Ausweis, Inhalt(zaehler));

    [Fact]
    public void KonfigurationVomAdminWirdAngenommen_UndEnthaeltDenSignierten_Zaehler()
    {
        var ergebnis = Vertrauen().PruefeEmpfangene(VomAdmin(7), bekannt: null);

        Assert.Null(ergebnis.Grund);
        Assert.Equal(7, ergebnis.Wert!.Konfiguration.ConfigVersion);
        Assert.Equal(new KonfigurationsStand(1, 7, T0, _admin.Id), ergebnis.Wert.Stand);
    }

    [Fact]
    public void KonfigurationVonEinemUserGeraet_WirdAbgelehnt_AuchMitHoeheremZaehler()
    {
        var vertrauen = Vertrauen();
        var echt = vertrauen.PruefeEmpfangene(VomAdmin(5), null).Wert!;

        var gefaelscht = vertrauen.PruefeEmpfangene(VomUserGeraet(999), echt);

        Assert.Equal(Ablehnungsgrund.FalscheRolle, gefaelscht.Grund);
        // Gegenprobe: dieselbe Nachricht mit der Signatur eines Admins wirkt.
        Assert.Null(vertrauen.PruefeEmpfangene(VomAdmin(999), echt).Grund);
    }

    [Fact]
    public void KonfigurationMitFremderKundenwurzel_WirdAbgelehnt()
    {
        var fremd = new VertrauenTestUmgebung(_kunde.Anker.Kundengruppe);
        var fremderAdmin = fremd.Geraet(Role.Admin);
        var umschlag = fremd.Signiere(UmschlagArt.Konfiguration, fremderAdmin, Inhalt(50));

        Assert.Equal(Ablehnungsgrund.AusweisUngueltig, Vertrauen().PruefeEmpfangene(umschlag, null).Grund);
    }

    [Fact]
    public void VerfaelschterInhalt_WirdAbgelehnt()
    {
        var umschlag = VomAdmin(3);
        var verfaelscht = (byte[])umschlag.Clone();
        verfaelscht[umschlag.AsSpan().IndexOf("\"configVersion\":3"u8) + "\"configVersion\":".Length] = (byte)'9';

        Assert.Equal(Ablehnungsgrund.SignaturUngueltig, Vertrauen().PruefeEmpfangene(verfaelscht, null).Grund);
    }

    [Fact]
    public void Speichern_dann_Laden_liefert_immer_den_neuesten_Stand_auch_bei_gleichem_Zeitstempel()
    {
        var vertrauen = Vertrauen();
        var zeit = DateTime.UtcNow;
        AngenommeneKonfiguration? bekannt = null;
        for (var version = 10; version < 40; version++)
        {
            var angenommen = vertrauen.PruefeEmpfangene(VomAdmin(version), bekannt).Wert!;
            vertrauen.Speichere(angenommen);
            // Zeitstempel der Platte sind grob: zwei Speicherungen kurz nacheinander tragen dieselbe Zeit.
            File.SetLastWriteTimeUtc(AppPaths.SignedConfigFilePath, zeit);

            var geladen = vertrauen.LadeGespeicherte();
            Assert.Equal(version, geladen!.Wert!.Konfiguration.ConfigVersion);
            bekannt = angenommen;
        }
    }

    [Fact]
    public void AlteKonfiguration_WirdAbgelehnt_AuchNachEinemNeustart()
    {
        var vertrauen = Vertrauen();
        var neu = vertrauen.PruefeEmpfangene(VomAdmin(9), null).Wert!;
        vertrauen.Speichere(neu);

        // Neustart: neue Instanz, nur die Datei auf der Platte ist geblieben.
        var nachNeustart = Vertrauen();
        var gespeichert = nachNeustart.LadeGespeicherte();
        Assert.True(gespeichert!.Gueltig);

        var replay = nachNeustart.PruefeEmpfangene(VomAdmin(4), gespeichert.Wert);
        Assert.Equal(Ablehnungsgrund.Veraltet, replay.Grund);
        Assert.Equal(Ablehnungsgrund.Veraltet, nachNeustart.PruefeEmpfangene(VomAdmin(9), gespeichert.Wert).Grund);
        Assert.Null(nachNeustart.PruefeEmpfangene(VomAdmin(10), gespeichert.Wert).Grund);
    }

    [Fact]
    public void AlteKonfiguration_WirdAufEinemFrischenPc_Akzeptiert_UndSpaeterErsetzt()
    {
        var vertrauen = Vertrauen();
        var alt = vertrauen.PruefeEmpfangene(VomAdmin(4), null);
        Assert.Null(alt.Grund);

        Assert.Null(vertrauen.PruefeEmpfangene(VomAdmin(9), alt.Wert).Grund);
    }

    [Fact]
    public void GleicherZaehler_EntscheidetDerSignierteZeitpunkt_DannDieGeraeteId()
    {
        var anderer = _kunde.Geraet(Role.Admin);
        var vertrauen = Vertrauen();
        var bekannt = vertrauen.PruefeEmpfangene(VomAdmin(6, zeitpunkt: T0), null).Wert!;

        Assert.Null(vertrauen.PruefeEmpfangene(VomAdmin(6, zeitpunkt: T0.AddSeconds(1), admin: anderer), bekannt).Grund);
        Assert.Equal(Ablehnungsgrund.Veraltet, vertrauen.PruefeEmpfangene(VomAdmin(6, zeitpunkt: T0.AddSeconds(-1), admin: anderer), bekannt).Grund);

        var gleichZeit = vertrauen.PruefeEmpfangene(VomAdmin(6, zeitpunkt: T0, admin: anderer), bekannt);
        Assert.Equal(anderer.Id.CompareTo(_admin.Id) > 0, gleichZeit.Gueltig);
    }

    [Fact]
    public void EpocheDerKonfigurationDarfNichtHoeherSeinAlsDieDerVertrauensliste()
    {
        var vertrauen = Vertrauen(_kunde.Liste(epoche: 2));

        Assert.Equal(Ablehnungsgrund.EpocheZuHoch, vertrauen.PruefeEmpfangene(VomAdmin(3, epoche: 3), null).Grund);
        var bekannt = vertrauen.PruefeEmpfangene(VomAdmin(500, epoche: 1), null).Wert!;
        // Eine neue Epoche überholt auch einen extrem hochgezählten Stand eines inzwischen gesperrten Admins.
        Assert.Null(vertrauen.PruefeEmpfangene(VomAdmin(2, epoche: 2), bekannt).Grund);
    }

    [Fact]
    public void GesperrterAdmin_WirdBeimEmpfangAbgelehnt_DieGespeicherteBleibtInBetrieb_UndWirdNichtWeitergegeben()
    {
        var gueltig = Vertrauen();
        gueltig.Speichere(gueltig.PruefeEmpfangene(VomAdmin(5), null).Wert!);
        var liste = _kunde.Liste(nummer: 2, epoche: 2, ausweise: [_admin.Fingerabdruck]);
        var nachSperre = Vertrauen(liste);

        Assert.Equal(Ablehnungsgrund.AusweisGesperrt, nachSperre.PruefeEmpfangene(VomAdmin(6, epoche: 2), null).Grund);

        var gespeichert = nachSperre.LadeGespeicherte()!;
        Assert.True(gespeichert.Gueltig);
        Assert.True(gespeichert.Wert!.UnterzeichnerGesperrt);
        Assert.Equal(5, gespeichert.Wert.Konfiguration.ConfigVersion);
    }

    [Fact]
    public void VeraenderteDateiAufDerPlatte_GiltNicht()
    {
        var vertrauen = Vertrauen();
        vertrauen.Speichere(vertrauen.PruefeEmpfangene(VomAdmin(5, fuelle: c => c.UpdateRollout.ApprovedVersion = "1.0.0"), null).Wert!);
        var bytes = File.ReadAllBytes(AppPaths.SignedConfigFilePath);
        bytes[bytes.AsSpan().IndexOf("1.0.0"u8)] = (byte)'9';
        File.WriteAllBytes(AppPaths.SignedConfigFilePath, bytes);

        Assert.Equal(Ablehnungsgrund.SignaturUngueltig, Vertrauen().LadeGespeicherte()!.Grund);
    }

    [Fact]
    public void Signiere_ErzeugtEineKonfiguration_DieAndereGeraeteAnnehmen()
    {
        var signiert = Vertrauen().Signiere(new SharedConfig { ConfigVersion = 12 }, T0, bekannt: null);

        var empfaenger = Vertrauen(admin: _kunde.Geraet(Role.Admin));
        Assert.Null(empfaenger.PruefeEmpfangene(signiert.Umschlag, null).Grund);
    }

    [Fact]
    public void Signiere_MitEinemUserAusweisAlsAdminAusweis_Scheitert()
    {
        var vertrauen = new KonfigurationsVertrauen(_kunde.Liste(), new Ablage(_user, _user), _ => _user.Ausweis);

        Assert.Throws<CryptographicException>(() => vertrauen.Signiere(new SharedConfig { ConfigVersion = 1 }, T0, null));
    }

    [Fact]
    public void Signiere_OhneAdminAusweis_NenntDenLoesungsweg()
    {
        var vertrauen = new KonfigurationsVertrauen(_kunde.Liste(), new Ablage(_admin, _user), zweck => zweck == Schluesselzweck.Admin ? null : _user.Ausweis);

        var fehler = Assert.Throws<CryptographicException>(() => vertrauen.Signiere(new SharedConfig { ConfigVersion = 1 }, T0, null));
        Assert.Contains("Reparatur", fehler.Message);
    }

    [Fact]
    public void Signiere_VerlangtEinenHoeherenZaehlerAlsDieBekannteKonfiguration()
    {
        var vertrauen = Vertrauen();
        var bekannt = vertrauen.Signiere(new SharedConfig { ConfigVersion = 5 }, T0, null);

        Assert.Throws<CryptographicException>(() => vertrauen.Signiere(new SharedConfig { ConfigVersion = 5 }, T0, bekannt));
        Assert.Equal(6, vertrauen.Signiere(new SharedConfig { ConfigVersion = 6 }, T0, bekannt).Stand.Zaehler);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"formatversion\":1,\"zeitpunkt\":\"2026-12-01T08:00:00+00:00\",\"epoche\":1}")]
    [InlineData("{\"formatversion\":1,\"zeitpunkt\":\"2026-12-01T08:00:00+00:00\",\"epoche\":0,\"konfiguration\":{\"configVersion\":1}}")]
    [InlineData("{\"formatversion\":1,\"zeitpunkt\":\"2026-12-01T08:00:00+00:00\",\"epoche\":1,\"konfiguration\":{\"configVersion\":0}}")]
    [InlineData("{\"formatversion\":2,\"zeitpunkt\":\"2026-12-01T08:00:00+00:00\",\"epoche\":1,\"konfiguration\":{\"configVersion\":1}}")]
    [InlineData("{\"formatversion\":1,\"zeitpunkt\":\"2026-12-01T08:00:00+00:00\",\"epoche\":1,\"konfiguration\":{\"configVersion\":1},\"pflicht\":[\"neu\"]}")]
    [InlineData("{\"formatversion\":1,\"zeitpunkt\":\"2026-12-01T08:00:00+00:00\",\"epoche\":1,\"konfiguration\":{\"configVersion\":1,\"deviceDirectory\":{\"00000000-0000-0000-0000-000000000001\":\"zz\"}}}")]
    [InlineData("kein json")]
    public void UngueltigerInhalt_WirdAuchMitGueltigerSignaturAbgelehnt(string inhalt)
    {
        var umschlag = _kunde.Signiere(UmschlagArt.Konfiguration, _admin, inhalt);

        Assert.False(Vertrauen().PruefeEmpfangene(umschlag, null).Gueltig);
    }

    [Fact]
    public void UnbekannteZusaetzlicheAngaben_WerdenIgnoriert()
    {
        var inhalt = Inhalt(3).Replace("{\"formatversion\"", "{\"spaeter\":1,\"formatversion\"", StringComparison.Ordinal);

        Assert.Null(Vertrauen().PruefeEmpfangene(_kunde.Signiere(UmschlagArt.Konfiguration, _admin, inhalt), null).Grund);
    }

    [Fact]
    public void GrosseKonfiguration_BleibtImUmschlagUnterEinerMiB_UndWirdAngenommen()
    {
        var umschlag = VomAdmin(2, fuelle: c =>
        {
            for (var i = 0; i < 2000; i++)
            {
                c.DeviceGroups.Add(new DeviceGroup { Id = Guid.NewGuid(), Name = new string('x', 100) });
            }
        });

        Assert.True(umschlag.Length > 200_000);
        Assert.Null(Vertrauen().PruefeEmpfangene(umschlag, null).Grund);
    }

    [Fact]
    public void AlteForm_EnthaeltWederVerzeichnisNochStatus_UndPasstFuer0461InAchtKiB()
    {
        var konfiguration = new SharedConfig { ConfigVersion = 4 };
        GeraeteDaten.Bestaetige(konfiguration, Guid.NewGuid(), _user.Fingerabdruck);
        GeraeteDaten.SetzeOverride(konfiguration, Guid.NewGuid(), LicenseOverride.ForceDisabled, T0);

        var alt = konfiguration.ToLegacyForm();

        Assert.Empty(alt.DeviceDirectory);
        Assert.Empty(alt.DeviceStatus);
        Assert.Equal(4, alt.ConfigVersion);
        Assert.True(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(alt).Length < 8 * 1024);
    }

    // --- SharedConfigStore: Prüfung beim Laden von der Platte ---

    [Fact]
    public void OhneKundenwurzel_GiltDieUnsignierteKonfiguration_WieBisher()
    {
        using var _ = KonfigurationsVertrauen.UseForTests(null);
        var speicher = new SharedConfigStore();
        speicher.Save(new SharedConfig { ConfigVersion = 3 });

        Assert.Equal(3, speicher.LoadOrCreate().ConfigVersion);
        Assert.Null(speicher.LadeSigniert());
    }

    [Fact]
    public void MitKundenwurzel_GiltDieVorhandeneKonfiguration_BisDieErsteSignierteEintrifft_DanachNieWieder()
    {
        var vertrauen = Vertrauen();
        using var _ = KonfigurationsVertrauen.UseForTests(vertrauen);
        JsonFileStore.Save(AppPaths.SharedConfigFilePath, new SharedConfig { ConfigVersion = 3 });
        var speicher = new SharedConfigStore();

        Assert.Equal(3, speicher.LoadOrCreate().ConfigVersion);
        Assert.True(Networking.ConfigSyncService.ErsteSignaturAusstehend);

        speicher.Speichere(vertrauen.PruefeEmpfangene(VomAdmin(8), null).Wert!);
        Assert.Equal(8, speicher.LoadOrCreate().ConfigVersion);

        // Ein lokaler Nutzer legt wieder eine unsignierte Datei hin: sie gilt nicht.
        JsonFileStore.Save(AppPaths.SharedConfigFilePath, new SharedConfig { ConfigVersion = 99 });
        Assert.Equal(8, speicher.LoadOrCreate().ConfigVersion);
    }

    [Fact]
    public void MitKundenwurzel_FaelltEineUngueltigeSignierteDatei_NieAufDieUnsignierteZurueck()
    {
        using var _ = KonfigurationsVertrauen.UseForTests(Vertrauen());
        JsonFileStore.Save(AppPaths.SharedConfigFilePath, new SharedConfig { ConfigVersion = 50 });
        File.WriteAllBytes(AppPaths.SignedConfigFilePath, [1, 2, 3]);

        var speicher = new SharedConfigStore();

        Assert.Equal(0, speicher.LoadOrCreate().ConfigVersion);
        Assert.Null(speicher.LadeSigniert());
    }

    [Fact]
    public void UnlesbareVertrauensdaten_SperrenDasGeraet_StattAufDenAltenStandZurueckzufallen()
    {
        var gesperrt = new KonfigurationsVertrauen();
        using var _ = KonfigurationsVertrauen.UseForTests(gesperrt);
        JsonFileStore.Save(AppPaths.SharedConfigFilePath, new SharedConfig { ConfigVersion = 50 });

        Assert.True(gesperrt.Gesperrt);
        Assert.Equal(Ablehnungsgrund.Gestoppt, gesperrt.PruefeEmpfangene(VomAdmin(5), null).Grund);
        Assert.Equal(Ablehnungsgrund.Gestoppt, gesperrt.LadeGespeicherte()!.Grund);
        Assert.Throws<CryptographicException>(() => gesperrt.Signiere(new SharedConfig { ConfigVersion = 1 }, T0, null));
        Assert.Equal(0, new SharedConfigStore().LoadOrCreate().ConfigVersion);
        Assert.Throws<InvalidOperationException>(() => new SharedConfigStore().Save(new SharedConfig { ConfigVersion = 1 }));
        // Gegenprobe: mit gültigen Vertrauensdaten wird dieselbe Konfiguration angenommen.
        Assert.Null(Vertrauen().PruefeEmpfangene(VomAdmin(5), null).Grund);
    }

    [Theory]
    [InlineData("pflicht")]
    [InlineData("konfiguration")]
    [InlineData("konfiguration.deviceDirectory")]
    [InlineData("konfiguration.deviceStatus")]
    [InlineData("konfiguration.alarmProfiles")]
    public void SignierterInhaltMitNull_WirdAbgelehnt_StattAbzustuerzen(string pfad)
    {
        var knoten = System.Text.Json.Nodes.JsonNode.Parse(Inhalt(3))!.AsObject();
        var teile = pfad.Split('.');
        var ziel = teile.Length == 1 ? knoten : knoten[teile[0]]!.AsObject();
        ziel[teile[^1]] = null;
        var umschlag = _kunde.Signiere(UmschlagArt.Konfiguration, _admin, knoten.ToJsonString());

        var ergebnis = Vertrauen().PruefeEmpfangene(umschlag, null);

        Assert.False(ergebnis.Gueltig);
    }

    [Fact]
    public void MitKundenwurzel_VerweigertSpeichernOhneSignatur()
    {
        using var _ = KonfigurationsVertrauen.UseForTests(Vertrauen());

        Assert.Throws<InvalidOperationException>(() => new SharedConfigStore().Save(new SharedConfig { ConfigVersion = 1 }));
    }

    [Fact]
    public void GeladeneKonfiguration_IstEineKopie_DieAufruferVeraendernDuerfen()
    {
        var vertrauen = Vertrauen();
        using var _ = KonfigurationsVertrauen.UseForTests(vertrauen);
        var speicher = new SharedConfigStore();
        speicher.Speichere(vertrauen.PruefeEmpfangene(VomAdmin(2), null).Wert!);

        speicher.LoadOrCreate().DeviceGroups.Clear();

        Assert.NotEmpty(speicher.LoadOrCreate().DeviceGroups);
    }

    // --- Gerätestatus ---

    [Fact]
    public void Status_WirdInDieGeraeteListeUebernommen_Aeltere_UeberschreibenNeuere_NieAber()
    {
        var geraet = Guid.NewGuid();
        var liste = new List<DeviceEntry> { new() { DeviceId = geraet, LicenseOverride = LicenseOverride.ForceEnabled, LicenseOverrideSetAtUtc = T0.AddHours(1) } };
        var status = new Dictionary<Guid, DeviceStatus>
        {
            [geraet] = new() { LicenseOverride = LicenseOverride.ForceDisabled, LicenseOverrideSetAtUtc = T0, Removed = true, RemovedSetAtUtc = T0 },
        };

        var geaendert = GeraeteStatusUebernahme.Anwenden(status, liste, [], Guid.NewGuid(), out _, out _);

        Assert.True(geaendert);
        Assert.Equal(LicenseOverride.ForceEnabled, liste[0].LicenseOverride); // lokal neuer
        Assert.True(liste[0].Removed);

        status[geraet].LicenseOverrideSetAtUtc = T0.AddHours(2);
        GeraeteStatusUebernahme.Anwenden(status, liste, [], Guid.NewGuid(), out _, out _);
        Assert.Equal(LicenseOverride.ForceDisabled, liste[0].LicenseOverride);
    }

    [Fact]
    public void Status_FuerDasEigeneGeraet_WirdGemeldet_NichtInDieListeGeschrieben()
    {
        var ich = Guid.NewGuid();
        var status = new Dictionary<Guid, DeviceStatus>
        {
            [ich] = new() { LicenseOverride = LicenseOverride.ForceDisabled, LicenseOverrideSetAtUtc = T0, Removed = true, RemovedSetAtUtc = T0.AddMinutes(1) },
        };
        var liste = new List<DeviceEntry>();

        GeraeteStatusUebernahme.Anwenden(status, liste, [], ich, out var eigenerOverride, out var eigenesRemoved);

        Assert.Equal(LicenseOverride.ForceDisabled, eigenerOverride!.Override);
        Assert.True(eigenesRemoved!.Removed);
        Assert.Empty(liste);
    }

    [Fact]
    public void EndgueltigGeloeschtesGeraet_VerschwindetUndKommtNichtWieder()
    {
        var geraet = Guid.NewGuid();
        var liste = new List<DeviceEntry> { new() { DeviceId = geraet, IpAddress = "10.0.0.5" } };
        var geloescht = new List<RemovedDeviceEntry>();
        var status = new Dictionary<Guid, DeviceStatus> { [geraet] = new() { DeletedAtUtc = T0 } };

        Assert.True(GeraeteStatusUebernahme.Anwenden(status, liste, geloescht, Guid.NewGuid(), out _, out _));

        Assert.Empty(liste);
        Assert.True(RemovedDeviceStore.Contains(geloescht, geraet));
        Assert.False(GeraeteStatusUebernahme.Anwenden(status, liste, geloescht, Guid.NewGuid(), out _, out _));
    }

    [Fact]
    public void GeraeteDaten_AendernNurDieKopie_UndLoeschenEntferntDieBestaetigung()
    {
        var geraet = Guid.NewGuid();
        var konfiguration = new SharedConfig { ConfigVersion = 1 };

        GeraeteDaten.Bestaetige(konfiguration, geraet, _user.Fingerabdruck);
        Assert.True(GeraeteDaten.IstBestaetigt(konfiguration, geraet));

        GeraeteDaten.Loesche(konfiguration, geraet, T0);
        Assert.False(GeraeteDaten.IstBestaetigt(konfiguration, geraet));
        Assert.Equal(T0, konfiguration.DeviceStatus[geraet].DeletedAtUtc);
    }

    // --- Abmeldung bei der Deinstallation ---

    private Geraeteverzeichnis VerzeichnisMit(params TestGeraet[] bestaetigt)
    {
        var umschlag = Vertrauen().PruefeEmpfangene(VomAdmin(20, fuelle: c =>
        {
            foreach (var geraet in bestaetigt)
            {
                GeraeteDaten.Bestaetige(c, geraet.Id, geraet.Fingerabdruck);
            }
        }), null);
        Assert.Null(umschlag.Grund);
        return umschlag.Wert!.Verzeichnis;
    }

    [Fact]
    public void Abmeldung_EinesBestaetigtenGeraets_Wirkt_DieEinesUnbestaetigtenNicht()
    {
        var vertrauen = Vertrauen();
        var abmeldung = vertrauen.SigniereAbmeldung(_user.Id, T0);

        var bestaetigt = vertrauen.PruefeAbmeldung(abmeldung, VerzeichnisMit(_user));
        Assert.Null(bestaetigt.Grund);
        Assert.Equal(_user.Id, bestaetigt.Wert!.GeraeteId);

        Assert.Equal(Ablehnungsgrund.AusweisUngueltig, vertrauen.PruefeAbmeldung(abmeldung, VerzeichnisMit()).Grund);
        Assert.Equal(Ablehnungsgrund.AusweisUngueltig, vertrauen.PruefeAbmeldung(abmeldung, null).Grund);
    }

    [Fact]
    public void Abmeldung_FuerEinAnderesGeraet_WirdAbgelehnt_AuchWennDerAbsenderBestaetigtIst()
    {
        var andere = _kunde.Geraet(Role.User);
        var verzeichnis = VerzeichnisMit(_user, andere);
        var inhalt = Encoding.UTF8.GetString(AbmeldungInhalt.Schreibe(new AbmeldungInhalt { GeraeteId = andere.Id, Zeitpunkt = T0 }));
        var gefaelscht = _kunde.SigniereRoh(UmschlagArt.Abmeldung, _user.Schluessel, _user.Ausweis, inhalt);

        Assert.Equal(Ablehnungsgrund.InhaltUngueltig, Vertrauen().PruefeAbmeldung(gefaelscht, verzeichnis).Grund);
    }

    [Fact]
    public void Abmeldung_MitDemAdminAusweis_UndMitFalscherArt_WirdAbgelehnt()
    {
        var vertrauen = Vertrauen();
        var verzeichnis = VerzeichnisMit(_user);
        var inhalt = Encoding.UTF8.GetString(AbmeldungInhalt.Schreibe(new AbmeldungInhalt { GeraeteId = _user.Id, Zeitpunkt = T0 }));

        var vomAdmin = _kunde.SigniereRoh(UmschlagArt.Abmeldung, _admin.Schluessel, _admin.Ausweis, inhalt);
        Assert.Equal(Ablehnungsgrund.FalscheRolle, vertrauen.PruefeAbmeldung(vomAdmin, verzeichnis).Grund);

        var alsKonfiguration = _kunde.SigniereRoh(UmschlagArt.Konfiguration, _user.Schluessel, _user.Ausweis, inhalt);
        Assert.Equal(Ablehnungsgrund.FalscheArt, vertrauen.PruefeAbmeldung(alsKonfiguration, verzeichnis).Grund);
    }

    [Fact]
    public void Abmeldung_KannNichtAlsKonfigurationGelten()
    {
        var abmeldung = Vertrauen().SigniereAbmeldung(_user.Id, T0);

        Assert.Equal(Ablehnungsgrund.FalscheArt, Vertrauen().PruefeEmpfangene(abmeldung, null).Grund);
    }

    [Fact]
    public void FremderAusweis_WirdNurGeprueftAngenommen_UndNurFuerDieGeraeteId()
    {
        var vertrauen = Vertrauen();

        var geprueft = vertrauen.PruefeFremdenAusweis(_user.Ausweis);
        Assert.Equal(_user.Id, geprueft!.Value.GeraeteId);
        Assert.Equal(_user.Fingerabdruck, geprueft.Value.Fingerabdruck);

        // Admin-Ausweise kommen nie ins Geräteverzeichnis.
        Assert.Null(vertrauen.PruefeFremdenAusweis(_admin.Ausweis));
        Assert.Null(Vertrauen(_kunde.Liste(nummer: 2, epoche: 2, ausweise: [_user.Fingerabdruck])).PruefeFremdenAusweis(_user.Ausweis));
    }

    private sealed class Ablage(TestGeraet admin, TestGeraet geraet) : ISchluesselablage
    {
        public ECDsa Oeffne(Schluesselzweck zweck) => (zweck == Schluesselzweck.Admin ? admin : geraet).Oeffne(zweck);
    }
}
