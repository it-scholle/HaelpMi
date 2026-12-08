namespace HaelpMi.Core.Vertrauen;

/// <summary>
/// Von einem Admin bestätigte Zuordnung Geräte-ID → Schlüssel. Hängt an der signierten Konfiguration, aus der sie
/// stammt: Ist deren Unterzeichner nach der geltenden Vertrauensliste kein gültiger Admin mehr, bestätigt sie nichts mehr.
/// Ein abweichender Schlüssel führt trotzdem weiter zur Ablehnung, sonst gälten nach einer Sperre mehr Ausweise als vorher.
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

    internal Fingerabdruck? Suche(Guid geraeteId) => _geraete.TryGetValue(geraeteId, out var schluessel) ? schluessel : null;

    /// <summary>Ob der Unterzeichner nach dieser Liste noch Admin ist; nur dann bestätigt das Verzeichnis Geräte.</summary>
    internal bool DarfBestaetigen(Vertrauensliste liste) => liste.PruefeSperre(_unterzeichner, verzeichnis: null) is null;
}
