using System.Text;
using HaelpMi.Core.Konfiguration;
using HaelpMi.Core.Models;
using HaelpMi.Core.Vertrauen;
using Xunit;

namespace HaelpMi.Core.Tests;

/// <summary>#343: Zulassen, Sperren, Wieder-Zulassen und „Neues Gerät zulassen“ stehen mit Wer, Wann, Gerät und Prüfnummer im Protokoll.</summary>
public sealed class GeraeteProtokollTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 1, 8, 0, 0, TimeSpan.Zero);
    private static readonly Guid Admin = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid Geraet = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private static Fingerabdruck Fp(char zeichen)
    {
        Assert.True(Fingerabdruck.TryParse(new string(zeichen, 64), out var fp));
        return fp;
    }

    private static GeraeteZulassungAnfrage Anfrage(
        DeviceApprovalAction aktion, char fp = 'a', bool neuBestaetigt = false, Guid? geraet = null, string name = "PC-0107") =>
        new(aktion, geraet ?? Geraet, name, Fp(fp), neuBestaetigt, Admin, "ADMIN-PC", "a.leiter");

    private static GeraeteZulassungAnfrage Loeschen(Guid? geraet = null) =>
        new(DeviceApprovalAction.Delete, geraet ?? Geraet, "PC-0107", default, false, Admin, "ADMIN-PC", "a.leiter");

    private static SharedConfig Neu() => new() { ConfigVersion = 1 };

    private static SharedConfig Wende(SharedConfig c, GeraeteZulassungAnfrage a, int minute = 0) =>
        GeraeteZulassung.Anwenden(c, a, T0.AddMinutes(minute));

    // --- Inhalt der Einträge ---

    [Fact]
    public void Zulassen_TraegtDasGeraetEin_UndProtokolliertWerWannWasUndPruefnummer()
    {
        var c = Wende(Neu(), Anfrage(DeviceApprovalAction.Approve, 'a'));

        Assert.Equal(new string('a', 64), c.DeviceDirectory[Geraet]);
        var e = Assert.Single(c.DeviceApprovalLog.Entries);
        Assert.Equal(1, e.Sequence);
        Assert.Equal(T0, e.AtUtc);
        Assert.Equal(DeviceApprovalAction.Approve, e.Action);
        Assert.Equal(Geraet, e.DeviceId);
        Assert.Equal("PC-0107", e.DeviceName);
        Assert.Equal(new string('a', 64), e.Fingerprint);
        Assert.Null(e.PreviousFingerprint);
        Assert.False(e.NewDeviceConfirmed);
        Assert.Equal(Admin, e.ActorDeviceId);
        Assert.Equal("ADMIN-PC", e.ActorDeviceName);
        Assert.Equal("a.leiter", e.ActorUser);
        Assert.True(GeraeteProtokoll.IstUnversehrt(c.DeviceApprovalLog));
    }

    [Fact]
    public void Sperren_EntferntDieZulassung_MerktDieSperre_UndProtokolliert()
    {
        var c = Wende(Wende(Neu(), Anfrage(DeviceApprovalAction.Approve)), Anfrage(DeviceApprovalAction.Block), 5);

        Assert.False(GeraeteDaten.IstBestaetigt(c, Geraet));
        Assert.True(c.DeviceStatus[Geraet].Blocked);
        Assert.Equal(new string('a', 64), c.DeviceStatus[Geraet].BlockedFingerprint);
        Assert.Equal([DeviceApprovalAction.Approve, DeviceApprovalAction.Block], c.DeviceApprovalLog.Entries.Select(e => e.Action));
        Assert.Equal(T0.AddMinutes(5), c.DeviceApprovalLog.Entries[1].AtUtc);
        Assert.True(GeraeteProtokoll.IstUnversehrt(c.DeviceApprovalLog));
    }

    [Fact]
    public void Sperren_BeiGeaendertemSchluessel_ProtokolliertBeidePruefnummern()
    {
        var c = Wende(Neu(), Anfrage(DeviceApprovalAction.Approve, 'a'));
        c = Wende(c, Anfrage(DeviceApprovalAction.Block, 'b'));

        var e = c.DeviceApprovalLog.Entries[1];
        Assert.Equal(new string('b', 64), e.Fingerprint);
        Assert.Equal(new string('a', 64), e.PreviousFingerprint);
    }

    [Fact]
    public void WiederZulassen_MitGleichemSchluessel_BrauchtKeineExtraBestaetigung()
    {
        var c = Wende(Wende(Neu(), Anfrage(DeviceApprovalAction.Approve)), Anfrage(DeviceApprovalAction.Block));

        c = Wende(c, Anfrage(DeviceApprovalAction.Unblock));

        Assert.False(c.DeviceStatus[Geraet].Blocked);
        Assert.Null(c.DeviceStatus[Geraet].BlockedFingerprint);
        Assert.True(GeraeteDaten.IstBestaetigt(c, Geraet));
        var e = c.DeviceApprovalLog.Entries[^1];
        Assert.Equal(DeviceApprovalAction.Unblock, e.Action);
        Assert.Null(e.PreviousFingerprint);
        Assert.False(e.NewDeviceConfirmed);
    }

    [Fact]
    public void WiederZulassen_MitGeaendertemSchluessel_VerlangtDieBestaetigung_NeuAufgesetzt()
    {
        var gesperrt = Wende(Wende(Neu(), Anfrage(DeviceApprovalAction.Approve, 'a')), Anfrage(DeviceApprovalAction.Block, 'a'));
        var eintraegeVorher = gesperrt.DeviceApprovalLog.Entries.Count;

        var ohne = Assert.Throws<GeraeteZulassungException>(() => Wende(gesperrt, Anfrage(DeviceApprovalAction.Unblock, 'b')));
        Assert.Contains("neu aufgesetzt", ohne.Message);
        // Die Ablehnung ändert nichts: weder Sperre noch Verzeichnis noch Protokoll.
        Assert.True(gesperrt.DeviceStatus[Geraet].Blocked);
        Assert.False(GeraeteDaten.IstBestaetigt(gesperrt, Geraet));
        Assert.Equal(eintraegeVorher, gesperrt.DeviceApprovalLog.Entries.Count);

        // Gegenprobe: mit Bestätigung gelingt es und beide Prüfnummern stehen im Protokoll.
        var mit = Wende(gesperrt, Anfrage(DeviceApprovalAction.Unblock, 'b', neuBestaetigt: true));
        var e = mit.DeviceApprovalLog.Entries[^1];
        Assert.True(e.NewDeviceConfirmed);
        Assert.Equal(new string('b', 64), e.Fingerprint);
        Assert.Equal(new string('a', 64), e.PreviousFingerprint);
        Assert.Equal(new string('b', 64), mit.DeviceDirectory[Geraet]);
    }

    [Fact]
    public void NeuesGeraetZulassen_ErsetztDenSchluessel_NurMitBestaetigung_UndProtokolliertBeide()
    {
        var zugelassen = Wende(Neu(), Anfrage(DeviceApprovalAction.Approve, 'a'));

        var ohne = Assert.Throws<GeraeteZulassungException>(() => Wende(zugelassen, Anfrage(DeviceApprovalAction.ApproveNewKey, 'b')));
        Assert.Contains("neu aufgesetzt", ohne.Message);
        Assert.Equal(new string('a', 64), zugelassen.DeviceDirectory[Geraet]);
        Assert.Single(zugelassen.DeviceApprovalLog.Entries);

        var mit = Wende(zugelassen, Anfrage(DeviceApprovalAction.ApproveNewKey, 'b', neuBestaetigt: true));
        Assert.Equal(new string('b', 64), mit.DeviceDirectory[Geraet]);
        var e = mit.DeviceApprovalLog.Entries[^1];
        Assert.Equal(DeviceApprovalAction.ApproveNewKey, e.Action);
        Assert.True(e.NewDeviceConfirmed);
        Assert.Equal(new string('a', 64), e.PreviousFingerprint);
        Assert.Equal(new string('b', 64), e.Fingerprint);
    }

    // --- Ablehnung unzulässiger Anfragen ---

    [Theory]
    [InlineData(DeviceApprovalAction.Approve)]
    [InlineData(DeviceApprovalAction.Block)]
    [InlineData(DeviceApprovalAction.Unblock)]
    [InlineData(DeviceApprovalAction.ApproveNewKey)]
    public void EinPcKannSichNichtSelbstZulassenOderSperren(DeviceApprovalAction aktion)
    {
        var c = Neu();
        var selbst = Anfrage(aktion, neuBestaetigt: aktion == DeviceApprovalAction.ApproveNewKey, geraet: Admin);

        Assert.Throws<GeraeteZulassungException>(() => Wende(c, selbst));
        Assert.Empty(c.DeviceApprovalLog.Entries);
        Assert.Empty(c.DeviceDirectory);
    }

    [Fact]
    public void ZulassenOhneDieRichtigeAktion_WirdAbgelehnt_UndAendertNichts()
    {
        var zugelassen = Wende(Neu(), Anfrage(DeviceApprovalAction.Approve, 'a'));
        var gesperrt = Wende(Wende(Neu(), Anfrage(DeviceApprovalAction.Approve, 'a')), Anfrage(DeviceApprovalAction.Block, 'a'));

        // doppelt zulassen, mit anderem Schlüssel „einfach“ zulassen, Gesperrtes zulassen, Ungesperrtes entsperren, doppelt sperren
        Assert.Throws<GeraeteZulassungException>(() => Wende(zugelassen, Anfrage(DeviceApprovalAction.Approve, 'a')));
        Assert.Throws<GeraeteZulassungException>(() => Wende(zugelassen, Anfrage(DeviceApprovalAction.Approve, 'b')));
        Assert.Throws<GeraeteZulassungException>(() => Wende(gesperrt, Anfrage(DeviceApprovalAction.Approve, 'a')));
        Assert.Throws<GeraeteZulassungException>(() => Wende(gesperrt, Anfrage(DeviceApprovalAction.ApproveNewKey, 'b', neuBestaetigt: true)));
        Assert.Throws<GeraeteZulassungException>(() => Wende(gesperrt, Anfrage(DeviceApprovalAction.Block, 'a')));
        Assert.Throws<GeraeteZulassungException>(() => Wende(zugelassen, Anfrage(DeviceApprovalAction.Unblock, 'a')));
        Assert.Throws<GeraeteZulassungException>(() => Wende(Neu(), Anfrage(DeviceApprovalAction.ApproveNewKey, 'b', neuBestaetigt: true)));

        Assert.Single(zugelassen.DeviceApprovalLog.Entries);
        Assert.Equal(2, gesperrt.DeviceApprovalLog.Entries.Count);
    }

    [Fact]
    public void BestaetigungNeuAufgesetzt_GiltNurBeiGeaendertemSchluessel()
    {
        Assert.Throws<GeraeteZulassungException>(() => Wende(Neu(), Anfrage(DeviceApprovalAction.Approve, neuBestaetigt: true)));
        Assert.Throws<GeraeteZulassungException>(() => Wende(Neu(), Anfrage(DeviceApprovalAction.Block, neuBestaetigt: true)));
    }

    [Fact]
    public void UnvollstaendigeAnfrage_WirdAbgelehnt()
    {
        var ohneSchluessel = new GeraeteZulassungAnfrage(DeviceApprovalAction.Approve, Geraet, "PC", default, false, Admin, "A", "u");
        var ohneGeraet = Anfrage(DeviceApprovalAction.Approve, geraet: Guid.Empty);

        Assert.Throws<GeraeteZulassungException>(() => Wende(Neu(), ohneSchluessel));
        Assert.Throws<GeraeteZulassungException>(() => Wende(Neu(), ohneGeraet));
    }

    // --- Datensparsamkeit ---

    [Fact]
    public void Namen_WerdenVonSteuerzeichenBefreitUndGekuerzt()
    {
        var lang = new string('x', 200);
        var anfrage = new GeraeteZulassungAnfrage(DeviceApprovalAction.Approve, Geraet, "PC\r\n-0107\t", Fp('a'), false, Admin, lang, "a\0.leiter");

        var e = Wende(Neu(), anfrage).DeviceApprovalLog.Entries.Single();

        Assert.Equal("PC-0107", e.DeviceName);
        Assert.Equal(GeraeteZulassung.MaxNamenslaenge, e.ActorDeviceName.Length);
        Assert.Equal("a.leiter", e.ActorUser);
    }

    [Fact]
    public void EintragEnthaeltKeineRaum_OderPersonendatenDesGeraets()
    {
        var felder = typeof(DeviceApprovalEntry).GetProperties().Select(p => p.Name).ToHashSet();

        Assert.DoesNotContain(felder, f => f.Contains("Room") || f.Contains("Ip") || f.Contains("DeviceUser"));
    }

    // --- Manipulationsschutz ---

    private static SharedConfig MitDreiEintraegen()
    {
        var c = Neu();
        Wende(c, Anfrage(DeviceApprovalAction.Approve, 'a'), 1);
        Wende(c, Anfrage(DeviceApprovalAction.Block, 'a'), 2);
        Wende(c, Anfrage(DeviceApprovalAction.Unblock, 'a'), 3);
        return c;
    }

    private static DeviceApprovalLog Kopie(DeviceApprovalLog log) =>
        System.Text.Json.JsonSerializer.Deserialize<DeviceApprovalLog>(System.Text.Json.JsonSerializer.Serialize(log))!;

    [Fact]
    public void VeraenderterEintrag_BrichtDieKette()
    {
        var log = Kopie(MitDreiEintraegen().DeviceApprovalLog);
        Assert.True(GeraeteProtokoll.IstUnversehrt(log));

        log.Entries[1].ActorUser = "anderer";
        Assert.False(GeraeteProtokoll.IstUnversehrt(log));
    }

    [Fact]
    public void EntfernterEintrag_BrichtDieKette_AuchWennDieUebrigenStimmen()
    {
        var log = Kopie(MitDreiEintraegen().DeviceApprovalLog);

        log.Entries.RemoveAt(1);

        Assert.False(GeraeteProtokoll.IstUnversehrt(log));
    }

    [Fact]
    public void NeuBerechneterHashEinesVeraendertenEintrags_BrichtDenNachfolger()
    {
        var log = Kopie(MitDreiEintraegen().DeviceApprovalLog);

        log.Entries[0].DeviceName = "PC-9999";
        log.Entries[0].Hash = GeraeteProtokoll.BerechneHash(log.Entries[0]);

        Assert.False(GeraeteProtokoll.IstUnversehrt(log));
    }

    [Fact]
    public void Fortschreibung_WirdErkannt_VerkuerzenUndUmschreibenNicht()
    {
        var alt = MitDreiEintraegen();
        var neu = Kopie(alt.DeviceApprovalLog);
        GeraeteProtokoll.Haenge(neu, new DeviceApprovalEntry { AtUtc = T0, Action = DeviceApprovalAction.Block, DeviceId = Geraet, DeviceName = "PC", Fingerprint = new string('a', 64) });

        Assert.True(GeraeteProtokoll.SchreibtFort(alt.DeviceApprovalLog, neu));
        Assert.True(GeraeteProtokoll.SchreibtFort(alt.DeviceApprovalLog, Kopie(alt.DeviceApprovalLog)));

        var gekuerzt = Kopie(alt.DeviceApprovalLog);
        gekuerzt.Entries.RemoveAt(2);
        Assert.False(GeraeteProtokoll.SchreibtFort(alt.DeviceApprovalLog, gekuerzt));
        Assert.False(GeraeteProtokoll.SchreibtFort(alt.DeviceApprovalLog, new DeviceApprovalLog()));

        // Ein Eintrag mitten im Protokoll ist ersetzt, die Kette danach neu aufgebaut: in sich stimmig, aber keine Fortschreibung.
        var umgeschrieben = new DeviceApprovalLog();
        foreach (var e in alt.DeviceApprovalLog.Entries)
        {
            GeraeteProtokoll.Haenge(umgeschrieben, new DeviceApprovalEntry
            {
                AtUtc = e.AtUtc, Action = e.Action, DeviceId = e.DeviceId, DeviceName = e.Sequence == 2 ? "PC-9999" : e.DeviceName, Fingerprint = e.Fingerprint,
                PreviousFingerprint = e.PreviousFingerprint, NewDeviceConfirmed = e.NewDeviceConfirmed, ActorDeviceId = e.ActorDeviceId,
                ActorDeviceName = e.ActorDeviceName, ActorUser = e.ActorUser,
            });
        }

        Assert.True(GeraeteProtokoll.IstUnversehrt(umgeschrieben));
        Assert.False(GeraeteProtokoll.SchreibtFort(alt.DeviceApprovalLog, umgeschrieben));
    }

    [Fact]
    public void Kuerzung_BehaeltDieKetteUndNummernLueckenlos()
    {
        var log = new DeviceApprovalLog();
        for (var i = 0; i < GeraeteProtokoll.MaxEintraege + 5; i++)
        {
            GeraeteProtokoll.Haenge(log, new DeviceApprovalEntry
            {
                AtUtc = T0.AddMinutes(i), Action = DeviceApprovalAction.Approve, DeviceId = Geraet, DeviceName = "PC", Fingerprint = new string('a', 64),
            });
        }

        Assert.Equal(GeraeteProtokoll.MaxEintraege, log.Entries.Count);
        Assert.Equal(6, log.Entries[0].Sequence);
        Assert.Equal(GeraeteProtokoll.MaxEintraege + 5, log.Entries[^1].Sequence);
        Assert.NotEmpty(log.AnchorHash);
        Assert.True(GeraeteProtokoll.IstUnversehrt(log));

        // Gegenprobe: ohne den Anker ließe sich der gekürzte Anfang nicht belegen.
        var ohneAnker = Kopie(log);
        ohneAnker.AnchorHash = string.Empty;
        Assert.False(GeraeteProtokoll.IstUnversehrt(ohneAnker));
    }

    // --- Anzeige und Format ---

    [Fact]
    public void Anzeige_ZeigtNeuesteZuerst_MitVollerPruefnummerInViererGruppen()
    {
        var zeilen = GeraeteProtokoll.Anzeige(MitDreiEintraegen());

        Assert.Equal([3L, 2L, 1L], zeilen.Select(z => z.Nummer));
        Assert.Equal(DeviceApprovalAction.Unblock, zeilen[0].Aktion);
        Assert.Equal("ADMIN-PC", zeilen[0].AdminPc);
        Assert.Equal("a.leiter", zeilen[0].Benutzer);
        var gruppen = zeilen[0].Pruefnummer.Split(' ');
        Assert.Equal(16, gruppen.Length);
        Assert.All(gruppen, g => Assert.Equal("aaaa", g));
    }

    [Fact]
    public void ProtokollSteht_ImSignierten_AberNichtImAltFormat()
    {
        var c = MitDreiEintraegen();

        var legacy = System.Text.Json.JsonSerializer.Serialize(c.ToLegacyForm());
        Assert.DoesNotContain(new string('a', 64), legacy);
        Assert.Empty(c.ToLegacyForm().DeviceApprovalLog.Entries);

        var inhalt = KonfigurationsInhalt.Schreibe(new KonfigurationsInhalt
        {
            Formatversion = KonfigurationsInhalt.AktuelleFormatversion,
            Zeitpunkt = T0,
            Epoche = 1,
            Konfiguration = c,
        });
        var gelesen = KonfigurationsInhalt.Lese(inhalt);
        Assert.Null(gelesen.Grund);
        Assert.Equal(3, gelesen.Wert!.Konfiguration.DeviceApprovalLog.Entries.Count);
        Assert.True(GeraeteProtokoll.IstUnversehrt(gelesen.Wert.Konfiguration.DeviceApprovalLog));
    }

    [Fact]
    public void KonfigurationOhneProtokollfeld_AusDerZeitVorDiesemTicket_WirdWeiterGelesen_NullFeldAbgelehnt()
    {
        var ohne = Encoding.UTF8.GetBytes(
            """{"formatversion":1,"zeitpunkt":"2026-12-01T08:00:00+00:00","epoche":1,"konfiguration":{"configVersion":4}}""");
        Assert.Null(KonfigurationsInhalt.Lese(ohne).Grund);

        var nullFeld = Encoding.UTF8.GetBytes(
            """{"formatversion":1,"zeitpunkt":"2026-12-01T08:00:00+00:00","epoche":1,"konfiguration":{"configVersion":4,"deviceApprovalLog":null}}""");
        Assert.Equal(Ablehnungsgrund.InhaltUngueltig, KonfigurationsInhalt.Lese(nullFeld).Grund);
    }

    [Fact]
    public void KuerzungAnDerFalschenStelle_WirdAlsBeschaedigtErkannt()
    {
        // Nur 3 Einträge, der erste „gekürzt“, mit passendem Anker: so würde ein Admin-PC frühe Einträge verschwinden lassen.
        var voll = Kopie(MitDreiEintraegen().DeviceApprovalLog);
        var gekuerzt = Kopie(voll);
        gekuerzt.AnchorHash = voll.Entries[0].Hash;
        gekuerzt.Entries.RemoveAt(0);

        Assert.False(GeraeteProtokoll.IstUnversehrt(gekuerzt));
        Assert.True(GeraeteProtokoll.IstUnversehrt(voll));
    }

    [Fact]
    public void Namen_OhneUmkehrZeichen_UndOhneZerschnittenesSurrogat()
    {
        Assert.Equal("PCabc", GeraeteZulassung.Bereinige("PC\u202Eabc\u200B"));
        var emoji = new string('x', GeraeteZulassung.MaxNamenslaenge - 1) + "\U0001F600";

        var gekuerzt = GeraeteZulassung.Bereinige(emoji);

        Assert.Equal(GeraeteZulassung.MaxNamenslaenge - 1, gekuerzt.Length);
    }

    // --- Endgültig löschen (#351) ---

    [Fact]
    public void EndgueltigLoeschen_ProtokolliertMitZuletztBekanntemSchluessel_UndEntferntDieZulassung()
    {
        var c = Wende(Neu(), Anfrage(DeviceApprovalAction.Approve, 'a'));

        c = Wende(c, Loeschen(), 4);

        Assert.False(GeraeteDaten.IstBestaetigt(c, Geraet));
        Assert.Equal(T0.AddMinutes(4), c.DeviceStatus[Geraet].DeletedAtUtc);
        var e = c.DeviceApprovalLog.Entries[^1];
        Assert.Equal(DeviceApprovalAction.Delete, e.Action);
        Assert.Equal(Geraet, e.DeviceId);
        Assert.Equal("PC-0107", e.DeviceName);
        Assert.Equal(new string('a', 64), e.Fingerprint);
        Assert.Equal(Admin, e.ActorDeviceId);
        Assert.True(GeraeteProtokoll.IstUnversehrt(c.DeviceApprovalLog));
    }

    [Fact]
    public void EndgueltigLoeschen_EinesNieZugelassenenGeraets_ProtokolliertOhneSchluessel()
    {
        var c = Wende(Neu(), Loeschen());

        var e = Assert.Single(c.DeviceApprovalLog.Entries);
        Assert.Equal(DeviceApprovalAction.Delete, e.Action);
        Assert.Equal(string.Empty, e.Fingerprint);
        Assert.True(GeraeteProtokoll.IstUnversehrt(c.DeviceApprovalLog));
    }

    [Theory]
    [InlineData(DeviceApprovalAction.Approve)]
    [InlineData(DeviceApprovalAction.ApproveNewKey)]
    [InlineData(DeviceApprovalAction.Block)]
    [InlineData(DeviceApprovalAction.Unblock)]
    [InlineData(DeviceApprovalAction.Delete)]
    public void NachEndgueltigemLoeschen_IstKeineAktionMehrMoeglich_UndDasProtokollWaechstNicht(DeviceApprovalAction aktion)
    {
        var c = Wende(Wende(Neu(), Anfrage(DeviceApprovalAction.Approve, 'a')), Loeschen(), 1);
        var eintraege = c.DeviceApprovalLog.Entries.Count;

        var anfrage = aktion == DeviceApprovalAction.Delete ? Loeschen() : Anfrage(aktion, 'b', neuBestaetigt: aktion is DeviceApprovalAction.ApproveNewKey);
        Assert.Throws<GeraeteZulassungException>(() => Wende(c, anfrage, 2));

        Assert.Equal(eintraege, c.DeviceApprovalLog.Entries.Count);
        Assert.False(GeraeteDaten.IstBestaetigt(c, Geraet));
    }

    // --- Umgehung ---

    [Fact]
    public void VerzeichnisOderSperreOhneProtokolleintrag_WirdAbgelehnt_MitProtokolleintragNicht()
    {
        var vorher = Wende(Neu(), Anfrage(DeviceApprovalAction.Approve, 'a'));
        SharedConfig Kopie() => System.Text.Json.JsonSerializer.Deserialize<SharedConfig>(System.Text.Json.JsonSerializer.Serialize(vorher))!;

        var zugelassen = Kopie();
        zugelassen.DeviceDirectory[Guid.NewGuid()] = new string('c', 64);
        Assert.Throws<GeraeteZulassungException>(() => GeraeteZulassung.PruefeProtokollpflicht(vorher, zugelassen));

        var anderer = Kopie();
        anderer.DeviceDirectory[Geraet] = new string('c', 64);
        Assert.Throws<GeraeteZulassungException>(() => GeraeteZulassung.PruefeProtokollpflicht(vorher, anderer));

        var gesperrt = Kopie();
        gesperrt.DeviceStatus[Geraet] = new DeviceStatus { Blocked = true };
        Assert.Throws<GeraeteZulassungException>(() => GeraeteZulassung.PruefeProtokollpflicht(vorher, gesperrt));

        var entfernt = Kopie();
        entfernt.DeviceDirectory.Remove(Geraet);
        Assert.Throws<GeraeteZulassungException>(() => GeraeteZulassung.PruefeProtokollpflicht(vorher, entfernt));

        // Endgültig löschen ohne Eintrag ist keine Ausnahme mehr (#351).
        Assert.Throws<GeraeteZulassungException>(() => GeraeteZulassung.PruefeProtokollpflicht(vorher, GeraeteDaten.Loesche(Kopie(), Geraet, T0)));

        // Gegenproben: der vorgesehene Weg, das protokollierte Löschen und unbeteiligte Änderungen gehen durch.
        GeraeteZulassung.PruefeProtokollpflicht(vorher, Wende(Kopie(), Anfrage(DeviceApprovalAction.Block), 9));
        GeraeteZulassung.PruefeProtokollpflicht(vorher, Wende(Kopie(), Loeschen(), 9));
        var anderes = Kopie();
        anderes.AlarmProfiles.Add(new AlarmProfile { Id = Guid.NewGuid(), Name = "Notfall" });
        GeraeteZulassung.PruefeProtokollpflicht(vorher, anderes);
    }
}
