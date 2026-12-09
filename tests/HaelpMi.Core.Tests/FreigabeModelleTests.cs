using HaelpMi.Core.Konfiguration;
using HaelpMi.Core.Models;
using HaelpMi.Core.Vertrauen;
using Xunit;

namespace HaelpMi.Core.Tests;

/// <summary>#321: Logik hinter den Fenstern „Zulassen“, „Sperren“ und „Erstbestätigung“ (Mockup Abschnitte 1 bis 5).</summary>
public sealed class FreigabeModelleTests
{
    private static readonly DateTimeOffset Jetzt = new(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);

    private static Fingerabdruck Fp(char c)
    {
        Assert.True(Fingerabdruck.TryParse(new string(c, 64), out var fp));
        return fp;
    }

    private static DeviceEntry Pc(string name = "PC-0922", Role rolle = Role.User, string version = "1.0.0") =>
        new() { DeviceId = Guid.NewGuid(), ComputerName = name, RoomName = "Büro", RoomNumber = "12", User = "m.muster", IpAddress = "192.168.10.42", Role = rolle, ProgramVersion = version, FirstSeenUtc = Jetzt.AddDays(-5), LastSeenUtc = Jetzt };

    private static GeraeteAnzeige Anzeige(string name = "PC-0922") => GeraeteAnzeige.Aus(Pc(name));

    // --- Zustand in der Spalte „Zulassung“ ---

    [Fact]
    public void Zustand_Jeder_Fall_MitGegenprobe()
    {
        var pc = Pc();
        var konfiguration = new SharedConfig();

        Assert.Equal(FreigabeZustand.NochNichtZugelassen, GeraeteFreigabe.Ermittle(konfiguration, pc, Fp('a'), false));

        konfiguration.DeviceDirectory[pc.DeviceId] = Fp('a').ToString();
        Assert.Equal(FreigabeZustand.Zugelassen, GeraeteFreigabe.Ermittle(konfiguration, pc, Fp('a'), false));
        Assert.Equal(FreigabeZustand.Zugelassen, GeraeteFreigabe.Ermittle(konfiguration, pc, null, false));
        Assert.Equal(FreigabeZustand.GeraetVeraendert, GeraeteFreigabe.Ermittle(konfiguration, pc, Fp('b'), false));

        konfiguration.DeviceStatus[pc.DeviceId] = new DeviceStatus { Blocked = true };
        Assert.Equal(FreigabeZustand.Gesperrt, GeraeteFreigabe.Ermittle(konfiguration, pc, Fp('a'), false));
    }

    [Fact]
    public void Zustand_EigenerPcUndAdminPc_SindKeinZulassenFall_EinGeraetMitUserAusweisAbermals()
    {
        var konfiguration = new SharedConfig();
        Assert.Equal(FreigabeZustand.AdminGeraet, GeraeteFreigabe.Ermittle(konfiguration, Pc(rolle: Role.User), null, istEigenerPc: true));

        // Wer sich nur als Admin meldet, gilt nicht als Admin-Gerät; die Rolle ist Selbstauskunft.
        Assert.Equal(FreigabeZustand.NochNichtZugelassen, GeraeteFreigabe.Ermittle(konfiguration, Pc(rolle: Role.Admin), null, false));
        Assert.Equal(FreigabeZustand.NochNichtZugelassen, GeraeteFreigabe.Ermittle(konfiguration, Pc(rolle: Role.Admin), Fp('c'), false));
    }

