using System.Runtime.InteropServices;
using System.Security.Cryptography;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Crypto.Signers;

namespace HaelpMi.Core.Updates;

public enum UpdateAblehnung
{
    /// <summary>Datei beschädigt, abgeschnitten, zu groß, verlängert oder in unbekannter Formatversion.</summary>
    Beschaedigt,

    /// <summary>Keine Signatur stammt von einem bekannten Anbieterschlüssel, oder keine stimmt.</summary>
    SignaturUngueltig,

    /// <summary>Nur Schlüssel haben unterschrieben, die ein späteres Update gesperrt hat.</summary>
    SchluesselGesperrt,

    FalschesProdukt,
    VersionUngueltig,
    FalscheArchitektur,

    /// <summary>Ein Testpaket darf nie auf ein Produktivgerät.</summary>
    TestpaketAufProduktivgeraet,

    /// <summary>Gleiche oder niedrigere Version als die installierte (Downgrade, Wiederholung).</summary>
    VersionNichtNeuer,

    /// <summary>Die installierte Version ist älter als die kleinste Ausgangsversion; erst die Brückenversion holen.</summary>
    AusgangsversionZuAlt,

    /// <summary>Größe oder Hash des Pakets passen nicht zum Manifest.</summary>
    PaketVeraendert,
}

/// <summary>Entweder ein geprüftes Manifest oder ein Ablehnungsgrund, nie beides.</summary>
public sealed class UpdatePruefung
{
    private UpdatePruefung(UpdateManifest? manifest, UpdateAblehnung? grund)
    {
        Manifest = manifest;
        Grund = grund;
    }

    public UpdateManifest? Manifest { get; }

    public UpdateAblehnung? Grund { get; }

    public bool Gueltig => Manifest is not null;

    internal static UpdatePruefung Ok(UpdateManifest manifest) => new(manifest, null);

    internal static UpdatePruefung Abgelehnt(UpdateAblehnung grund) => new(null, grund);
}

/// <param name="InstallierteVersion">Dreiteilig, z. B. <c>0.48.28</c>.</param>
/// <param name="IstTestgeraet">Aus <c>deployment.json</c> (<c>IsTestInstaller</c>).</param>
public sealed record UpdateGeraet(UpdateArchitektur Architektur, bool IstTestgeraet, string InstallierteVersion)
{
    /// <summary>Architektur des laufenden Prozesses (also der installierten Programmdateien); x64 oder ARM64.</summary>
    public static UpdateArchitektur AktuelleArchitektur() =>
        RuntimeInformation.ProcessArchitecture == Architecture.Arm64 ? UpdateArchitektur.Arm64 : UpdateArchitektur.X64;
}

/// <summary>
/// Prüft ein Update-Manifest und sein Paket, bevor irgendetwas daraus ausgeführt wird. Die Reihenfolge schützt die
/// teuren Schritte: erst Rahmen und Signatur, dann Eignung für dieses Gerät, zuletzt der Hash über das ganze Paket.
/// Die Freigabe durch einen Admin des Kunden prüft ein anderer Baustein (Arbeitspaket 6).
/// </summary>
public static class UpdateManifestPruefer
{
    /// <summary>Alles prüfen, mit den im Programm eingebauten Anbieterschlüsseln.</summary>
    public static UpdatePruefung Pruefe(ReadOnlyMemory<byte> manifestDatei, Stream paket, UpdateGeraet geraet) =>
        Pruefe(manifestDatei, paket, geraet, Anbieterschluesselsatz.Eingebaut);

    public static UpdatePruefung Pruefe(ReadOnlyMemory<byte> manifestDatei, Stream paket, UpdateGeraet geraet, Anbieterschluesselsatz schluessel)
    {
        var manifest = PruefeEchtheit(manifestDatei, schluessel);
        if (!manifest.Gueltig)
        {
            return manifest;
        }
        var passt = PruefeFuerGeraet(manifest.Manifest, geraet);
        return passt.Gueltig ? PruefePaket(manifest.Manifest, paket) : passt;
    }

