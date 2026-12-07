using System.Formats.Asn1;
using System.Numerics;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using HaelpMi.Core.Models;
using HaelpMi.Core.Vertrauen;
using Xunit;
using Stelle = HaelpMi.Core.Tests.VertrauenTestUmgebung.Stelle;

namespace HaelpMi.Core.Tests;

public class VertrauenAusweisTests
{
    private static readonly DateTimeOffset LangeHer = new(2001, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset WeitVoraus = new(2090, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private readonly VertrauenTestUmgebung _kunde = new();

    private static string Name(Guid? id = null) => "CN=" + (id ?? Guid.NewGuid()).ToString("D");

    private GepruefterAusweis? Pruefe(Stelle geraet, Stelle zwischenstelle) =>
        AusweisPruefer.Pruefe(new Ausweis(geraet.Der, zwischenstelle.Der), _kunde.Anker);

    private Stelle Blatt(Stelle aussteller) => Stelle.Erzeuge(Name(), aussteller, ca: false);

    [Theory]
    [InlineData(Role.Admin)]
    [InlineData(Role.User)]
    public void RolleKommtAusDerZwischenstelle(Role rolle)
    {
        var id = Guid.NewGuid();
        var geraet = _kunde.Geraet(rolle, id);

        var ausweis = AusweisPruefer.Pruefe(geraet.Ausweis, _kunde.Anker);

        Assert.Equal((id, rolle), (ausweis!.GeraeteId, ausweis.Rolle));
        Assert.Equal((rolle == Role.Admin ? _kunde.BeitrittAdmin : _kunde.BeitrittUser).Fingerabdruck, ausweis.Aussteller);
    }

    [Fact]
    public void SelbstangabeAdminImGeraeteausweis_BleibtWirkungslos()
    {
        var geraet = Stelle.Erzeuge(Name(), _kunde.BeitrittUser, ca: false, rolle: Role.Admin);

        Assert.Equal(Role.User, Pruefe(geraet, _kunde.BeitrittUser)!.Rolle);
    }

    [Fact]
    public void UserAusweisMitUntergeschobenerAdminZwischenstelle_WirdAbgelehnt()
    {
        var alsAdmin = new Stelle(_kunde.BeitrittAdmin.Der, _kunde.BeitrittUser.Schluessel);

        Assert.Null(Pruefe(Blatt(_kunde.BeitrittUser), _kunde.BeitrittAdmin));
        Assert.Null(Pruefe(Blatt(alsAdmin), _kunde.BeitrittAdmin));
    }

    [Fact]
    public void FalschGehendeUhr_SpieltKeineRolle()
    {
        var abgelaufeneStelle = Stelle.Erzeuge("CN=Beitritt alt", _kunde.Wurzel, rolle: Role.User, bis: LangeHer);

        Assert.NotNull(Pruefe(Stelle.Erzeuge(Name(), _kunde.BeitrittUser, ca: false, bis: LangeHer), _kunde.BeitrittUser));
        Assert.NotNull(Pruefe(Stelle.Erzeuge(Name(), _kunde.BeitrittUser, ca: false, von: WeitVoraus), _kunde.BeitrittUser));
        Assert.NotNull(Pruefe(Blatt(abgelaufeneStelle), abgelaufeneStelle));
    }

    [Fact]
    public void KetteMitAndererLaenge_WirdAbgelehnt()
    {
        var unterstelle = Stelle.Erzeuge("CN=Unterstelle", _kunde.BeitrittUser, rolle: Role.Admin);
        Assert.Null(Pruefe(Blatt(unterstelle), unterstelle));

        var direkt = Blatt(_kunde.Wurzel);
        Assert.Null(Pruefe(direkt, _kunde.BeitrittUser));
        Assert.Null(Pruefe(direkt, _kunde.Wurzel));

        var geraet = Blatt(_kunde.BeitrittUser);
        Assert.Null(Pruefe(Blatt(geraet), geraet));
        Assert.Null(Pruefe(_kunde.BeitrittUser, _kunde.BeitrittUser));
    }

    [Fact]
    public void ZwischenstelleMitFalschenAngaben_WirdAbgelehnt()
    {
        Stelle[] falsch =
        [
            Stelle.Erzeuge("CN=ohne Rolle", _kunde.Wurzel),
            Stelle.Erzeuge("CN=unbekannte Rolle", _kunde.Wurzel, rollenWert: [0x0C, 4, .. "Root"u8]),
            Stelle.Erzeuge("CN=Rolle mit Anhang", _kunde.Wurzel, rollenWert: [.. AusweisFormat.RollenWert(Role.Admin), 0]),
            Stelle.Erzeuge("CN=Pfadlänge 1", _kunde.Wurzel, pfad: 1, rolle: Role.User),
            Stelle.Erzeuge("CN=ohne Pfadlänge", _kunde.Wurzel, pfad: -1, rolle: Role.User),
            Stelle.Erzeuge("CN=keine Stelle", _kunde.Wurzel, ca: false, rolle: Role.User),
            Stelle.Erzeuge("CN=falsche Nutzung", _kunde.Wurzel, rolle: Role.User, nutzung: X509KeyUsageFlags.DigitalSignature),
            Stelle.Erzeuge("CN=kritisch", _kunde.Wurzel, rolle: Role.User, zusatz: new X509Extension("1.2.3.4", [5, 0], true)),
            Stelle.Erzeuge("CN=SHA-384", _kunde.Wurzel, rolle: Role.User, hash: HashAlgorithmName.SHA384),
            Stelle.Erzeuge("CN=P-384", _kunde.Wurzel, rolle: Role.User, schluessel: ECDsa.Create(ECCurve.NamedCurves.nistP384)),
        ];

        Assert.All(falsch, stelle => Assert.Null(Pruefe(Blatt(stelle), stelle)));
    }

    [Fact]
    public void GeraeteausweisMitFalschenAngaben_WirdAbgelehnt()
    {
        var stelle = _kunde.BeitrittUser;
        var id = Guid.NewGuid();
        Stelle[] falsch =
        [
            Stelle.Erzeuge("CN=kein-Geraet", stelle, ca: false),
            Stelle.Erzeuge(Name(Guid.Empty), stelle, ca: false),
            Stelle.Erzeuge("CN=" + Guid.NewGuid().ToString("B"), stelle, ca: false),
            Stelle.Erzeuge(Name(id) + ", O=Zusatz", stelle, ca: false),
            Stelle.Erzeuge(Name(), stelle),
            Stelle.Erzeuge(Name(), stelle, ca: false, nutzung: X509KeyUsageFlags.KeyAgreement),
            Stelle.Erzeuge(Name(), stelle, ca: false, zusatz: new X509Extension("1.2.3.4", [5, 0], true)),
            Stelle.Erzeuge(Name(), stelle, ca: false, schluessel: ECDsa.Create(ECCurve.NamedCurves.nistP384)),
        ];

        Assert.All(falsch, geraet => Assert.Null(Pruefe(geraet, stelle)));
    }

    [Fact]
    public void KaputteUebergrosseOderAndersKodierteZertifikate_WerdenOhneAusnahmeAbgelehnt()
    {
        var gut = Blatt(_kunde.BeitrittUser).Der;
        var pem = Encoding.ASCII.GetBytes(PemEncoding.Write("CERTIFICATE", gut));
        byte[][] schlecht = [[], [0x30], new byte[500], gut[..^1], [.. gut, 0], pem, [.. gut, .. new byte[Ausweis.MaxZertifikat]]];

        Assert.NotNull(AusweisPruefer.Pruefe(new Ausweis(gut, _kunde.BeitrittUser.Der), _kunde.Anker));
        Assert.All(schlecht, der => Assert.Null(AusweisPruefer.Pruefe(new Ausweis(der, _kunde.BeitrittUser.Der), _kunde.Anker)));
        Assert.All(schlecht, der => Assert.Null(AusweisPruefer.Pruefe(new Ausweis(gut, der), _kunde.Anker)));
    }

    /// <summary>
    /// Aus der Signatur (r, s) lässt sich ohne Schlüssel (r, n − s) berechnen. Das Zertifikat bleibt gültig, hat aber
    /// einen anderen Hash; eine Sperre nach Zertifikats-Hash wäre damit umgangen.
    /// </summary>
    [Fact]
    public void UmgeformteZertifikatssignatur_UmgehtDieSperreNicht()
    {
        var admin = _kunde.Geraet(Role.Admin);
        var umgeformt = new Ausweis(SpiegleSignatur(admin.Ausweis.Geraet), admin.Ausweis.Zwischenstelle);
        Assert.False(umgeformt.Geraet.Span.SequenceEqual(admin.Ausweis.Geraet.Span));

        var bytes = _kunde.SigniereRoh(UmschlagArt.Konfiguration, admin.Schluessel, umgeformt);

        Assert.Null(UmschlagPruefer.Pruefe(bytes, UmschlagArt.Konfiguration, _kunde.Liste(), null).Grund);
        Assert.Equal(
            Ablehnungsgrund.AusweisGesperrt,
            UmschlagPruefer.Pruefe(bytes, UmschlagArt.Konfiguration, _kunde.Liste(ausweise: [admin.Fingerabdruck]), null).Grund);
    }

    [Fact]
    public void Anker_NimmtNurEineSelbstSignierteWurzel()
    {
        var gruppe = Guid.NewGuid();

        Assert.Throws<CryptographicException>(() => Vertrauensanker.Lade(gruppe, _kunde.BeitrittAdmin.Der));
        Assert.Throws<CryptographicException>(() => Vertrauensanker.Lade(gruppe, Blatt(_kunde.BeitrittUser).Der));
        Assert.ThrowsAny<CryptographicException>(() => Vertrauensanker.Lade(gruppe, [1, 2, 3]));
        Assert.Throws<ArgumentException>(() => Vertrauensanker.Lade(Guid.Empty, _kunde.Wurzel.Der));
    }

    [Fact]
    public void Aussteller_VerweigertUnpassendenBeitrittsschluessel()
    {
        using var geraet = ECDsa.Create(ECCurve.NamedCurves.nistP256);

        Assert.Throws<CryptographicException>(() => AusweisAussteller.StelleAus(
            _kunde.Anker, _kunde.BeitrittAdmin.Der, _kunde.BeitrittUser.Schluessel, geraet, Guid.NewGuid()));
        Assert.Throws<ArgumentException>(() => AusweisAussteller.StelleAus(
            _kunde.Anker, _kunde.BeitrittUser.Der, _kunde.BeitrittUser.Schluessel, geraet, Guid.Empty));
    }

    private static byte[] SpiegleSignatur(ReadOnlyMemory<byte> zertifikat)
    {
        var ordnungP256 = BigInteger.Parse("0FFFFFFFF00000000FFFFFFFFFFFFFFFFBCE6FAADA7179E84F3B9CAC2FC632551", System.Globalization.NumberStyles.HexNumber);
        var teile = new AsnReader(zertifikat, AsnEncodingRules.DER).ReadSequence();
        var inhalt = teile.ReadEncodedValue();
        var verfahren = teile.ReadEncodedValue();
        var werte = new AsnReader(teile.ReadBitString(out _), AsnEncodingRules.DER).ReadSequence();
        var r = werte.ReadInteger();
        var s = werte.ReadInteger();

        var signatur = new AsnWriter(AsnEncodingRules.DER);
        using (signatur.PushSequence())
        {
            signatur.WriteInteger(r);
            signatur.WriteInteger(ordnungP256 - s);
        }

        var ziel = new AsnWriter(AsnEncodingRules.DER);
        using (ziel.PushSequence())
        {
            ziel.WriteEncodedValue(inhalt.Span);
            ziel.WriteEncodedValue(verfahren.Span);
            ziel.WriteBitString(signatur.Encode());
        }

        return ziel.Encode();
    }
}