    [Theory]
    [InlineData(FreigabeZustand.Zugelassen, "zugelassen", "bestätigt", "")]
    [InlineData(FreigabeZustand.NochNichtZugelassen, "noch nicht zugelassen", "noch nicht bestätigt", "PC-0922 zulassen …")]
    [InlineData(FreigabeZustand.GeraetVeraendert, "Gerät hat sich verändert", "Gerät hat sich verändert", "Warnung ansehen")]
    [InlineData(FreigabeZustand.Gesperrt, "gesperrt", "gesperrt", "PC-0922 wieder zulassen …")]
    public void Spalte_HatTextUndScreenreaderNameUndKnopf_NieNurFarbe(FreigabeZustand zustand, string text, string symbolname, string knopf)
    {
        Assert.Equal(text, FreigabeTexte.Anzeigename(zustand));
        Assert.Equal(symbolname, FreigabeTexte.Symbolname(zustand));
        Assert.Equal(knopf, FreigabeTexte.Aktionsknopf(zustand, "PC-0922"));
    }

    // --- Hinweis über der Liste ---

    [Fact]
    public void Hinweis_NenntZuerstDieAuswirkungAufDenAlarm()
    {
        var offen = FreigabeTexte.Hinweis(offen: 2, veraendert: 0)!;
        Assert.False(offen.Achtung);
        Assert.StartsWith("Der Alarm funktioniert auf allen Geräten.", offen.Text);
        Assert.Contains("2 Geräte sind noch nicht zugelassen", offen.Text);
        Assert.Contains("1 Gerät ist noch nicht zugelassen", FreigabeTexte.Hinweis(1, 0)!.Text);

        var achtung = FreigabeTexte.Hinweis(offen: 2, veraendert: 1)!;
        Assert.True(achtung.Achtung);
        Assert.Equal(
            "Achtung: 1 Gerät hat sich verändert. Der Alarm funktioniert dort weiter, bis Sie das Gerät sperren. Im Zweifel: sperren – Sie können es später wieder zulassen.",
            achtung.Text);
        Assert.Contains("2 Geräte haben sich verändert", FreigabeTexte.Hinweis(0, 2)!.Text);
        Assert.Null(FreigabeTexte.Hinweis(0, 0));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(5, true)]
    [InlineData(6, false)]
    public void Sammelzulassung_NurBisFuenfOffeneGeraete(int offen, bool angeboten)
    {
        Assert.Equal(angeboten, GeraeteFreigabe.SammelzulassungAngeboten(offen));
        Assert.Equal(offen > 5 ? "Bei mehr als 5 Geräten bitte einzeln zulassen – so prüfen Sie jedes Gerät." : null, GeraeteFreigabe.SammelHinweis(offen));
    }

    // --- Dialog „PC zulassen“ ---

    [Fact]
    public void Zulassen_IstNurNachJaMoeglich_NieMitNeinNichtSehenOderOhneWahl()
    {
        var dialog = new ZulassenDialog(Anzeige(), Fp('a'));
        Assert.Equal(PruefVergleich.Offen, dialog.Vergleich);
        Assert.False(dialog.ZulassenErlaubt);
        Assert.Null(dialog.VergleichHinweis);
        Assert.NotNull(dialog.ZulassenGrund);

        dialog.Vergleich = PruefVergleich.Nein;
        Assert.False(dialog.ZulassenErlaubt);
        Assert.Equal("Dann entscheiden Sie später. Der PC bekommt bis dahin weiter Einstellungen und Alarme.", dialog.VergleichHinweis);

        dialog.Vergleich = PruefVergleich.NichtSehen;
        Assert.False(dialog.ZulassenErlaubt);
        Assert.NotNull(dialog.VergleichHinweis);

        dialog.Vergleich = PruefVergleich.Ja;
        Assert.True(dialog.ZulassenErlaubt);
        Assert.Null(dialog.ZulassenGrund);

        dialog.Laeuft = true;
        Assert.False(dialog.ZulassenErlaubt);
    }

