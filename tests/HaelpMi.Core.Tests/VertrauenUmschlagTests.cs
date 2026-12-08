using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using HaelpMi.Core.Models;
using HaelpMi.Core.Vertrauen;
using Xunit;

namespace HaelpMi.Core.Tests;

/// <summary>Angriffe auf den signierten Umschlag. Jeder Fall hat die gültige Nachricht als Gegenprobe im selben Test oder in den ersten Tests.</summary>
public class VertrauenUmschlagTests
{
    private readonly VertrauenTestUmgebung _kunde = new();

    private Ablehnungsgrund? Grund(byte[] bytes, UmschlagArt art = UmschlagArt.Konfiguration, Vertrauensliste? liste = null) =>
        UmschlagPruefer.Pruefe(bytes, art, liste ?? _kunde.Liste(), null).Grund;

    [Theory]
    [InlineData(UmschlagArt.Konfiguration, Role.Admin, Schluesselzweck.Admin)]
    [InlineData(UmschlagArt.Freigabe, Role.Admin, Schluesselzweck.Admin)]
    [InlineData(UmschlagArt.Aktualitaetsantwort, Role.User, Schluesselzweck.Geraet)]
    [InlineData(UmschlagArt.Updatemeldung, Role.User, Schluesselzweck.Geraet)]
    public void GueltigerUmschlag_LiefertOriginalBytesUndUnterzeichner(UmschlagArt art, Role rolle, Schluesselzweck zweck)
    {
        var geraet = _kunde.Geraet(rolle);
        const string inhalt = "{ \"b\":1,  \"a\":\"ü\" }";

        var ergebnis = UmschlagPruefer.Pruefe(_kunde.Signiere(art, geraet, inhalt), art, _kunde.Liste(), null);

        Assert.True(ergebnis.Gueltig, ergebnis.Grund?.ToString());
        Assert.Equal(inhalt, Encoding.UTF8.GetString(ergebnis.Wert.Inhalt.Span));
        Assert.Equal((geraet.Id, rolle, geraet.Fingerabdruck), (ergebnis.Wert.Unterzeichner.GeraeteId, ergebnis.Wert.Unterzeichner.Rolle, ergebnis.Wert.Unterzeichner.Fingerabdruck));
        Assert.False(ergebnis.Wert.Bestaetigt);
        Assert.False(ergebnis.Wert.UnterzeichnerGesperrt);
        Assert.Equal([zweck], geraet.Geoeffnet);
    }

    [Fact]
    public void JedesVeraenderteByte_WirdAbgelehnt()
    {
        var gueltig = _kunde.Signiere(UmschlagArt.Konfiguration, _kunde.Geraet(Role.Admin), "{\"zaehler\":7}");
        var liste = _kunde.Liste();
        Assert.Null(Grund(gueltig, liste: liste));

        List<string> fehler = [];
        for (var i = 0; i < gueltig.Length; i++)
        {
            var veraendert = (byte[])gueltig.Clone();
            veraendert[i] ^= 0x01;
            try
            {
                if (Grund(veraendert, liste: liste) is null)
                {
                    fehler.Add($"Byte {i}: angenommen");
                }
            }
            catch (Exception ex)
            {
                fehler.Add($"Byte {i}: {ex.GetType().Name}");
            }
        }

        Assert.Empty(fehler);
    }

    [Theory]
    [InlineData(0, Ablehnungsgrund.Beschaedigt)]
    [InlineData(1, Ablehnungsgrund.FalscheArt)]
    [InlineData(2, Ablehnungsgrund.UnbekannteFormatversion)]
    [InlineData(3, Ablehnungsgrund.FalscheKundengruppe)]
    [InlineData(4, Ablehnungsgrund.SignaturUngueltig)]
    [InlineData(5, Ablehnungsgrund.AusweisUngueltig)]
    [InlineData(6, Ablehnungsgrund.AusweisUngueltig)]
    [InlineData(7, Ablehnungsgrund.SignaturUngueltig)]
    public void JedesFeldEinzelnVeraendert_WirdMitPassendemGrundAbgelehnt(int feld, Ablehnungsgrund erwartet)
    {
        var bytes = _kunde.Signiere(UmschlagArt.Konfiguration, _kunde.Geraet(Role.Admin), "{\"zaehler\":7}");
        var (anfang, laenge) = Feld(bytes, feld);
        bytes[anfang + laenge - 1] ^= 0x02;

        Assert.Equal(erwartet, Grund(bytes));
    }

