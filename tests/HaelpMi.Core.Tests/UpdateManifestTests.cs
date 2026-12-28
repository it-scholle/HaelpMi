using System.Security.Cryptography;
using HaelpMi.Core.Updates;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Crypto.Signers;
using Xunit;

namespace HaelpMi.Core.Tests;

/// <summary>
/// Prüfregeln für Update-Manifest v2 (Plan „Auto-Update und Absicherung für 1.0“, Arbeitspaket 5). Alle Schlüssel sind
/// Wegwerfschlüssel aus festen Startwerten; die echten geheimen Schlüssel kommen nie in den Test.
/// </summary>
public class UpdateManifestTests
{
    private static readonly byte[] Paket = [.. Enumerable.Range(0, 5000).Select(i => (byte)(i * 31 + 7))];

    private static readonly TestSchluessel Update = new("Update", 1);
    private static readonly TestSchluessel Reserve = new("Reserve", 2);
    private static readonly TestSchluessel Fremd = new("Fremd", 3);

    private static readonly UpdateGeraet Geraet = new(UpdateArchitektur.X64, IstTestgeraet: false, "0.48.28");

    private static Anbieterschluesselsatz Satz(params string[] gesperrt) =>
        new([Update.Oeffentlich, Reserve.Oeffentlich], gesperrt);

    private static UpdateManifest Manifest(
        string version = "1.0.0", string ausgang = "0.48.0", UpdateArchitektur arch = UpdateArchitektur.X64,
        UpdateKanal kanal = UpdateKanal.Produktiv, string produkt = UpdateManifest.ProduktName, byte[]? paket = null)
    {
        paket ??= Paket;
        return new UpdateManifest(produkt, version, ausgang, arch, kanal, paket.Length, SHA256.HashData(paket));
    }

    private static byte[] Signiert(UpdateManifest manifest, params TestSchluessel[] schluessel) =>
        UpdateManifestFormat.Schreibe(manifest, [.. schluessel.Select(s => s.Signiere(UpdateManifestFormat.SignierterTeil(manifest)))]);

    private static UpdatePruefung Pruefe(byte[] datei, byte[]? paket = null, UpdateGeraet? geraet = null, Anbieterschluesselsatz? satz = null) =>
        UpdateManifestPruefer.Pruefe(datei, new MemoryStream(paket ?? Paket), geraet ?? Geraet, satz ?? Satz());

    [Fact]
    public void EchtesPaket_MitUpdateSchluessel_WirdAngenommen()
    {
        var ergebnis = Pruefe(Signiert(Manifest(), Update));

        Assert.True(ergebnis.Gueltig);
        Assert.Equal(Manifest(), ergebnis.Manifest);
    }

    [Fact]
    public void Reserveschluessel_WirdAnerkannt()
    {
        Assert.True(Pruefe(Signiert(Manifest(), Reserve)).Gueltig);
    }

    [Fact]
    public void Signaturliste_EineGueltigeUnterschriftGenuegt_AuchNebenUnbekanntemSchluessel()
    {
        // Brückenversion: Das Manifest trägt schon die Signatur des neuen Schlüssels, den dieser PC noch nicht kennt.
        var datei = Signiert(Manifest(), Fremd, Reserve);

        Assert.True(Pruefe(datei).Gueltig);
    }

    [Fact]
    public void Signaturliste_NurUnbekannterSchluessel_WirdAbgelehnt()
    {
        Assert.Equal(UpdateAblehnung.SignaturUngueltig, Pruefe(Signiert(Manifest(), Fremd)).Grund);
    }

    [Fact]
    public void GesperrterSchluessel_ZaehltNicht_DerReserveschluesselSchon()
    {
        var gesperrt = Satz(Convert.ToHexString(Update.Oeffentlich.Kennung));

        Assert.Equal(UpdateAblehnung.SchluesselGesperrt, Pruefe(Signiert(Manifest(), Update), satz: gesperrt).Grund);
        Assert.True(Pruefe(Signiert(Manifest(), Update, Reserve), satz: gesperrt).Gueltig);
    }

    [Fact]
    public void SignaturMitFalscherSchluesselkennung_WirdAbgelehnt()
    {
        var manifest = Manifest();
        var signatur = Update.Signiere(UpdateManifestFormat.SignierterTeil(manifest));
        var datei = UpdateManifestFormat.Schreibe(manifest, [new ManifestSignatur(Reserve.Oeffentlich.Kennung, signatur.Signatur)]);

        Assert.Equal(UpdateAblehnung.SignaturUngueltig, Pruefe(datei).Grund);
    }