    [Fact]
    public void Zulassen_TitelUndKnopfNennenDieFolge_UndDieAnfrageIstEinZulassen()
    {
        var dialog = new ZulassenDialog(Anzeige("PC-0922"), Fp('a'));
        Assert.Equal("PC-0922 zulassen", dialog.Titel);
        Assert.Equal("PC-0922 zulassen", dialog.ZulassenKnopf);
        var anfrage = dialog.Anfrage();
        Assert.Equal(DeviceApprovalAction.Approve, anfrage.Aktion);
        Assert.Equal(Fp('a'), anfrage.Fingerabdruck);
        Assert.False(anfrage.NeuesGeraetBestaetigt);
    }

    [Fact]
    public void Zulassen_EineNeueAuswahlLoeschtDenFehler()
    {
        var dialog = new ZulassenDialog(Anzeige(), Fp('a')) { Vergleich = PruefVergleich.Ja, Fehler = "x" };
        dialog.Vergleich = PruefVergleich.Ja;
        Assert.Null(dialog.Fehler);
    }

    // --- Wieder zulassen ---

    [Fact]
    public void WiederZulassen_OhneBekanntenSperrausweis_VerlangtDenHaken()
    {
        var dialog = new WiederZulassenDialog(Anzeige("PC-0311"), Fp('a'), null, Jetzt, "a.leiter");
        dialog.Vergleich = PruefVergleich.Ja;

        Assert.True(dialog.AusweisGeaendert);
        Assert.False(dialog.ZulassenErlaubt);
        dialog.NeuAufgesetztBestaetigt = true;
        Assert.True(dialog.ZulassenErlaubt);
    }

    [Fact]
    public void WiederZulassen_BeiGleichemAusweis_ReichtJa()
    {
        var dialog = new WiederZulassenDialog(Anzeige("PC-0311"), Fp('a'), Fp('a'), Jetzt, "a.leiter");
        Assert.False(dialog.AusweisGeaendert);
        Assert.False(dialog.ZulassenErlaubt);
        dialog.Vergleich = PruefVergleich.Nein;
        Assert.False(dialog.ZulassenErlaubt);
        Assert.Equal("Dann bleibt der PC gesperrt.", dialog.VergleichHinweis);
        dialog.Vergleich = PruefVergleich.Ja;
        Assert.True(dialog.ZulassenErlaubt);
        Assert.Equal("PC-0311 wieder zulassen", dialog.ZulassenKnopf);
        Assert.Equal(DeviceApprovalAction.Unblock, dialog.Anfrage().Aktion);
        Assert.Contains("von a.leiter gesperrt", dialog.Kopfzeile);
    }

    [Fact]
    public void WiederZulassen_BeiGeaendertemAusweis_BrauchtZusaetzlichDenHaken()
    {
        var dialog = new WiederZulassenDialog(Anzeige(), Fp('b'), Fp('a'), Jetzt, null) { Vergleich = PruefVergleich.Ja };
        Assert.True(dialog.AusweisGeaendert);
        Assert.False(dialog.ZulassenErlaubt);

        dialog.NeuAufgesetztBestaetigt = true;
        Assert.True(dialog.ZulassenErlaubt);
        Assert.True(dialog.Anfrage().NeuesGeraetBestaetigt);

        // Der Haken allein ersetzt den Vergleich nicht.
        dialog.Vergleich = PruefVergleich.NichtSehen;
        Assert.False(dialog.ZulassenErlaubt);
    }

    [Fact]
    public void WiederZulassen_OhneGeaendertenAusweis_SendetKeineBestaetigungMit()
    {
        var dialog = new WiederZulassenDialog(Anzeige(), Fp('a'), Fp('a'), null, null) { Vergleich = PruefVergleich.Ja, NeuAufgesetztBestaetigt = true };
        Assert.False(dialog.Anfrage().NeuesGeraetBestaetigt);
    }

    // --- Gerät hat sich verändert ---

