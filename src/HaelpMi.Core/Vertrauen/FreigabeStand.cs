namespace HaelpMi.Core.Vertrauen;

/// <summary>Reihenfolge signierter Update-Freigaben: (Epoche, Nummer), bei Gleichstand gewinnt „gestoppt“.</summary>
public readonly record struct FreigabeStand(long Epoche, long Nummer, bool Gestoppt) : IComparable<FreigabeStand>
{
    public int CompareTo(FreigabeStand anderer) =>
        (Epoche, Nummer, Gestoppt).CompareTo((anderer.Epoche, anderer.Nummer, anderer.Gestoppt));

    /// <summary>
    /// Ob dieser Stand als neuer Höchststand gemerkt werden darf. Gilt auch für eine Stopp-Nachricht, die ja gerade
    /// übernommen werden muss. Derselbe Stand ein zweites Mal ist erlaubt, ein niedrigerer nie.
    /// </summary>
    /// <param name="hoechster">Höchster je angenommener Stand, aus einem nur für SYSTEM beschreibbaren Speicher.</param>
    public Ablehnungsgrund? PruefeUebernahme(FreigabeStand? hoechster, Vertrauensliste liste)
    {
        if (Epoche < 1 || Nummer < 1)
        {
            return Ablehnungsgrund.InhaltUngueltig;
        }

        if (Epoche != liste.Epoche)
        {
            return Epoche > liste.Epoche ? Ablehnungsgrund.EpocheZuHoch : Ablehnungsgrund.EpocheVeraltet;
        }

        return hoechster is { } alt && CompareTo(alt) < 0 ? Ablehnungsgrund.Veraltet : null;
    }

    /// <summary>Ob nach diesem Stand installiert werden darf.</summary>
    public Ablehnungsgrund? PruefeInstallation(FreigabeStand? hoechster, Vertrauensliste liste) =>
        PruefeUebernahme(hoechster, liste) ?? (Gestoppt ? Ablehnungsgrund.Gestoppt : null);
}