    [Fact]
    public void VeraendertesPaket_WirdAbgelehnt()
    {
        var datei = Signiert(Manifest(), Update);
        var veraendert = (byte[])Paket.Clone();
        veraendert[2500] ^= 1;

        Assert.Equal(UpdateAblehnung.PaketVeraendert, Pruefe(datei, veraendert).Grund);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(-1)]
    public void PaketMitAndererGroesse_WirdAbgelehnt(int unterschied)
    {
        var datei = Signiert(Manifest(), Update);
        var anders = unterschied > 0 ? [.. Paket, 0] : Paket[..^1];

        Assert.Equal(UpdateAblehnung.PaketVeraendert, Pruefe(datei, anders).Grund);
    }

    /// <summary>Der Fehler des Manifests v1: dort stand die Version nicht in der Signatur.</summary>
    [Fact]
    public void UmbenannteVersion_MitDerSignaturDesAltenManifests_WirdAbgelehnt()
    {
        var alt = Manifest(version: "0.48.29");
        var altSignaturen = UpdateManifestFormat.Lese(Signiert(alt, Update))!.Signaturen;

        var umetikettiert = UpdateManifestFormat.Schreibe(Manifest(version: "9.9.9"), altSignaturen);

        Assert.Equal(UpdateAblehnung.SignaturUngueltig, Pruefe(umetikettiert).Grund);
    }

    [Fact]
    public void JedesVeraenderteByteDerDatei_MachtSieUngueltig()
    {
        var datei = Signiert(Manifest(), Update);
        for (var i = 0; i < datei.Length; i++)
        {
            var kopie = (byte[])datei.Clone();
            kopie[i] ^= 0x01;
            Assert.False(Pruefe(kopie).Gueltig, $"Eine Änderung an Byte {i} wurde angenommen.");
        }
    }

    [Fact]
    public void FalscheArchitektur_WirdAbgelehnt()
    {
        var datei = Signiert(Manifest(arch: UpdateArchitektur.Arm64), Update);

        Assert.Equal(UpdateAblehnung.FalscheArchitektur, Pruefe(datei).Grund);
    }

    [Fact]
    public void Testpaket_AufProduktivgeraet_WirdAbgelehnt_AufTestgeraetNicht()
    {
        var datei = Signiert(Manifest(kanal: UpdateKanal.Test), Update);

        Assert.Equal(UpdateAblehnung.TestpaketAufProduktivgeraet, Pruefe(datei).Grund);
        Assert.True(Pruefe(datei, geraet: Geraet with { IstTestgeraet = true }).Gueltig);
    }

    [Fact]
    public void ProduktivesPaket_AufTestgeraet_WirdAngenommen()
    {
        Assert.True(Pruefe(Signiert(Manifest(), Update), geraet: Geraet with { IstTestgeraet = true }).Gueltig);
    }

    [Theory]
    [InlineData("0.48.28")]
    [InlineData("0.48.27")]
    [InlineData("0.47.99")]
    public void GleicheOderAltereVersion_WirdAbgelehnt(string version)
    {
        var datei = Signiert(Manifest(version: version, ausgang: "0.40.0"), Update);

        Assert.Equal(UpdateAblehnung.VersionNichtNeuer, Pruefe(datei).Grund);
    }

    [Fact]
    public void Versionsvergleich_IstNumerisch()
    {
        Assert.True(Pruefe(Signiert(Manifest(version: "0.48.100", ausgang: "0.48.0"), Update)).Gueltig);
        Assert.True(Pruefe(Signiert(Manifest(version: "0.100.0", ausgang: "0.48.0"), Update)).Gueltig);
    }

    [Fact]
    public void InstalliertEntferntSichtbarAelterAlsAusgangsversion_BrauchtErstDieBrueckenversion()
    {
        var datei = Signiert(Manifest(version: "1.1.0", ausgang: "1.0.0"), Update);

        Assert.Equal(UpdateAblehnung.AusgangsversionZuAlt, Pruefe(datei).Grund);
        Assert.True(Pruefe(datei, geraet: Geraet with { InstallierteVersion = "1.0.0" }).Gueltig);
    }

    [Fact]
    public void FremdesProdukt_WirdAbgelehnt()
    {
        Assert.Equal(UpdateAblehnung.FalschesProdukt, Pruefe(Signiert(Manifest(produkt: "Anderes"), Update)).Grund);
    }

    [Theory]
    [InlineData("1.0")]
    [InlineData("1.0.0.1")]
    [InlineData("1.0.x")]
    [InlineData("-1.0.0")]
    [InlineData("1..0")]
    [InlineData("")]
    public void UngueltigeVersionsangabe_WirdAbgelehnt(string version)
    {
        Assert.Equal(UpdateAblehnung.VersionUngueltig, Pruefe(Signiert(Manifest(version: version), Update)).Grund);
        Assert.Equal(UpdateAblehnung.VersionUngueltig, Pruefe(Signiert(Manifest(ausgang: version), Update)).Grund);
        Assert.Equal(UpdateAblehnung.VersionUngueltig, Pruefe(Signiert(Manifest(), Update), geraet: Geraet with { InstallierteVersion = version }).Grund);
    }

