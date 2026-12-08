using System.Text.Json;
using System.Text.Json.Nodes;
using HaelpMi.InstallCreator.Controls;
using HaelpMi.InstallCreator.Kundendaten;
using HaelpMi.InstallCreator.Licensing;
using Xunit;

namespace HaelpMi.InstallCreator.Vaultwarden.Tests;

/// <summary>Echte Bitwarden-CLI gegen einen echten Vaultwarden. Alle Konten, Kunden und Schlüssel sind erfunden.</summary>
public sealed class VaultwardenTests(VaultwardenServer server) : IClassFixture<VaultwardenServer>, IDisposable
{
    private const string Dateiname = "HaelpMi-Setup-Admin.exe";
    private const string Kundenname = "Musterwerk „Größe & Prüfung“";

    private readonly string _wurzel = Directory.CreateTempSubdirectory("haelpmi-vw-ablauf-").FullName;

    private string Unterordner(string name) => Directory.CreateDirectory(Path.Combine(_wurzel, name)).FullName;

    public void Dispose() => Directory.Delete(_wurzel, recursive: true);

    /// <summary>Ein InstallCreator auf einem eigenen Rechner: eigene Gerätekennung, eigener Temp-Ordner.</summary>
    private sealed record Rechner(BwProzess Bw, BwTresor Tresor, KundenSpeicher Speicher, string Temp);

    private Rechner NeuerRechner()
    {
        var temp = Unterordner($"temp-{Guid.NewGuid():N}");
        var bw = new BwProzess(server.BwProgramm, temp, Guid.NewGuid(), TimeSpan.FromSeconds(90));
        var tresor = new BwTresor(bw);
        return new Rechner(bw, tresor, new KundenSpeicher(tresor), temp);
    }

    private async Task<Rechner> AnmeldenAsync(Testkonto konto)
    {
        var rechner = NeuerRechner();
        await rechner.Tresor.AnmeldenAsync(server.Adresse, konto.Email, konto.Passwort);
        await rechner.Speicher.LadenAsync();
        rechner.Speicher.NeuanlageErlauben();
        return rechner;
    }

    private static Task<Kundenkreis> KundeAnlegenAsync(Rechner rechner, int nummer, string name) =>
        rechner.Speicher.AendernAsync(d => d.KundenkreisSichern(false, nummer, name, bekannterKreis: null, DateTime.Now));

    private static Task<bool> Bauen(string ordner)
    {
        File.WriteAllText(Path.Combine(ordner, Dateiname), "Installer");
        return Task.FromResult(true);
    }

    [Fact]
    public async Task Anmelden_MitFalschemPasswort_WirdVerstaendlichAbgelehnt()
    {
        var konto = await server.KontoAnlegenAsync();
        var rechner = NeuerRechner();

        var ex = await Assert.ThrowsAsync<TresorException>(() => rechner.Tresor.AnmeldenAsync(server.Adresse, konto.Email, "falsch"));

        Assert.Equal("E-Mail oder Master-Passwort stimmt nicht.", ex.Message);
        Assert.Empty(Directory.GetFileSystemEntries(rechner.Temp));
    }

    [Fact]
    public async Task Import_WeiterarbeitenAufAnderemRechner_UndAufraeumen()
    {
        var konto = await server.KontoAnlegenAsync();
        var altOrdner = Unterordner("alt");
        var ausgabe = Unterordner("Output");
        var (altesPaar, alteLizenz) = AltdatenSchreiben(altOrdner);

        // Übernehmen und prüfen.
        var ersterRechner = await AnmeldenAsync(konto);
        Assert.False(ersterRechner.Speicher.EintragVorhanden);
        var alt = Altdaten.Lesen(altOrdner);
        await ersterRechner.Speicher.AendernAsync(d => AltdatenImport.Zusammenfuehren(alt, d));
        await ersterRechner.Speicher.LadenAsync();
        var pruefung = AltdatenImport.Pruefen(alt, ersterRechner.Speicher.Daten);
        Assert.True(pruefung.Ok, string.Join("; ", pruefung.Fehler));
        Assert.Equal(1, pruefung.GepruefteSchluessel);
        Assert.Empty(SicheresLoeschen.Loeschen(alt.Dateien));
        await ersterRechner.Tresor.AbmeldenAsync();

        // Ein anderer Rechner baut für den Bestandskunden mit dessen altem Schlüssel.
        var zweiterRechner = await AnmeldenAsync(konto);
        Kundenkreis? gebaut = null;
        var installer = await InstallerAblauf.ErstellenAsync(zweiterRechner.Speicher,
            new InstallerAuftrag(false, 10007, Kundenname, altesPaar.CustomerGroupId, "1.0.0"), ausgabe, zweiterRechner.Temp, _ => Task.FromResult(true), (kreis, _, ordner) =>
            {
                gebaut = kreis;
                return Bauen(ordner);
            });
        Assert.Equal((altesPaar.CustomerGroupId, altesPaar.PublicKeyHex), (gebaut!.CustomerGroupId, gebaut.PublicKeyHex));
        Assert.False(gebaut.KundeNeu || gebaut.SchluesselNeu);

        // Ein neuer Kunde bekommt die nächste Nummer und einen eigenen Schlüssel.
        var nummer = zweiterRechner.Speicher.Daten.Produktiv.NaechsteNummer();
        Assert.Equal(10042, nummer);
        var neu = await KundeAnlegenAsync(zweiterRechner, nummer, "Beispielamt");
        Assert.True(neu.KundeNeu && neu.SchluesselNeu);
        await zweiterRechner.Tresor.AbmeldenAsync();

        var imTresor = (await AnmeldenAsync(konto)).Speicher.Daten.Produktiv;
        Assert.Equal(altesPaar, imTresor.Schluesselpaar(altesPaar.CustomerGroupId));
        Assert.Equal(neu.PublicKeyHex, imTresor.Schluesselpaar(neu.CustomerGroupId)!.PublicKeyHex);
        Assert.Equal(alteLizenz, Assert.Single(imTresor.Lizenzen));
        Assert.Equal(alteLizenz.LizenzId, Assert.Single(imTresor.Builds).LizenzId);

        // Von den Rechnern bleibt nur der Installer; nach dem Abmelden geht nichts mehr.
        Assert.Equal([installer!.Pfad], Directory.GetFiles(_wurzel, "*", SearchOption.AllDirectories));
        Assert.Empty(Directory.GetFileSystemEntries(zweiterRechner.Temp));
        await Assert.ThrowsAsync<TresorException>(() => zweiterRechner.Speicher.LadenAsync());
    }