    [Fact]
    public void FreigabeAlsKonfigurationUndUmgekehrt_WirdAbgelehnt()
    {
        var admin = _kunde.Geraet(Role.Admin);
        var freigabe = _kunde.Signiere(UmschlagArt.Freigabe, admin);
        Assert.Null(Grund(freigabe, UmschlagArt.Freigabe));

        Assert.Equal(Ablehnungsgrund.FalscheArt, Grund(freigabe));
        Assert.Equal(Ablehnungsgrund.FalscheArt, Grund(_kunde.Signiere(UmschlagArt.Konfiguration, admin), UmschlagArt.Freigabe));

        // Art im Rahmen umgeschrieben, Signatur der Freigabe beibehalten.
        var (anfang, _) = Feld(freigabe, 1);
        BinaryPrimitives.WriteUInt16BigEndian(freigabe.AsSpan(anfang), (ushort)UmschlagArt.Konfiguration);
        Assert.Equal(Ablehnungsgrund.SignaturUngueltig, Grund(freigabe));
    }

    [Fact]
    public void AndereKundengruppe_WirdAbgelehnt_AuchMitDerselbenWurzel()
    {
        var admin = _kunde.Geraet(Role.Admin);
        var fremd = _kunde.SigniereRoh(UmschlagArt.Konfiguration, admin.Schluessel, admin.Ausweis, kundengruppe: Guid.NewGuid());

        Assert.Equal(Ablehnungsgrund.FalscheKundengruppe, Grund(fremd));
    }

    [Fact]
    public void FremdeWurzelMitGleichenNamenUndGleicherKundengruppe_WirdAbgelehnt()
    {
        var angreifer = new VertrauenTestUmgebung(_kunde.Anker.Kundengruppe);
        var bytes = angreifer.Signiere(UmschlagArt.Konfiguration, angreifer.Geraet(Role.Admin));
        Assert.Null(UmschlagPruefer.Pruefe(bytes, UmschlagArt.Konfiguration, angreifer.Liste(), null).Grund);

        Assert.Equal(Ablehnungsgrund.AusweisUngueltig, Grund(bytes));
    }

    [Theory]
    [InlineData(UmschlagArt.Konfiguration, Role.User)]
    [InlineData(UmschlagArt.Freigabe, Role.User)]
    [InlineData(UmschlagArt.Aktualitaetsantwort, Role.Admin)]
    [InlineData(UmschlagArt.Updatemeldung, Role.Admin)]
    public void FalscheRolle_WirdAbgelehntUndGarNichtErstSigniert(UmschlagArt art, Role rolle)
    {
        var geraet = _kunde.Geraet(rolle);

        Assert.Equal(Ablehnungsgrund.FalscheRolle, Grund(_kunde.SigniereRoh(art, geraet.Schluessel, geraet.Ausweis), art));
        Assert.Throws<CryptographicException>(() => _kunde.Signiere(art, geraet));
        Assert.Empty(geraet.Geoeffnet);
    }

    [Fact]
    public void SignaturMitAnderemSchluesselAlsImAusweis_WirdAbgelehnt()
    {
        var admin = _kunde.Geraet(Role.Admin);
        var user = _kunde.Geraet(Role.User);

        Assert.Equal(Ablehnungsgrund.SignaturUngueltig, Grund(_kunde.SigniereRoh(UmschlagArt.Konfiguration, user.Schluessel, admin.Ausweis)));
        Assert.Throws<CryptographicException>(() => new UmschlagErsteller(_kunde.Anker, user).Erstelle(UmschlagArt.Konfiguration, "{}"u8, admin.Ausweis));
    }

    /// <summary>
    /// Mit einem Beitrittsschlüssel lässt sich für den öffentlichen Schlüssel eines anderen Geräts ein echter Ausweis mit
    /// beliebiger Geräte-ID ausstellen. An eine fremde Nachricht gehängt, dürfte er ihr keinen anderen Absender geben.
    /// </summary>
    [Theory]
    [InlineData(UmschlagArt.Konfiguration, Role.Admin)]
    [InlineData(UmschlagArt.Freigabe, Role.Admin)]
    [InlineData(UmschlagArt.Aktualitaetsantwort, Role.User)]
    [InlineData(UmschlagArt.Updatemeldung, Role.User)]
    public void AbsenderAusweisGetauscht_WirdAbgelehnt(UmschlagArt art, Role rolle)
    {
        var opfer = _kunde.Geraet(rolle);
        var beitritt = rolle == Role.Admin ? _kunde.BeitrittAdmin : _kunde.BeitrittUser;
        var untergeschoben = AusweisAussteller.StelleAus(_kunde.Anker, beitritt.Der, beitritt.Schluessel, opfer.Schluessel, Guid.NewGuid());
        var echt = _kunde.Signiere(art, opfer);

        Assert.Null(Grund(echt, art));
        Assert.Null(Grund(_kunde.SigniereRoh(art, opfer.Schluessel, untergeschoben), art));
        Assert.Equal(Ablehnungsgrund.SignaturUngueltig, Grund(MitAnderemAusweis(echt, untergeschoben), art));
    }