    [Fact]
    public void BeschaedigteOderUnpassendeDateien_WerdenAbgelehnt()
    {
        var datei = Signiert(Manifest(), Update);
        var ohneSignatur = UpdateManifestFormat.SignierterTeil(Manifest());

        Assert.Equal(UpdateAblehnung.Beschaedigt, Pruefe([]).Grund);
        Assert.Equal(UpdateAblehnung.Beschaedigt, Pruefe(datei[..^1]).Grund);
        Assert.Equal(UpdateAblehnung.Beschaedigt, Pruefe([.. datei, 0]).Grund);
        Assert.Equal(UpdateAblehnung.Beschaedigt, Pruefe(ohneSignatur).Grund);
        Assert.Equal(UpdateAblehnung.Beschaedigt, Pruefe(new byte[UpdateManifestFormat.MaxDatei + 1]).Grund);
    }

    [Fact]
    public void UnbekannteFormatversion_WirdAbgelehnt()
    {
        var datei = Signiert(Manifest(), Update);
        // Kennung (4 + 22 Byte), dann Länge 2, dann die Formatversion.
        var versionOffset = 4 + "HaelpMi.UpdateManifest".Length + 4;
        datei[versionOffset + 1] = 3;

        Assert.Equal(UpdateAblehnung.Beschaedigt, Pruefe(datei).Grund);
    }

    [Fact]
    public void MehrAlsErlaubteSignaturen_WerdenNichtGeschrieben()
    {
        var signatur = Update.Signiere(UpdateManifestFormat.SignierterTeil(Manifest()));

        Assert.Throws<ArgumentException>(() => UpdateManifestFormat.Schreibe(Manifest(), []));
        Assert.Throws<ArgumentException>(() =>
            UpdateManifestFormat.Schreibe(Manifest(), [.. Enumerable.Repeat(signatur, UpdateManifestFormat.MaxSignaturen + 1)]));
    }

    [Fact]
    public void EingebauteSchluessel_SindZweiVerschiedeneEd25519Schluessel()
    {
        var satz = Anbieterschluesselsatz.Eingebaut;

        Assert.Equal(["Update", "Reserve"], satz.Schluessel.Select(k => k.Name));
        Assert.NotEqual(satz.Schluessel[0].Oeffentlich, satz.Schluessel[1].Oeffentlich);
        Assert.NotEqual(satz.Schluessel[0].Kennung, satz.Schluessel[1].Kennung);
        Assert.Equal(satz.Schluessel[0].Oeffentlich, UpdateSignaturePublicKey.Bytes);
        Assert.False(Pruefe(Signiert(Manifest(), Fremd), satz: satz).Gueltig);
    }

