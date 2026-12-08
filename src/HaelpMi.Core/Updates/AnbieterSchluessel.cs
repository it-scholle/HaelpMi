namespace HaelpMi.Core.Updates;

/// <summary>Öffentlicher Ed25519-Schlüssel des Anbieters. Der geheime Teil liegt nie im Programm.</summary>
public sealed class AnbieterSchluessel
{
    public AnbieterSchluessel(string name, byte[] oeffentlich)
    {
        if (oeffentlich.Length != 32)
        {
            throw new ArgumentException("Ein Ed25519-Schlüssel hat 32 Byte.", nameof(oeffentlich));
        }
        Name = name;
        Oeffentlich = oeffentlich;
        Kennung = UpdateManifestFormat.KennungVon(oeffentlich);
    }

    /// <summary>Nur für Protokoll und Meldungen: „Update“ oder „Reserve“.</summary>
    public string Name { get; }

    public byte[] Oeffentlich { get; }

    public byte[] Kennung { get; }
}

/// <summary>
/// Die Schlüssel, deren Signatur ein Update-Manifest beglaubigt. Eine gültige Signatur eines enthaltenen, nicht
/// gesperrten Schlüssels genügt (Update-Schlüssel oder Reserve für den Notfall).
/// </summary>
public sealed class Anbieterschluesselsatz
{
    public Anbieterschluesselsatz(IReadOnlyList<AnbieterSchluessel> schluessel, IEnumerable<string>? gesperrteKennungenHex = null)
    {
        Schluessel = schluessel;
        Gesperrt = new HashSet<string>(gesperrteKennungenHex ?? [], StringComparer.OrdinalIgnoreCase);
    }

    public IReadOnlyList<AnbieterSchluessel> Schluessel { get; }

    /// <summary>Kennungen (16 Hex-Zeichen), die ein späteres Update gesperrt hat, etwa nach einem Diebstahl.</summary>
    public IReadOnlySet<string> Gesperrt { get; }

    public bool IstGesperrt(AnbieterSchluessel schluessel) => Gesperrt.Contains(Convert.ToHexString(schluessel.Kennung));

    /// <summary>Die im Programm eingebauten Schlüssel. Ein Platzhalter-Build besteht das Release-Gate nicht.</summary>
    public static Anbieterschluesselsatz Eingebaut { get; } = new(
    [
        new AnbieterSchluessel("Update", Convert.FromBase64String(EingebauteAnbieterSchluessel.Update)),
        new AnbieterSchluessel("Reserve", Convert.FromBase64String(EingebauteAnbieterSchluessel.Reserve)),
    ]);
}