    [Fact]
    public void GeraetVeraendert_SperrenIstDerStandard_NeuesGeraetBrauchtDenHaken()
    {
        var dialog = new GeraetVeraendertDialog(Anzeige("PC-0107"), Fp('a'), Fp('b'), Jetzt);
        Assert.True(dialog.SperrenErlaubt);
        Assert.Equal(DeviceApprovalAction.Block, dialog.SperrAnfrage().Aktion);
        Assert.Equal(Fp('b'), dialog.SperrAnfrage().Fingerabdruck);
        Assert.Contains("PC-0107 (Büro (12)) meldet sich anders als bei der Zulassung.", dialog.Kopfzeile);
        Assert.Equal("Dieser PC bekommt keine Alarme und keine Einstellungen mehr, bis Sie ihn wieder zulassen.", dialog.Rueckfrage);
        Assert.Contains("Seit wann: erstmals bemerkt am", dialog.SeitWann);

        var neu = dialog.NeuesGeraet();
        Assert.False(neu.ZulassenErlaubt);
        neu.NeuAufgesetztBestaetigt = true;
        Assert.True(neu.ZulassenErlaubt);
        var anfrage = neu.Anfrage();
        Assert.Equal(DeviceApprovalAction.ApproveNewKey, anfrage.Aktion);
        Assert.Equal(Fp('b'), anfrage.Fingerabdruck);
        Assert.True(anfrage.NeuesGeraetBestaetigt);
    }

    // --- Sammelzulassung ---

    [Fact]
    public void Sammelzulassung_NurEinsBisFuenf_UndErstNachDemDurchgehenDerListe()
    {
        (GeraeteAnzeige, Fingerabdruck) Eintrag(int i) => (Anzeige($"PC-{i}"), Fp((char)('a' + i)));
        Assert.Throws<ArgumentException>(() => new SammelzulassungDialog([]));
        Assert.Throws<ArgumentException>(() => new SammelzulassungDialog(Enumerable.Range(0, 6).Select(Eintrag).ToList()));

        var dialog = new SammelzulassungDialog([Eintrag(0), Eintrag(1)]);
        Assert.Equal("2 PCs zulassen", dialog.Titel);
        Assert.Equal("Diese 2 PCs zulassen", dialog.ZulassenKnopf);
        Assert.False(dialog.ZulassenErlaubt);
        Assert.NotNull(dialog.ZulassenGrund);

        dialog.ListeVollstaendigGesehen = true;
        Assert.True(dialog.ZulassenErlaubt);
        Assert.Equal(2, dialog.Anfragen().Count);
        Assert.All(dialog.Anfragen(), a => Assert.Equal(DeviceApprovalAction.Approve, a.Aktion));

        Assert.Equal(5, new SammelzulassungDialog(Enumerable.Range(0, 5).Select(Eintrag).ToList()).Geraete.Count);
    }

    [Fact]
    public void Sammelzulassung_Fehlertext_NenntBeideGruppen()
    {
        Assert.Equal(
            "Zulassen ist fehlgeschlagen für: PC-0933. PC-0922 wurde zugelassen. Der Alarm funktioniert unverändert.",
            FreigabeTexte.SammelFehlgeschlagen(["PC-0933"], ["PC-0922"]));
        Assert.Equal("Für PC-0933 erneut versuchen", FreigabeTexte.SammelErneutKnopf(["PC-0933"]));
    }

    // --- Erstbestätigung ---

    [Fact]
    public void Erstbestaetigung_IstErstNachDemOeffnenJederListeBedienbar_UndNenntDieFehlenden()
    {
        var dialog = ErstbestaetigungDialog.Aus(new SharedConfig(), [], [], Jetzt, "1.0.0");
        Assert.False(dialog.UebernehmenErlaubt);
        Assert.Equal(
            "Noch nicht geöffnet: Gruppen, Alarmarten, Zugeordnete Geräte, Gesperrte Geräte, Änderungen der letzten 30 Tage.", dialog.NochNichtGeoeffnet);

        dialog.Oeffne(ErstbestaetigungListe.Gruppen);
        Assert.Equal("Noch nicht geöffnet: Alarmarten, Zugeordnete Geräte, Gesperrte Geräte, Änderungen der letzten 30 Tage.", dialog.NochNichtGeoeffnet);
        Assert.False(dialog.UebernehmenErlaubt);

        // Eine leere Liste zählt als geöffnet, sobald sie aufgeklappt wurde.
        foreach (var liste in Enum.GetValues<ErstbestaetigungListe>())
        {
            dialog.Oeffne(liste);
        }

        Assert.Null(dialog.NochNichtGeoeffnet);
        Assert.True(dialog.UebernehmenErlaubt);
        dialog.Laeuft = true;
        Assert.False(dialog.UebernehmenErlaubt);
    }

