using System.Formats.Asn1;
using System.Net;
using System.Net.Sockets;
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
    public void RichtigeSignaturAberFalscherAusstellername_WirdAbgelehnt()
    {
        var falscherName = new Stelle(_kunde.BeitrittAdmin.Der, _kunde.BeitrittUser.Schluessel);
        Assert.NotNull(Pruefe(Blatt(_kunde.BeitrittUser), _kunde.BeitrittUser));
        Assert.Null(Pruefe(Blatt(falscherName), _kunde.BeitrittUser));

        var falscheWurzel = new Stelle(Stelle.Erzeuge("CN=Andere Wurzel", null).Der, _kunde.Wurzel.Schluessel);
        var stelle = Stelle.Erzeuge("CN=Beitritt", falscheWurzel, rolle: Role.User);
        Assert.Null(Pruefe(Blatt(stelle), stelle));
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
            Stelle.Erzeuge("CN=kritische Rolle", _kunde.Wurzel, zusatz: new X509Extension(AusweisFormat.RollenOid, AusweisFormat.RollenWert(Role.User), true)),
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
            Stelle.Erzeuge(Name(), stelle, nutzung: X509KeyUsageFlags.DigitalSignature),
            Stelle.Erzeuge(Name(), stelle, nutzung: X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyCertSign),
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
    public void Anker_BeschaedigteWurzel_MeldetImmerCryptographicException()
    {
        for (var i = 0; i < _kunde.Wurzel.Der.Length; i++)
        {
            foreach (var maske in new byte[] { 0x01, 0x80, 0xFF })
            {
                var beschaedigt = (byte[])_kunde.Wurzel.Der.Clone();
                beschaedigt[i] ^= maske;
                Assert.ThrowsAny<CryptographicException>(() => Vertrauensanker.Lade(_kunde.Anker.Kundengruppe, beschaedigt));
            }
        }
    }

    [Fact]
    public void Anker_VerlangtEchteSelbstsignaturUndPlatzFuerEineZwischenstelle()
    {
        var fremd = Stelle.Erzeuge("CN=Testwurzel", null);

        Assert.Throws<CryptographicException>(() => Vertrauensanker.Lade(
            Guid.NewGuid(), Stelle.Erzeuge("CN=Testwurzel", fremd, pfad: -1).Der));
        Assert.Throws<CryptographicException>(() => Vertrauensanker.Lade(Guid.NewGuid(), Stelle.Erzeuge("CN=Testwurzel", null, pfad: 0).Der));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SchluesselpunktNebenDerKurve_WirdOhneAusnahmeAbgelehnt(bool nullpunkt)
    {
        var gut = _kunde.Geraet(Role.User);
        var punkt = gut.Schluessel.ExportSubjectPublicKeyInfo()[^64..];
        var falsch = nullpunkt ? new byte[64] : [.. punkt[..^1], (byte)(punkt[^1] ^ 1)];
        var der = AendereUndSigniere(gut.Ausweis.Geraet, _kunde.BeitrittUser.Schluessel, tbs => Ersetze(tbs, punkt, falsch));
        var ausweis = new Ausweis(der, gut.Ausweis.Zwischenstelle);

        Assert.Equal(
            Ablehnungsgrund.AusweisUngueltig,
            UmschlagPruefer.Pruefe(
                _kunde.SigniereRoh(UmschlagArt.Updatemeldung, gut.Schluessel, ausweis), UmschlagArt.Updatemeldung, _kunde.Liste(), null).Grund);
    }

    /// <summary>Wer einen Beitrittsschlüssel hat, kann beliebigen Unsinn gültig signieren; auch der darf keine Ausnahme auslösen.</summary>
    [Theory]
    [InlineData(0x01)]
    [InlineData(0x80)]
    [InlineData(0xFF)]
    public void JedesVeraenderteByteImNeuSigniertenAusweis_LoestKeineAusnahmeUndKeineAdminRolleAus(byte maske)
    {
        var geraet = Stelle.Erzeuge(Name(), _kunde.BeitrittUser, ca: false, rolle: Role.Admin);
        var laenge = new AsnReader(geraet.Der, AsnEncodingRules.DER).ReadSequence().ReadEncodedValue().Length;
        List<string> fehler = [];
        for (var i = 0; i < laenge; i++)
        {
            var der = AendereUndSigniere(geraet.Der, _kunde.BeitrittUser.Schluessel, tbs =>
            {
                tbs[i] ^= maske;
                return tbs;
            }, pruefeKodierung: false);
            try
            {
                if (AusweisPruefer.Pruefe(new Ausweis(der, _kunde.BeitrittUser.Der), _kunde.Anker) is { Rolle: not Role.User })
                {
                    fehler.Add($"Byte {i}: falsche Rolle");
                }
            }
            catch (Exception ex)
            {
                fehler.Add($"Byte {i}: {ex.GetType().Name}");
            }
        }

        Assert.Empty(fehler);
    }

    [Fact]
    public void SignaturwertOhneFuehrendeNull_WirdAbgelehnt()
    {
        // Etwa jede zweite Signatur hat ein r mit gesetztem höchstem Bit; nur dort lässt sich die führende Null weglassen.
        byte[] inhalt, verfahren, signatur;
        do
        {
            var teile = new AsnReader(_kunde.Geraet(Role.User).Ausweis.Geraet, AsnEncodingRules.DER).ReadSequence();
            inhalt = teile.ReadEncodedValue().ToArray();
            verfahren = teile.ReadEncodedValue().ToArray();
            signatur = teile.ReadBitString(out _);
        }
        while (signatur[3] != 33);

        byte[] ohneNull = [0x30, (byte)(signatur[1] - 1), 0x02, 32, .. signatur[5..]];
        var ausweis = new Ausweis(Huelle(inhalt, verfahren, ohneNull), _kunde.BeitrittUser.Der);

        Assert.NotNull(AusweisPruefer.Pruefe(ausweis with { Geraet = Huelle(inhalt, verfahren, signatur) }, _kunde.Anker));
        Assert.Throws<CryptographicException>(() => Zertifikate.ZerlegeStreng(ausweis.Geraet));
        Assert.Null(AusweisPruefer.Pruefe(ausweis, _kunde.Anker));
    }

    [Fact]
    public void AndereKodierungDerGeraeteId_WirdAbgelehnt()
    {
        var gut = _kunde.Geraet(Role.User);
        var id = Encoding.ASCII.GetBytes(gut.Id.ToString("D"));
        byte[] MitTyp(byte typ) => AendereUndSigniere(
            gut.Ausweis.Geraet, _kunde.BeitrittUser.Schluessel, tbs => Ersetze(tbs, [0x13, 36, .. id], [typ, 36, .. id]));

        Assert.NotNull(AusweisPruefer.Pruefe(new Ausweis(MitTyp(0x13), gut.Ausweis.Zwischenstelle), _kunde.Anker));
        Assert.Null(AusweisPruefer.Pruefe(new Ausweis(MitTyp(0x0C), gut.Ausweis.Zwischenstelle), _kunde.Anker));
    }

    [Theory]
    [InlineData(AusweisFormat.RollenOid)]
    [InlineData(AusweisFormat.BasicConstraintsOid)]
    [InlineData(AusweisFormat.KeyUsageOid)]
    public void DoppelteErweiterungDerZwischenstelle_WirdAbgelehnt(string oid)
    {
        // CertificateRequest verweigert doppelte Erweiterungen; deshalb zuerst mit gleich langer Platzhalter-OID bauen.
        var platzhalter = oid[..^1] + (oid[^1] == '1' ? '2' : '1');
        using var vorlage = X509CertificateLoader.LoadCertificate(_kunde.BeitrittUser.Der);
        var original = vorlage.Extensions.Single(e => e.Oid!.Value == oid);
        var stelle = Stelle.Erzeuge(
            "CN=doppelt", _kunde.Wurzel, rolle: Role.User, zusatz: new X509Extension(platzhalter, original.RawData, critical: false));
        var doppelt = stelle with
        {
            Der = AendereUndSigniere(stelle.Der, _kunde.Wurzel.Schluessel, tbs => Ersetze(tbs, OidBytes(platzhalter), OidBytes(oid))),
        };

        Assert.NotNull(Pruefe(Blatt(stelle), stelle));
        Assert.Null(Pruefe(Blatt(doppelt), doppelt));
    }

    [Fact]
    public async Task PruefungRuftNichtsAusDemNetzAb()
    {
        using var lauscher = new TcpListener(IPAddress.Loopback, 0);
        lauscher.Start();
        var verbindung = lauscher.AcceptTcpClientAsync();
        var adresse = $"http://127.0.0.1:{((IPEndPoint)lauscher.LocalEndpoint).Port}/{Guid.NewGuid():N}.cer";
        var aia = new X509AuthorityInformationAccessExtension(null, [adresse]);
        var fremdeWurzel = Stelle.Erzeuge("CN=Fremde Wurzel " + Guid.NewGuid(), null);
        var fremd = Stelle.Erzeuge("CN=Fremd", fremdeWurzel, rolle: Role.User, zusatz: aia);
        var eigene = Stelle.Erzeuge("CN=Eigene", _kunde.Wurzel, rolle: Role.User, zusatz: aia);

        Assert.Null(Pruefe(Stelle.Erzeuge(Name(), fremd, ca: false, zusatz: aia), fremd));
        Assert.NotNull(Pruefe(Stelle.Erzeuge(Name(), eigene, ca: false, zusatz: aia), eigene));

        await Task.WhenAny(verbindung, Task.Delay(500));
        Assert.False(verbindung.IsCompleted, "Die Prüfung hat eine Netzadresse aus dem Zertifikat abgerufen.");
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

    private static byte[] OidBytes(string oid)
    {
        var ziel = new AsnWriter(AsnEncodingRules.DER);
        ziel.WriteObjectIdentifier(oid);
        return ziel.Encode();
    }

    private static byte[] Ersetze(byte[] daten, byte[] alt, byte[] neu)
    {
        Assert.Equal(alt.Length, neu.Length);
        var stelle = daten.AsSpan().IndexOf(alt);
        Assert.True(stelle >= 0);
        neu.CopyTo(daten, stelle);
        return daten;
    }

    /// <summary>Verändert den signierten Teil und signiert ihn neu, wie es der Inhaber des Ausstellerschlüssels könnte.</summary>
    private static byte[] AendereUndSigniere(ReadOnlyMemory<byte> zertifikat, ECDsa aussteller, Func<byte[], byte[]> aendere, bool pruefeKodierung = true)
    {
        var teile = new AsnReader(zertifikat, AsnEncodingRules.DER).ReadSequence();
        var inhalt = aendere(teile.ReadEncodedValue().ToArray());
        var verfahren = teile.ReadEncodedValue();
        if (!pruefeKodierung)
        {
            // AsnWriter nimmt nur wohlgeformte Werte an; die Längen der Hülle stimmen hier von Hand.
            var signatur = aussteller.SignData(inhalt, HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence);
            byte[] rest = [.. inhalt, .. verfahren.Span, 0x03, (byte)(signatur.Length + 1), 0, .. signatur];
            return [0x30, 0x82, (byte)(rest.Length >> 8), (byte)rest.Length, .. rest];
        }

        return Huelle(inhalt, verfahren.Span, aussteller.SignData(inhalt, HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence));
    }

    private static byte[] Huelle(ReadOnlySpan<byte> inhalt, ReadOnlySpan<byte> verfahren, ReadOnlySpan<byte> signatur)
    {
        var ziel = new AsnWriter(AsnEncodingRules.DER);
        using (ziel.PushSequence())
        {
            ziel.WriteEncodedValue(inhalt);
            ziel.WriteEncodedValue(verfahren);
            ziel.WriteBitString(signatur);
        }

        return ziel.Encode();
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

        return Huelle(inhalt.Span, verfahren.Span, signatur.Encode());
    }
}
