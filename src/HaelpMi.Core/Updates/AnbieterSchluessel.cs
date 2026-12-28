namespace HaelpMi.Core.Updates;

/// <summary>Öffentlicher Ed25519-Schlüssel des Anbieters. Der geheime Teil liegt nie im Programm.</summary>
public sealed class AnbieterSchluessel
{
    public AnbieterSchluessel(string name, byte[] oeffentlich, bool nurTestkanal = false)
    {
        if (oeffentlich.Length != 32)
        {
            throw new ArgumentException("Ein Ed25519-Schlüssel hat 32 Byte.", nameof(oeffentlich));
        }
        Name = name;
        NurTestkanal = nurTestkanal;
        Oeffentlich = oeffentlich;
        Kennung = UpdateManifestFormat.KennungVon(oeffentlich);
    }

    /// <summary>Nur für Protokoll und Meldungen: „Update“ oder „Reserve“.</summary>
    public string Name { get; }

    public byte[] Oeffentlich { get; }

    /// <summary>Wegwerfschlüssel für Test-Installer: Seine Signatur gilt nur für Manifeste des Kanals Test.</summary>
    public bool NurTestkanal { get; }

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

    /// <summary>
    /// Der Schlüsselsatz dieser Installation. Nur ein Test-Installer (<c>IsTestInstaller</c> in <c>deployment.json</c>) nimmt die
    /// dort eingetragenen Test-Anbieterschlüssel dazu; für jede andere Installation ist die Liste wirkungslos.
    /// </summary>
    /// <exception cref="FormatException">Ein Eintrag ist kein Base64-Text oder nicht 32 Byte lang.</exception>
    public static Anbieterschluesselsatz Fuer(bool istTestInstaller, IEnumerable<string>? testSchluesselBase64)
    {
        var test = istTestInstaller ? testSchluesselBase64?.ToList() : null;
        if (test is not { Count: > 0 })
        {
            return Eingebaut;
        }
        var schluessel = new List<AnbieterSchluessel>(Eingebaut.Schluessel);
        for (var i = 0; i < test.Count; i++)
        {
            try
            {
                schluessel.Add(new AnbieterSchluessel($"Test{i + 1}", Convert.FromBase64String(test[i]), nurTestkanal: true));
            }
            catch (ArgumentException ex)
            {
                throw new FormatException("Ein Test-Anbieterschlüssel in deployment.json ist ungültig.", ex);
            }
        }
        return new Anbieterschluesselsatz(schluessel);
    }

    /// <summary>Die im Programm eingebauten Schlüssel. Ein Platzhalter-Build besteht das Release-Gate nicht.</summary>
    public static Anbieterschluesselsatz Eingebaut { get; } = new(
    [
        new AnbieterSchluessel("Update", Convert.FromBase64String(EingebauteAnbieterSchluessel.Update)),
        new AnbieterSchluessel("Reserve", Convert.FromBase64String(EingebauteAnbieterSchluessel.Reserve)),
    ]);
}