    [Fact]
    public void Erstbestaetigung_ZaehltUndWarntVorAeltenPcs()
    {
        var alt = Pc("PC-ALT", version: "0.46.1");
        var neu = Pc("PC-NEU", version: "1.0.0");
        var gruppe = new DeviceGroup { Id = Guid.NewGuid(), Name = "Verwaltung" };
        var konfiguration = new SharedConfig
        {
            DeviceGroups = [gruppe, new DeviceGroup { Id = AppConstants.AllDevicesGroupId, Name = "Alle" }],
            AlarmProfiles = [new AlarmProfile { Id = Guid.NewGuid(), Name = "Hilfe im Büro" }],
            DeviceAssignments = new() { [neu.DeviceId] = new DeviceAssignment { RoomName = "Büro", RoomNumber = "12" } },
            DeviceStatus = new() { [alt.DeviceId] = new DeviceStatus { LicenseOverride = LicenseOverride.ForceDisabled } },
        };
        ConfigHistoryEntry Eintrag(DeviceEntry pc, int tage) => new()
        {
            ScopeKind = EditScopeKind.Group, ScopeId = gruppe.Id, ChangedAtUtc = Jetzt.AddDays(-tage), ChangedByUser = "a.leiter",
            ChangedByDeviceId = pc.DeviceId, FieldPath = "Gruppe.Name", PreviousConfigSnapshotJson = "{}",
        };

        var dialog = ErstbestaetigungDialog.Aus(konfiguration, [Eintrag(alt, 2), Eintrag(neu, 3), Eintrag(neu, 40)], [alt, neu], Jetzt, "1.0.0");

        Assert.Equal("Gruppen: 1", dialog.Zeile(ErstbestaetigungListe.Gruppen));
        Assert.Equal("Alarmarten: 1", dialog.Zeile(ErstbestaetigungListe.Alarmarten));
        Assert.Equal("Zugeordnete Geräte: 1", dialog.Zeile(ErstbestaetigungListe.ZugeordneteGeraete));
        Assert.Equal("Gesperrte Geräte: 1", dialog.Zeile(ErstbestaetigungListe.GesperrteGeraete));
        Assert.Equal("Änderungen der letzten 30 Tage: 2", dialog.Zeile(ErstbestaetigungListe.Aenderungen));
        Assert.Equal("Achtung: 1 dieser Änderungen kamen von PCs, die noch nicht auf die neue Version aktualisiert sind. Bitte besonders prüfen.", dialog.AltePcsWarnung);
        Assert.Equal(["PC-ALT"], dialog.AltePcsMitAenderungen);

        // Gegenprobe: Ohne Änderungen von alten PCs fehlt die Warnung.
        Assert.Null(ErstbestaetigungDialog.Aus(konfiguration, [Eintrag(neu, 1)], [alt, neu], Jetzt, "1.0.0").AltePcsWarnung);
        // Ein PC mit unbekanntem Stand zählt als nicht aktualisiert.
        Assert.True(ErstbestaetigungDialog.IstAelter(null, "1.0.0"));
        Assert.False(ErstbestaetigungDialog.IstAelter("1.0.0", "1.0.0"));
        Assert.False(ErstbestaetigungDialog.IstAelter("1.2.0", "1.0.0"));
    }

