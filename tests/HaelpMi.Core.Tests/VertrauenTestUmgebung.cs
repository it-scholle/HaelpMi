using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using HaelpMi.Core.Models;
using HaelpMi.Core.Vertrauen;
using Xunit;

namespace HaelpMi.Core.Tests;

/// <summary>Kundengruppe mit Wegwerfschlüsseln: Wurzel, beide Beitrittsschlüssel und beliebig viele Geräte.</summary>
internal sealed class VertrauenTestUmgebung
{
    private static readonly DateTimeOffset Von = new(2000, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Bis = new(2100, 1, 1, 0, 0, 0, TimeSpan.Zero);

    public VertrauenTestUmgebung(Guid? kundengruppe = null)
    {
        Wurzel = Stelle.Erzeuge("CN=Testwurzel", null);
        BeitrittAdmin = Zwischenstelle(Role.Admin);
        BeitrittUser = Zwischenstelle(Role.User);
        Anker = Vertrauensanker.Lade(kundengruppe ?? Guid.NewGuid(), Wurzel.Der);
    }

    public Stelle Wurzel { get; }

    public Stelle BeitrittAdmin { get; }

    public Stelle BeitrittUser { get; }

    public Vertrauensanker Anker { get; }

    public Stelle Zwischenstelle(Role rolle) => Stelle.Erzeuge("CN=Beitritt " + rolle + " " + Guid.NewGuid(), Wurzel, rolle: rolle);

    public TestGeraet Geraet(Role rolle, Guid? id = null, Stelle? beitritt = null)
    {
        var aussteller = beitritt ?? (rolle == Role.Admin ? BeitrittAdmin : BeitrittUser);
        var schluessel = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var geraeteId = id ?? Guid.NewGuid();
        return new TestGeraet(
            geraeteId, schluessel, AusweisAussteller.StelleAus(Anker, aussteller.Der, aussteller.Schluessel, schluessel, geraeteId));
    }

    public byte[] Signiere(UmschlagArt art, TestGeraet geraet, string inhalt = "{}") =>
        new UmschlagErsteller(Anker, geraet).Erstelle(art, Encoding.UTF8.GetBytes(inhalt), geraet.Ausweis);

    /// <summary>Signiert ohne die Schutzprüfungen des Erstellers, wie es ein Angreifer mit eigenem Programm täte.</summary>
    public byte[] SigniereRoh(UmschlagArt art, ECDsa schluessel, Ausweis? ausweis, string inhalt = "{}", Guid? kundengruppe = null) =>
        Umschlag(UmschlagFormat.SchreibeSigniertenTeil(art, kundengruppe ?? Anker.Kundengruppe, Encoding.UTF8.GetBytes(inhalt)), schluessel, ausweis);

    public static byte[] Umschlag(byte[] signierterTeil, ECDsa schluessel, Ausweis? ausweis) =>
        UmschlagFormat.Schreibe(signierterTeil, ausweis, schluessel.SignData(
            signierterTeil, HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation));

    public byte[] ListeRoh(string json) => SigniereRoh(UmschlagArt.Vertrauensliste, Wurzel.Schluessel, null, json);

    public byte[] ListeBytes(
        long nummer = 1, long epoche = 1, Fingerabdruck[]? ausweise = null, Fingerabdruck[]? beitritt = null, Fingerabdruck[]? admins = null) =>
        ListeRoh(JsonSerializer.Serialize(new
        {
            nummer,
            epoche,
            gesperrteAusweise = Texte(ausweise),
            gesperrteBeitrittsschluessel = Texte(beitritt),
            gueltigeAdminAusweise = Texte(admins),
        }));

    public Vertrauensliste Liste(
        long nummer = 1, long epoche = 1, Fingerabdruck[]? ausweise = null, Fingerabdruck[]? beitritt = null, Fingerabdruck[]? admins = null)
    {
        var ergebnis = Vertrauensliste.Pruefe(ListeBytes(nummer, epoche, ausweise, beitritt, admins), Anker, null);
        Assert.Null(ergebnis.Grund);
        return ergebnis.Wert!;
    }

    private static string[] Texte(Fingerabdruck[]? werte) => (werte ?? []).Select(w => w.ToString()).ToArray();

    internal sealed record Stelle(byte[] Der, ECDsa Schluessel)
    {
        public Fingerabdruck Fingerabdruck => OeffentlicherSchluessel.Aus(Schluessel.ExportSubjectPublicKeyInfo()).Fingerabdruck;

        /// <summary>Frei formbares Zertifikat; die Vorgaben ergeben eine gültige Wurzel bzw. Zwischenstelle.</summary>
        public static Stelle Erzeuge(
            string name, Stelle? aussteller, bool ca = true, int? pfad = null, Role? rolle = null, byte[]? rollenWert = null,
            DateTimeOffset? von = null, DateTimeOffset? bis = null, ECDsa? schluessel = null, X509Extension? zusatz = null,
            HashAlgorithmName? hash = null, X509KeyUsageFlags? nutzung = null)
        {
            var key = schluessel ?? ECDsa.Create(ECCurve.NamedCurves.nistP256);
            var verfahren = hash ?? HashAlgorithmName.SHA256;
            var antrag = new CertificateRequest(name, key, verfahren);
            var pfadlaenge = pfad ?? (ca && aussteller is not null ? 0 : null);
            antrag.CertificateExtensions.Add(new X509BasicConstraintsExtension(ca, pfadlaenge is >= 0, Math.Max(pfadlaenge ?? 0, 0), true));
            antrag.CertificateExtensions.Add(new X509KeyUsageExtension(
                nutzung ?? (ca ? X509KeyUsageFlags.KeyCertSign : X509KeyUsageFlags.DigitalSignature), true));
            if (rollenWert is not null || rolle is not null)
            {
                antrag.CertificateExtensions.Add(new X509Extension(
                    AusweisFormat.RollenOid, rollenWert ?? AusweisFormat.RollenWert(rolle!.Value), false));
            }

            if (zusatz is not null)
            {
                antrag.CertificateExtensions.Add(zusatz);
            }

            // Die Überladung mit Signaturgenerator prüft den Aussteller nicht; sonst ließen sich die Angriffe nicht bauen.
            using var ausstellerZertifikat = aussteller is null ? null : X509CertificateLoader.LoadCertificate(aussteller.Der);
            using var zertifikat = antrag.Create(
                ausstellerZertifikat?.SubjectName ?? antrag.SubjectName,
                X509SignatureGenerator.CreateForECDsa(aussteller?.Schluessel ?? key),
                von ?? Von, bis ?? Bis, [0x40, .. RandomNumberGenerator.GetBytes(12)]);
            return new Stelle(zertifikat.RawData, key);
        }
    }
}

internal sealed class TestGeraet(Guid id, ECDsa schluessel, Ausweis ausweis) : ISchluesselablage
{
    public Guid Id { get; } = id;

    public ECDsa Schluessel { get; } = schluessel;

    public Ausweis Ausweis { get; } = ausweis;

    public List<Schluesselzweck> Geoeffnet { get; } = [];

    public Fingerabdruck Fingerabdruck => OeffentlicherSchluessel.Aus(Schluessel.ExportSubjectPublicKeyInfo()).Fingerabdruck;

    public ECDsa Oeffne(Schluesselzweck zweck)
    {
        Geoeffnet.Add(zweck);
        return ECDsa.Create(Schluessel.ExportParameters(includePrivateParameters: true));
    }
}