    [Fact]
    public async Task GrosserBestand_PasstUnabhaengigVonDerDatenbank_UndAlteAnhaengeVerschwinden()
    {
        var konto = await server.KontoAnlegenAsync();
        var rechner = await AnmeldenAsync(konto);
        await rechner.Speicher.AendernAsync(d =>
        {
            for (var i = 0; i < 1000; i++)
            {
                d.KundenkreisSichern(false, 10001 + i, $"Erfundener Kunde {i} {Kundenname}", null, DateTime.Now);
            }
            return true;
        });
        for (var i = 0; i < 2; i++)
        {
            await KundeAnlegenAsync(rechner, 20001 + i, $"Nachzügler {i}");
        }

        var json = rechner.Speicher.Daten.AlsJson();
        // Weit mehr, als eine 64-KiB-Spalte von MySQL oder MariaDB fasst.
        Assert.True(json.Length > 300_000, $"Nur {json.Length} Zeichen");
        Assert.Equal(json, (await AnmeldenAsync(konto)).Speicher.Daten.AlsJson());

        var groessen = await server.AnhangGroessenAsync(await EintragIdAsync(konto));
        Assert.Equal(2, groessen.Count);
        Assert.All(groessen, g => Assert.True(g > 300_000, $"Nur {g} Bytes"));
    }

    [Fact]
    public async Task ZweiRechner_VerlierenKeineAenderung()
    {
        var konto = await server.KontoAnlegenAsync();
        var a = await AnmeldenAsync(konto);
        await KundeAnlegenAsync(a, 10001, "Musterwerk");
        var b = await AnmeldenAsync(konto);
        await KundeAnlegenAsync(b, 10002, "Beispielamt");

        // a kennt den Kunden von b noch nicht.
        await KundeAnlegenAsync(a, 10003, "Probeverein");

        Assert.Equal([10001, 10002, 10003], (await AnmeldenAsync(konto)).Speicher.Daten.Produktiv.Kunden.Select(k => k.Kundennummer));
    }

    /// <summary>Belegt die Annahme, dass der Server einen Eintrag mit altem Änderungsdatum nicht überschreibt.</summary>
    [Fact]
    public async Task Server_LehntEineAenderungAufVeraltetemStandAb()
    {
        var konto = await server.KontoAnlegenAsync();
        var a = await AnmeldenAsync(konto);
        await KundeAnlegenAsync(a, 10001, "Musterwerk");
        var umleitung = new VorDerAenderung(NeuerRechner().Bw);
        var b = new BwTresor(umleitung);
        await b.AnmeldenAsync(server.Adresse, konto.Email, konto.Passwort);
        var daten = (await b.LadenAsync())!;
        var alterStand = daten.SchreibId;
        daten.SchreibId = Guid.NewGuid();

        // b hat schon hochgeladen und verglichen, da speichert a.
        umleitung.Stoerung = () => KundeAnlegenAsync(a, 10002, "Beispielamt");

        await Assert.ThrowsAsync<TresorKonfliktException>(() => b.SpeichernAsync(daten, alterStand));
        Assert.Equal(2, (await AnmeldenAsync(konto)).Speicher.Daten.Produktiv.Kunden.Count);
    }