    [Fact]
    public void ZwischenstelleMitGleichemSchluesselGetauscht_WirdAbgelehnt()
    {
        var alt = _kunde.BeitrittAdmin;
        using var zertifikat = X509CertificateLoader.LoadCertificate(alt.Der);
        var erneuert = VertrauenTestUmgebung.Stelle.Erzeuge(zertifikat.Subject, _kunde.Wurzel, rolle: Role.Admin, schluessel: alt.Schluessel);
        var admin = _kunde.Geraet(Role.Admin);
        var getauscht = admin.Ausweis with { Zwischenstelle = erneuert.Der };

        Assert.Null(Grund(_kunde.SigniereRoh(UmschlagArt.Konfiguration, admin.Schluessel, getauscht)));
        Assert.Equal(Ablehnungsgrund.SignaturUngueltig, Grund(MitAnderemAusweis(_kunde.Signiere(UmschlagArt.Konfiguration, admin), getauscht)));
    }

    [Theory]
    [InlineData("0000000000000000000000000000000000000000000000000000000000000000")]
    [InlineData("FFFFFFFF00000000FFFFFFFFFFFFFFFFBCE6FAADA7179E84F3B9CAC2FC632551")]
    [InlineData("FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF")]
    public void SignaturwerteAusserhalbDesBereichs_WerdenOhneAusnahmeAbgelehnt(string wert)
    {
        var umschlag = _kunde.Signiere(UmschlagArt.Konfiguration, _kunde.Geraet(Role.Admin));
        var liste = _kunde.ListeBytes();
        Convert.FromHexString(wert + wert).CopyTo(umschlag, umschlag.Length - UmschlagFormat.SignaturLaenge);
        Convert.FromHexString(wert + wert).CopyTo(liste, liste.Length - UmschlagFormat.SignaturLaenge);

        Assert.Equal(Ablehnungsgrund.SignaturUngueltig, Grund(umschlag));
        Assert.Equal(Ablehnungsgrund.SignaturUngueltig, Vertrauensliste.Pruefe(liste, _kunde.Anker, null).Grund);
    }

    [Fact]
    public void OhneAusweis_WirdAbgelehnt_AuchMitWurzelsignatur() =>
        Assert.Equal(Ablehnungsgrund.AusweisUngueltig, Grund(_kunde.SigniereRoh(UmschlagArt.Konfiguration, _kunde.Wurzel.Schluessel, null)));

    [Fact]
    public void GesperrterAusweis_WirdAbgelehnt()
    {
        var admin = _kunde.Geraet(Role.Admin);
        var bytes = _kunde.Signiere(UmschlagArt.Konfiguration, admin);
        Assert.Null(Grund(bytes));

        Assert.Equal(Ablehnungsgrund.AusweisGesperrt, Grund(bytes, liste: _kunde.Liste(ausweise: [admin.Fingerabdruck])));
    }

    [Fact]
    public void JedeAbgeschnitteneEingabe_WirdOhneAusnahmeAbgelehnt()
    {
        var gueltig = _kunde.Signiere(UmschlagArt.Konfiguration, _kunde.Geraet(Role.Admin));
        var liste = _kunde.Liste();

        for (var laenge = 0; laenge < gueltig.Length; laenge++)
        {
            Assert.Equal(Ablehnungsgrund.Beschaedigt, Grund(gueltig[..laenge], liste: liste));
        }

        Assert.Equal(Ablehnungsgrund.Beschaedigt, Grund([.. gueltig, 0], liste: liste));
    }