    /// <summary>
    /// Das Release-Gate (Core.csproj, Ziel „HaelpMiPlatzhalterPruefen“) liest diese Zeile als Text. Ändert jemand ihre
    /// Schreibweise, würde das Gate nie mehr anschlagen.
    /// </summary>
    [Fact]
    public void ReleaseGate_LiestDieZeileDerEingebautenSchluessel()
    {
        var text = File.ReadAllText(Path.Combine(RepoWurzel(), "src", "HaelpMi.Core", "Updates", "EingebauteAnbieterSchluessel.cs"));
        var erwartet = $"public const bool IstPlatzhalter = {(EingebauteAnbieterSchluessel.IstPlatzhalter ? "true" : "false")};";

        Assert.Contains(erwartet, text);
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(text, @"const bool IstPlatzhalter\s*="));
        var projekt = File.ReadAllText(Path.Combine(RepoWurzel(), "src", "HaelpMi.Core", "HaelpMi.Core.csproj"));
        Assert.Contains("HaelpMiPlatzhalterPruefen", projekt);
        Assert.Contains("public const bool IstPlatzhalter = false;", projekt);
        // Das Umschalten des Flags allein darf das Gate nicht öffnen: Die Platzhalterwerte stehen als Sperre im Gate.
        // Fest eingetragen, weil EingebauteAnbieterSchluessel nach der Eintragung der echten Schlüssel andere Werte trägt.
        Assert.Contains("Eo0g8n1C4kQY1K0d4FCn3oQR1+0VOLLsoyhIhs9xdnY=", projekt);
        Assert.Contains("xkirybVtkiaAbfjWr19AMDz0m69I2oxF+u76pY6MidI=", projekt);
        // Die Vorlagen, mit denen die CI das Gate beweist (ci/release-gate-pruefen.sh), tragen dieselbe Zeile.
        var vorlagen = Path.Combine(RepoWurzel(), "ci", "release-gate");
        Assert.Contains("public const bool IstPlatzhalter = true;", File.ReadAllText(Path.Combine(vorlagen, "platzhalter.cs.txt")));
        Assert.Contains("public const bool IstPlatzhalter = false;", File.ReadAllText(Path.Combine(vorlagen, "wegwerf-eingetragen.cs.txt")));
    }

    /// <summary>
    /// Die Kennungen der echten Anbieterschlüssel sind hier bewusst fest eingetragen und müssen mit dem Eintrag in Vaultwarden
    /// übereinstimmen. Wer die eingebauten Schlüssel ändert, muss diese Liste mitändern; beides braucht die Freigabe des Repo-Owners.
    /// </summary>
    [Fact]
    public void EingebauteSchluessel_HabenDieErwartetenKennungen()
    {
        Assert.False(EingebauteAnbieterSchluessel.IstPlatzhalter);
        Assert.Equal(
            ["Update:68A7F2EA15A72152", "Reserve:BFE6D23D18925F1A"],
            Anbieterschluesselsatz.Eingebaut.Schluessel.Select(k => $"{k.Name}:{Convert.ToHexString(k.Kennung)}"));
    }

    [Fact]
    public void EingebauteSchluessel_UpdateUndReserveSindVerschieden()
    {
        Assert.NotEqual(EingebauteAnbieterSchluessel.Update, EingebauteAnbieterSchluessel.Reserve);
    }

    /// <summary>
    /// Fest eingecheckte Daten aus festen Startwerten (Ed25519 ist deterministisch). Schlägt das fehl, könnten ausgelieferte
    /// Geräte neue Manifeste nicht mehr lesen: Den Code berichtigen, nicht die Daten neu erzeugen.
    /// </summary>
    [Fact]
    public void Format_BleibtStabil()
    {
        var manifest = new UpdateManifest(UpdateManifest.ProduktName, "1.0.1", "1.0.0", UpdateArchitektur.X64, UpdateKanal.Produktiv, 1234,
            SHA256.HashData("Beispielpaket"u8));

        var datei = Signiert(manifest, Update, Reserve);

        Assert.Equal(FesteDatei, Convert.ToBase64String(datei));
        Assert.Equal(manifest, UpdateManifestFormat.Lese(Convert.FromBase64String(FesteDatei))!.Manifest);
        Assert.True(UpdateManifestPruefer.PruefeEchtheit(Convert.FromBase64String(FesteDatei), Satz()).Gueltig);
    }

    private const string FesteDatei =
        "AAAAFkhhZWxwTWkuVXBkYXRlTWFuaWZlc3QAAAACAAIAAAAHSGFlbHBNaQAAAAUxLjAuMQAAAAUxLjAuMAAAAAIAAQAAAAIAAQAAAAgAAAAAAAAE0gAAACBa" +
        "muFD9VEl5uk9r7nwMYCYkIc2wEmeq8g90nHNpaJYuwAAAAIAAgAAAAg0dQ+YvVn8/AAAAECcH3JmrqHDZQ8fSeRRQpO05XcvyoatztNsYbC+KrwCckByGA9r" +
        "wi87szuyqBTkqmhXEcWNozWEHe09teV5l3kKAAAACGo4A9XwWZAqAAAAQMvc4N/DXbvKrUdxfG+om5NX4PUdZKI6Fe69cKuI7Ju1eW9KG8e3NHD3i4TyZg/q" +
        "eoQC0Gw9+l0jhF+hYEuMXAk=";

    private static string RepoWurzel()
    {
        var ordner = new DirectoryInfo(AppContext.BaseDirectory);
        while (ordner is not null && !File.Exists(Path.Combine(ordner.FullName, "HaelpMi.sln")))
        {
            ordner = ordner.Parent;
        }
        return ordner?.FullName ?? throw new InvalidOperationException("HaelpMi.sln nicht gefunden.");
    }

    /// <summary>Ed25519-Schlüssel aus einem festen Startwert (nur für Tests).</summary>
    private sealed class TestSchluessel
    {
        private readonly Ed25519PrivateKeyParameters _privat;

        public TestSchluessel(string name, byte startwert)
        {
            _privat = new Ed25519PrivateKeyParameters(Enumerable.Repeat(startwert, 32).ToArray(), 0);
            Oeffentlich = new AnbieterSchluessel(name, _privat.GeneratePublicKey().GetEncoded());
        }

        public AnbieterSchluessel Oeffentlich { get; }

        public ManifestSignatur Signiere(byte[] nachricht)
        {
            var signierer = new Ed25519Signer();
            signierer.Init(true, _privat);
            signierer.BlockUpdate(nachricht, 0, nachricht.Length);
            return new ManifestSignatur(Oeffentlich.Kennung, signierer.GenerateSignature());
        }
    }
}
