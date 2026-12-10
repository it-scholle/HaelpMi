using System.Security.Cryptography;
using HaelpMi.Core.Updates;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Crypto.Signers;
using Xunit;

namespace HaelpMi.Core.Tests;

/// <summary>
/// Die Wegwerf-Anbieterschlüssel der E2E-Läufe gelten nur in Test-Installern und nur für den Kanal Test.
/// Ein Kunden- oder Release-Installer lehnt ein damit signiertes Paket ab.
/// </summary>
public class TestAnbieterSchluesselTests
{
    private static readonly byte[] Paket = [.. Enumerable.Range(0, 3000).Select(i => (byte)(i * 13 + 5))];
    private static readonly Ed25519PrivateKeyParameters TestPrivat = new(SHA256.HashData("test-anbieter-1"u8.ToArray()), 0);
    private static readonly string TestOeffentlich = Convert.ToBase64String(TestPrivat.GeneratePublicKey().GetEncoded());

    private static byte[] Signiert(UpdateKanal kanal)
    {
        var manifest = new UpdateManifest(UpdateManifest.ProduktName, "1.0.1", "1.0.0", UpdateArchitektur.X64, kanal, Paket.Length, SHA256.HashData(Paket));
        var signierer = new Ed25519Signer();
        signierer.Init(true, TestPrivat);
        var teil = UpdateManifestFormat.SignierterTeil(manifest);
        signierer.BlockUpdate(teil, 0, teil.Length);
        var signatur = new ManifestSignatur(UpdateManifestFormat.KennungVon(TestPrivat.GeneratePublicKey().GetEncoded()), signierer.GenerateSignature());
        return UpdateManifestFormat.Schreibe(manifest, [signatur]);
    }

    private static UpdatePruefung Pruefe(byte[] datei, bool testGeraet, Anbieterschluesselsatz satz) =>
        UpdateManifestPruefer.Pruefe(datei, new MemoryStream(Paket), new UpdateGeraet(UpdateArchitektur.X64, testGeraet, "1.0.0"), satz);

    [Fact]
    public void TestInstaller_NimmtTestkanalPaketMitTestschluesselAn()
    {
        var satz = Anbieterschluesselsatz.Fuer(true, [TestOeffentlich]);

        Assert.True(Pruefe(Signiert(UpdateKanal.Test), testGeraet: true, satz).Gueltig);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void KundenInstaller_LehntPaketMitTestschluesselAb_AuchWennDieListeEingetragenIst(bool testschluesselInDatei)
    {
        var satz = Anbieterschluesselsatz.Fuer(false, testschluesselInDatei ? [TestOeffentlich] : null);

        var ergebnis = Pruefe(Signiert(UpdateKanal.Test), testGeraet: false, satz);

        Assert.False(ergebnis.Gueltig);
        Assert.Equal(UpdateAblehnung.SignaturUngueltig, ergebnis.Grund);
    }

    [Fact]
    public void KundenInstaller_LehntAuchEinProduktivPaketMitTestschluesselAb()
    {
        var satz = Anbieterschluesselsatz.Fuer(false, [TestOeffentlich]);

        Assert.Equal(UpdateAblehnung.SignaturUngueltig, Pruefe(Signiert(UpdateKanal.Produktiv), testGeraet: false, satz).Grund);
    }

    [Fact]
    public void TestInstaller_LehntProduktivPaketMitTestschluesselAb()
    {
        var satz = Anbieterschluesselsatz.Fuer(true, [TestOeffentlich]);

        Assert.Equal(UpdateAblehnung.SignaturUngueltig, Pruefe(Signiert(UpdateKanal.Produktiv), testGeraet: true, satz).Grund);
    }

    [Fact]
    public void KundenInstaller_HatNurDieEingebautenSchluessel()
    {
        Assert.Same(Anbieterschluesselsatz.Eingebaut, Anbieterschluesselsatz.Fuer(false, [TestOeffentlich]));
    }

    [Fact]
    public void UngueltigerTestschluessel_WirdGemeldetStattIgnoriert()
    {
        Assert.Throws<FormatException>(() => Anbieterschluesselsatz.Fuer(true, ["AAAA"]));
    }
}