    /// <summary>Rahmen und Signatur. Ein Manifest, das hier besteht, ist vom Anbieter, sagt aber noch nichts über dieses Gerät.</summary>
    public static UpdatePruefung PruefeEchtheit(ReadOnlyMemory<byte> manifestDatei, Anbieterschluesselsatz schluessel)
    {
        if (UpdateManifestFormat.Lese(manifestDatei) is not { } gelesen)
        {
            return UpdatePruefung.Abgelehnt(UpdateAblehnung.Beschaedigt);
        }

        var gesperrtGesehen = false;
        foreach (var signatur in gelesen.Signaturen)
        {
            var bekannt = schluessel.Schluessel.FirstOrDefault(k => k.Kennung.AsSpan().SequenceEqual(signatur.Schluesselkennung));
            if (bekannt is null)
            {
                continue;
            }
            if (bekannt.NurTestkanal && gelesen.Manifest.Kanal != UpdateKanal.Test)
            {
                continue;
            }
            if (schluessel.IstGesperrt(bekannt))
            {
                gesperrtGesehen = true;
                continue;
            }
            if (Ed25519Gueltig(bekannt.Oeffentlich, gelesen.SignierterTeil.Span, signatur.Signatur))
            {
                return UpdatePruefung.Ok(gelesen.Manifest);
            }
        }
        return UpdatePruefung.Abgelehnt(gesperrtGesehen ? UpdateAblehnung.SchluesselGesperrt : UpdateAblehnung.SignaturUngueltig);
    }

    /// <summary>Produkt, Architektur, Kanal und Versionen gegen dieses Gerät. Das Manifest muss bereits echt sein.</summary>
    public static UpdatePruefung PruefeFuerGeraet(UpdateManifest manifest, UpdateGeraet geraet)
    {
        if (manifest.Produkt != UpdateManifest.ProduktName)
        {
            return UpdatePruefung.Abgelehnt(UpdateAblehnung.FalschesProdukt);
        }
        if (!Programmversion.TryParse(manifest.Version, out var neu) || !Programmversion.TryParse(manifest.KleinsteAusgangsversion, out var ausgang)
            || !Programmversion.TryParse(geraet.InstallierteVersion, out var installiert))
        {
            return UpdatePruefung.Abgelehnt(UpdateAblehnung.VersionUngueltig);
        }
        if (manifest.Architektur != geraet.Architektur)
        {
            return UpdatePruefung.Abgelehnt(UpdateAblehnung.FalscheArchitektur);
        }
        if (manifest.Kanal == UpdateKanal.Test && !geraet.IstTestgeraet)
        {
            return UpdatePruefung.Abgelehnt(UpdateAblehnung.TestpaketAufProduktivgeraet);
        }
        if (neu.CompareTo(installiert) <= 0)
        {
            return UpdatePruefung.Abgelehnt(UpdateAblehnung.VersionNichtNeuer);
        }
        if (installiert.CompareTo(ausgang) < 0)
        {
            return UpdatePruefung.Abgelehnt(UpdateAblehnung.AusgangsversionZuAlt);
        }
        return UpdatePruefung.Ok(manifest);
    }

    /// <summary>Größe und SHA-256 des Pakets. Das Paket wird gestreamt, nicht ganz in den Speicher geladen.</summary>
    public static UpdatePruefung PruefePaket(UpdateManifest manifest, Stream paket)
    {
        if (!paket.CanSeek || paket.Length != manifest.Groesse)
        {
            return UpdatePruefung.Abgelehnt(UpdateAblehnung.PaketVeraendert);
        }
        paket.Position = 0;
        var hash = SHA256.HashData(paket);
        return CryptographicOperations.FixedTimeEquals(hash, manifest.PaketSha256)
            ? UpdatePruefung.Ok(manifest)
            : UpdatePruefung.Abgelehnt(UpdateAblehnung.PaketVeraendert);
    }

    private static bool Ed25519Gueltig(byte[] oeffentlich, ReadOnlySpan<byte> nachricht, byte[] signatur)
    {
        var pruefer = new Ed25519Signer();
        pruefer.Init(false, new Ed25519PublicKeyParameters(oeffentlich, 0));
        pruefer.BlockUpdate(nachricht.ToArray(), 0, nachricht.Length);
        return pruefer.VerifySignature(signatur);
    }
}

/// <summary>Dreiteilige Programmversion „HAUPT.NEBEN.FIX“, wie sie <c>Directory.Build.props</c> und die Registry führen.</summary>
internal readonly record struct Programmversion(int Haupt, int Neben, int Fix) : IComparable<Programmversion>
{
    public static bool TryParse(string text, out Programmversion version)
    {
        version = default;
        var teile = text.Split('.');
        if (teile.Length != 3 || teile.Any(t => t.Length is 0 or > 5 || !t.All(char.IsAsciiDigit)))
        {
            return false;
        }
        version = new Programmversion(int.Parse(teile[0]), int.Parse(teile[1]), int.Parse(teile[2]));
        return true;
    }

    public int CompareTo(Programmversion andere) =>
        (Haupt, Neben, Fix).CompareTo((andere.Haupt, andere.Neben, andere.Fix));
}
