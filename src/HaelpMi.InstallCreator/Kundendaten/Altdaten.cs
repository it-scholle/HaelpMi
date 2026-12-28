using System.IO;
using System.Security.Cryptography;
using System.Text.Json;

namespace HaelpMi.InstallCreator.Kundendaten;

/// <param name="Pruefsumme">SHA-256 beim Einlesen; gelöscht wird nur, was seitdem unverändert ist.</param>
internal sealed record AltdatenDatei(string Pfad, byte[] Pruefsumme)
{
    /// <summary>Der Inhalt ist schon vernichtet, nur das Löschen steht noch aus.</summary>
    public bool Ueberschrieben { get; set; }
}

/// <summary>Meldung ist für die Oberfläche bestimmt und nennt Datei und Stelle, nie deren Inhalt.</summary>
internal sealed class AltdatenException(string meldung) : Exception(meldung);

/// <summary>Die Klartext-Dateien des InstallCreators bis Version 0.48.</summary>
internal sealed class Altdaten
{
    public const string KundenDatei = "kundenregister.json";
    public const string TestKundenDatei = "test-kundenregister.json";
    public const string LizenzenDatei = "lizenzregister.json";
    public const string SchluesselDatei = "lizenzschluesselpaare.json";
    public const string ZaehlerDatei = "next-customer-number.txt";

    public static string StandardOrdner => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HaelpMi.InstallCreator");

    public List<AltdatenDatei> Dateien { get; } = [];
    public List<CustomerRegistryEntry> Kunden { get; private set; } = [];
    public List<CustomerRegistryEntry> TestKunden { get; private set; } = [];
    public List<LicenseRegistryEntry> Lizenzen { get; private set; } = [];
    public List<LicenseKeyPairEntry> Schluesselpaare { get; private set; } = [];
    public int? Zaehler { get; private set; }

    public static bool Vorhanden(string ordner) =>
        new[] { KundenDatei, TestKundenDatei, LizenzenDatei, SchluesselDatei, ZaehlerDatei }
            .Any(name => File.Exists(Path.Combine(ordner, name)));

    /// <exception cref="AltdatenException">Nichts gefunden oder eine Datei ist nicht vollständig lesbar.</exception>
    public static Altdaten Lesen(string ordner)
    {
        var alt = new Altdaten();
        alt.Kunden = alt.ListeLesen<CustomerRegistryEntry>(ordner, KundenDatei, KundeGueltig);
        alt.TestKunden = alt.ListeLesen<CustomerRegistryEntry>(ordner, TestKundenDatei, KundeGueltig);
        // Einträge aus der Zeit vor den Text-Lizenzschlüsseln haben keinen KeyText.
        alt.Lizenzen = alt.ListeLesen<LicenseRegistryEntry>(ordner, LizenzenDatei, l => l.LizenzId != Guid.Empty && l.CustomerGroupId != Guid.Empty)
            .Select(l => l.KeyText is null ? l with { KeyText = string.Empty } : l).ToList();
        alt.Schluesselpaare = alt.ListeLesen<LicenseKeyPairEntry>(ordner, SchluesselDatei,
            s => s.CustomerGroupId != Guid.Empty && !string.IsNullOrEmpty(s.PrivateKeyBase64) && !string.IsNullOrEmpty(s.PublicKeyHex));
        alt.Zaehler = alt.ZaehlerLesen(ordner);

        return alt.Dateien.Count > 0
            ? alt
            : throw new AltdatenException("In diesem Ordner liegen keine alten InstallCreator-Daten. Bitte den Ordner wählen, der kundenregister.json enthält.");
    }

    private static bool KundeGueltig(CustomerRegistryEntry k) =>
        k.Kundennummer > 0 && k.CustomerGroupId != Guid.Empty && k.Kundenname is not null;

    private List<T> ListeLesen<T>(string ordner, string name, Func<T, bool> gueltig) where T : class
    {
        var text = DateiLesen(ordner, name);
        if (text is null)
        {
            return [];
        }

        List<T?> eintraege;
        try
        {
            eintraege = JsonSerializer.Deserialize<List<T?>>(text) ?? throw new JsonException();
        }
        catch (JsonException ex)
        {
            throw new AltdatenException($"{name} ist beschädigt (Zeile {(ex.LineNumber ?? 0) + 1}). Es wurde nichts übernommen.");
        }

        var fehlerhaft = eintraege.FindIndex(e => e is null || !gueltig(e));
        return fehlerhaft < 0
            ? eintraege.Select(e => e!).ToList()
            : throw new AltdatenException($"{name}: Eintrag {fehlerhaft + 1} ist unvollständig. Es wurde nichts übernommen.");
    }

    private int? ZaehlerLesen(string ordner)
    {
        var text = DateiLesen(ordner, ZaehlerDatei);
        if (text is null)
        {
            return null;
        }
        return int.TryParse(text.Trim(), out var zaehler) && zaehler > 0
            ? zaehler
            : throw new AltdatenException($"{ZaehlerDatei} enthält keine gültige Zahl. Es wurde nichts übernommen.");
    }

    private string? DateiLesen(string ordner, string name)
    {
        var pfad = Path.Combine(ordner, name);
        if (!File.Exists(pfad))
        {
            return null;
        }
        try
        {
            var inhalt = File.ReadAllBytes(pfad);
            Dateien.Add(new AltdatenDatei(pfad, SHA256.HashData(inhalt)));
            using var leser = new StreamReader(new MemoryStream(inhalt));
            return leser.ReadToEnd();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new AltdatenException($"{name} lässt sich nicht lesen. Bitte prüfen, ob ein anderes Programm die Datei geöffnet hat.");
        }
    }
}