    [Theory]
    [InlineData(UmschlagArt.Konfiguration)]
    [InlineData(UmschlagArt.Freigabe)]
    public void GroessterInhaltGeht_EinByteMehrNicht(UmschlagArt art)
    {
        var admin = _kunde.Geraet(Role.Admin);
        var grenze = UmschlagFormat.MaxInhalt(art);
        Assert.Null(Grund(_kunde.Signiere(art, admin, new string('x', grenze)), art));

        var zuGross = new string('x', grenze + 1);
        Assert.Throws<ArgumentException>(() => _kunde.Signiere(art, admin, zuGross));
        Assert.Equal(Ablehnungsgrund.Beschaedigt, Grund(_kunde.SigniereRoh(art, admin.Schluessel, admin.Ausweis, zuGross), art));
        Assert.Equal(Ablehnungsgrund.ZuGross, Grund(new byte[UmschlagFormat.MaxGesamt(art) + 1], art));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(int.MinValue)]
    [InlineData(int.MaxValue)]
    public void UnsinnigeLaengenangabe_WirdAbgelehnt(int laenge)
    {
        var gueltig = _kunde.Signiere(UmschlagArt.Konfiguration, _kunde.Geraet(Role.Admin));
        for (var feld = 0; feld < 8; feld++)
        {
            var bytes = (byte[])gueltig.Clone();
            BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(Feld(bytes, feld).Anfang - sizeof(int)), laenge);
            Assert.Equal(Ablehnungsgrund.Beschaedigt, Grund(bytes));
        }
    }

    [Fact]
    public void EchtSignierteUnbekannteFormatversion_WirdAbgelehnt()
    {
        var admin = _kunde.Geraet(Role.Admin);
        var signiert = UmschlagFormat.SchreibeSigniertenTeil(UmschlagArt.Konfiguration, _kunde.Anker.Kundengruppe, "{}"u8, admin.Ausweis);
        BinaryPrimitives.WriteUInt16BigEndian(signiert.AsSpan(Feld(signiert, 2).Anfang), 2);

        Assert.Equal(Ablehnungsgrund.UnbekannteFormatversion, Grund(VertrauenTestUmgebung.Umschlag(signiert, admin.Schluessel)));
    }

    [Fact]
    public void NachtraeglichGeaenderterPuffer_AendertDenGeprueftenInhaltNicht()
    {
        var bytes = _kunde.Signiere(UmschlagArt.Konfiguration, _kunde.Geraet(Role.Admin), "echt");
        var ergebnis = UmschlagPruefer.Pruefe(bytes, UmschlagArt.Konfiguration, _kunde.Liste(), null);

        Array.Clear(bytes);

        Assert.Equal("echt", Encoding.UTF8.GetString(ergebnis.Wert!.Inhalt.Span));
    }

    /// <summary>Das Format muss dauerhaft lesbar bleiben; ändert sich dieser Wert, können ältere Geräte nicht mehr prüfen.</summary>
    [Fact]
    public void SignierterTeil_HatFestesByteformat()
    {
        var bytes = UmschlagFormat.SchreibeSigniertenTeil(
            UmschlagArt.Freigabe, Guid.ParseExact("00112233-4455-6677-8899-aabbccddeeff", "D"), "{}"u8,
            new Ausweis(new byte[] { 0xA1, 0xA2 }, new byte[] { 0xB1 }));

        Assert.Equal(
            "00000010" + "4861656C704D692E556D7363686C6167" + "00000002" + "0002" + "00000002" + "0001"
            + "00000010" + "00112233445566778899AABBCCDDEEFF" + "00000002" + "7B7D"
            + "00000002" + "A1A2" + "00000001" + "B1",
            Convert.ToHexString(bytes));
    }

    /// <summary>Ersetzt Ausweis und Zwischenstelle, alle übrigen Bytes samt Signatur bleiben.</summary>
    private static byte[] MitAnderemAusweis(byte[] umschlag, Ausweis ausweis)
    {
        var anfang = Feld(umschlag, 5).Anfang - sizeof(int);
        var signatur = Feld(umschlag, 7).Anfang - sizeof(int);
        return [.. umschlag[..anfang], .. MitLaenge(ausweis.Geraet), .. MitLaenge(ausweis.Zwischenstelle), .. umschlag[signatur..]];
    }

    private static byte[] MitLaenge(ReadOnlyMemory<byte> feld)
    {
        var laenge = new byte[sizeof(int)];
        BinaryPrimitives.WriteInt32BigEndian(laenge, feld.Length);
        return [.. laenge, .. feld.Span];
    }

    private static (int Anfang, int Laenge) Feld(byte[] bytes, int nummer)
    {
        var anfang = 0;
        for (var i = 0; ; i++)
        {
            var laenge = BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(anfang));
            anfang += sizeof(int);
            if (i == nummer)
            {
                return (anfang, laenge);
            }

            anfang += laenge;
        }
    }
}
