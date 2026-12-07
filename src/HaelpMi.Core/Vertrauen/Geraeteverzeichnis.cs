namespace HaelpMi.Core.Vertrauen;

/// <summary>
/// Von einem Admin bestätigte Zuordnung Geräte-ID → Schlüssel. Hängt an der signierten Konfiguration, aus der sie
/// stammt: Ist deren Unterzeichner nach der geltenden Vertrauensliste kein gültiger Admin mehr, zählt sie nicht.
/// </summary>
public sealed class Geraeteverzeichnis
{
    private readonly GepruefterAusweis _unterzeichner;
    private readonly Dictionary<Guid, Fingerabdruck> _geraete;

    /// <param name="konfiguration">Geprüfter Umschlag, aus dessen Inhalt <paramref name="geraete"/> gelesen wurde.</param>
    public Geraeteverzeichnis(GepruefterUmschlag konfiguration, IReadOnlyDictionary<Guid, Fingerabdruck> geraete)
    {
        if (konfiguration.Art != UmschlagArt.Konfiguration)
        {
            throw new ArgumentException("Das Geräteverzeichnis steht nur in der Konfiguration.", nameof(konfiguration));
        }

        _unterzeichner = konfiguration.Unterzeichner;
        _geraete = new Dictionary<Guid, Fingerabdruck>(geraete);
    }

    /// <returns>Bestätigter Schlüssel, oder <c>null</c>, wenn das Gerät fehlt oder das Verzeichnis nicht mehr zählt.</returns>
    internal Fingerabdruck? Suche(Guid geraeteId, Vertrauensliste liste) =>
        _geraete.TryGetValue(geraeteId, out var schluessel) && liste.PruefeSperre(_unterzeichner, verzeichnis: null) is null
            ? schluessel
            : null;
}