    [Fact]
    public async Task Build_BrichtOhneInstallerAb_WennVaultwardenAusfaellt_UndGelingtDanachMitDemselbenSchluessel()
    {
        var konto = await server.KontoAnlegenAsync();
        var rechner = await AnmeldenAsync(konto);
        var ausgabe = Unterordner("Output");
        var auftrag = new InstallerAuftrag(false, 10001, "Musterwerk", null, "1.0.0");
        Kundenkreis? ersterVersuch = null;

        try
        {
            await Assert.ThrowsAsync<TresorException>(() => InstallerAblauf.ErstellenAsync(rechner.Speicher, auftrag, ausgabe, rechner.Temp, _ => Task.FromResult(true), async (kreis, _, ordner) =>
            {
                ersterVersuch = kreis;
                await server.AusschaltenAsync();
                return await Bauen(ordner);
            }));
            Assert.Empty(Directory.GetFileSystemEntries(ausgabe));

            var kompiliert = false;
            await Assert.ThrowsAsync<TresorException>(() => InstallerAblauf.ErstellenAsync(rechner.Speicher, auftrag, ausgabe, rechner.Temp, _ => Task.FromResult(true), (_, _, ordner) =>
            {
                kompiliert = true;
                return Bauen(ordner);
            }));
            Assert.False(kompiliert);
            Assert.Empty(Directory.GetFileSystemEntries(ausgabe));
            Assert.Empty(Directory.GetFileSystemEntries(rechner.Temp));
        }
        finally
        {
            await server.EinschaltenAsync();
        }

        Kundenkreis? zweiterVersuch = null;
        var installer = await InstallerAblauf.ErstellenAsync(rechner.Speicher, auftrag, ausgabe, rechner.Temp, _ => Task.FromResult(true), (kreis, _, ordner) =>
        {
            zweiterVersuch = kreis;
            return Bauen(ordner);
        });
        Assert.Equal(Path.Combine(ausgabe, Dateiname), installer!.Pfad);
        Assert.Equal((ersterVersuch!.CustomerGroupId, ersterVersuch.PublicKeyHex), (zweiterVersuch!.CustomerGroupId, zweiterVersuch.PublicKeyHex));
        Assert.Equal(ersterVersuch.Beitritt.Kundenwurzel, zweiterVersuch.Beitritt.Kundenwurzel);
        Assert.Single((await AnmeldenAsync(konto)).Speicher.Daten.Produktiv.Builds);
    }

    private static (LicenseKeyPairEntry Paar, LicenseRegistryEntry Lizenz) AltdatenSchreiben(string ordner)
    {
        var kunde = new CustomerRegistryEntry(10007, Guid.NewGuid(), Kundenname, new DateTime(2026, 1, 2), null);
        var (privat, oeffentlich) = LicenseFileSigner.GenerateKeyPair();
        var paar = new LicenseKeyPairEntry(kunde.CustomerGroupId, Convert.ToBase64String(privat), oeffentlich, kunde.ErstelltAm);
        var lizenz = new LicenseRegistryEntry(
            Guid.NewGuid(), kunde.CustomerGroupId, LicenseTier.S, 25, kunde.ErstelltAm, kunde.ErstelltAm.AddYears(1), "HAELPMI1.erfunden");
        File.WriteAllText(Path.Combine(ordner, Altdaten.KundenDatei), JsonSerializer.Serialize(new[] { kunde }));
        File.WriteAllText(Path.Combine(ordner, Altdaten.SchluesselDatei), JsonSerializer.Serialize(new[] { paar }));
        File.WriteAllText(Path.Combine(ordner, Altdaten.LizenzenDatei), JsonSerializer.Serialize(new[] { lizenz }));
        File.WriteAllText(Path.Combine(ordner, Altdaten.ZaehlerDatei), "10042");
        return (paar, lizenz);
    }

    private async Task<string> EintragIdAsync(Testkonto konto)
    {
        var mithoerer = new VorDerAenderung(NeuerRechner().Bw);
        var tresor = new BwTresor(mithoerer);
        await tresor.AnmeldenAsync(server.Adresse, konto.Email, konto.Passwort);
        await tresor.LadenAsync();
        return JsonNode.Parse(mithoerer.LetzteListe!)!.AsArray().Single()!["id"]!.GetValue<string>();
    }

    /// <summary>Reicht alles an die echte CLI weiter und lässt unmittelbar vor „edit“ etwas dazwischenkommen.</summary>
    private sealed class VorDerAenderung(IBwProzess bw) : IBwProzess
    {
        public Func<Task>? Stoerung { get; set; }
        public string? LetzteListe { get; private set; }

        public async Task<BwErgebnis> AusfuehrenAsync(
            IReadOnlyList<string> argumente, IReadOnlyDictionary<string, string>? geheim = null, string? eingabe = null, BwAnhang? anhang = null)
        {
            if (argumente[0] == "edit" && Stoerung is { } stoerung)
            {
                Stoerung = null;
                await stoerung();
            }
            var ergebnis = await bw.AusfuehrenAsync(argumente, geheim, eingabe, anhang);
            if (argumente[0] == "list")
            {
                LetzteListe = ergebnis.Ausgabe;
            }
            return ergebnis;
        }

        public void Abbrechen() => bw.Abbrechen();

        public Task ZustandVerwerfenAsync() => bw.ZustandVerwerfenAsync();
    }
}