    // --- Texte ---

    [Fact]
    public void Fehlermeldungen_NennenZuerstDenAlarm_UndEinenWeg_UndKennenDenKontakt()
    {
        var mitKontakt = FreigabeTexte.ZulassenFehlgeschlagen("PC-0922", "it@beispiel.de");
        Assert.Equal(
            "Zulassen ist fehlgeschlagen. PC-0922 ist noch nicht zugelassen. Der Alarm funktioniert unverändert. Bitte versuchen Sie es noch einmal. " +
            "Klappt es wieder nicht, wenden Sie sich an Ihre IT. Haben Sie keine eigene IT, wenden Sie sich an it@beispiel.de.", mitKontakt);
        Assert.EndsWith("Der Kontakt Ihres Installationspartners steht in den Unterlagen zur Installation.", FreigabeTexte.ZulassenFehlgeschlagen("PC-0922", null));
        Assert.Equal("Zulassen ist fehlgeschlagen. PC-0311 bleibt gesperrt.", FreigabeTexte.WiederZulassenFehlgeschlagen("PC-0311"));
        Assert.Contains("PC-0107 ist noch nicht gesperrt", FreigabeTexte.SperrenFehlgeschlagen("PC-0107", null));
        Assert.StartsWith("Ihre Änderung wurde nicht gespeichert. Der Alarm funktioniert unverändert.", FreigabeTexte.KannNichtSpeichern(null));
    }

    [Fact]
    public void Texte_EnthaltenKeineVerbotenenFachwoerterAusserInDenTechnikZeilen()
    {
        string[] verboten = ["Konfiguration", "Signatur", "beglaubig", "Schlüssel", "Fingerabdruck", "Alarm-Profil", "Netzwerkadresse", "Tray"];
        var felder = typeof(FreigabeTexte).GetFields().Where(f => f.IsLiteral && f.FieldType == typeof(string) && !f.Name.Contains("Technik", StringComparison.Ordinal));
        foreach (var feld in felder)
        {
            var text = (string)feld.GetRawConstantValue()!;
            Assert.All(verboten, w => Assert.DoesNotContain(w, text, StringComparison.OrdinalIgnoreCase));
        }

        Assert.DoesNotContain("Konfiguration", FreigabeTexte.KannNichtSpeichern(null));
        Assert.DoesNotContain("Konfiguration", FreigabeTexte.VonGesperrtemPc("PC-1", Jetzt));
    }

    [Fact]
    public void Meldungen_Nach_Abschnitt5()
    {
        Assert.Contains("PC-0311, zuletzt am", FreigabeTexte.VonGesperrtemPc("PC-0311", Jetzt));
        Assert.Equal("Änderungen ansehen", FreigabeTexte.VonGesperrtemPcKnopf);
        Assert.StartsWith("PCs, die noch nicht auf die neue Version aktualisiert sind", FreigabeTexte.NochNichtAktualisiert(3));
        Assert.EndsWith("Betroffen: 3 PCs.", FreigabeTexte.NochNichtAktualisiert(3));
        Assert.Contains("(erwartet: DOM\\a.leiter)", FreigabeTexte.KannNichtSpeichernTechnik("DOM\\a.leiter"));
    }

    [Fact]
    public void ZulassenUndSperren_StehenAlsAktionstextInDerListe()
    {
        Assert.Equal("PC zugelassen", FreigabeTexte.Aktionstext(DeviceApprovalAction.Approve));
        Assert.Equal("PC gesperrt", FreigabeTexte.Aktionstext(DeviceApprovalAction.Block));
        Assert.Equal("PC wieder zugelassen", FreigabeTexte.Aktionstext(DeviceApprovalAction.Unblock));
        Assert.Equal("Neues Gerät zugelassen", FreigabeTexte.Aktionstext(DeviceApprovalAction.ApproveNewKey));
    }
}
