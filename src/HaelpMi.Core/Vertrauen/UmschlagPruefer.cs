namespace HaelpMi.Core.Vertrauen;

/// <summary>
/// Prüft signierte Umschläge gegen die geltende Vertrauensliste: erst Größe, dann Rahmen, Ausweis, Signatur, Rolle und
/// Sperre. Der Inhalt wird erst danach herausgegeben. Beim Empfang und beim Laden von der Platte gleichermaßen nötig,
/// weil der Datenordner für normale Nutzer beschreibbar ist.
/// </summary>
public static class UmschlagPruefer
{
    /// <param name="art">Die an dieser Stelle erwartete Art; eine andere wird abgelehnt.</param>
    /// <param name="verzeichnis">Geräteverzeichnis der geltenden Konfiguration, falls schon vorhanden.</param>
    public static Pruefergebnis<GepruefterUmschlag> Pruefe(
        ReadOnlyMemory<byte> bytes, UmschlagArt art, Vertrauensliste liste, Geraeteverzeichnis? verzeichnis)
    {
        var (echt, grund) = PruefeEchtheit(bytes, art, liste.Anker);
        if (echt is not var (inhalt, unterzeichner))
        {
            return grund;
        }

        return liste.PruefeSperre(unterzeichner, verzeichnis) is { } sperre
            ? sperre
            : new GepruefterUmschlag(art, inhalt, unterzeichner, liste.IstBestaetigt(unterzeichner, verzeichnis), unterzeichnerGesperrt: false);
    }

    /// <summary>
    /// Nur für die eigene, schon angenommene Konfiguration auf der Platte: Ein inzwischen gesperrter Admin führt nicht
    /// zur Ablehnung, sondern zu <see cref="GepruefterUmschlag.UnterzeichnerGesperrt"/>. Nie für empfangene Daten verwenden.
    /// </summary>
    public static Pruefergebnis<GepruefterUmschlag> PruefeGespeicherteKonfiguration(ReadOnlyMemory<byte> bytes, Vertrauensliste liste)
    {
        var (echt, grund) = PruefeEchtheit(bytes, UmschlagArt.Konfiguration, liste.Anker);
        if (echt is not var (inhalt, unterzeichner))
        {
            return grund;
        }

        var gesperrt = liste.PruefeSperre(unterzeichner, verzeichnis: null) is not null;
        return new GepruefterUmschlag(UmschlagArt.Konfiguration, inhalt, unterzeichner, bestaetigt: false, gesperrt);
    }

    /// <summary>Größe, Rahmen, Formatversion, Art und Kundengruppe; gemeinsam für Geräte-Umschläge und Vertrauensliste.</summary>
    internal static (UmschlagFormat? Umschlag, Ablehnungsgrund Grund) LeseRahmen(ReadOnlyMemory<byte> bytes, UmschlagArt art, Guid kundengruppe)
    {
        if (bytes.Length > UmschlagFormat.MaxGesamt(art))
        {
            return (null, Ablehnungsgrund.ZuGross);
        }

        if (UmschlagFormat.Lese(bytes.ToArray(), UmschlagFormat.MaxInhalt(art)) is not { } umschlag)
        {
            return (null, Ablehnungsgrund.Beschaedigt);
        }

        if (umschlag.Formatversion != UmschlagFormat.AktuelleFormatversion)
        {
            return (null, Ablehnungsgrund.UnbekannteFormatversion);
        }

        if (umschlag.Art != (ushort)art)
        {
            return (null, Ablehnungsgrund.FalscheArt);
        }

        return umschlag.Kundengruppe == kundengruppe ? (umschlag, default) : (null, Ablehnungsgrund.FalscheKundengruppe);
    }

    private static ((ReadOnlyMemory<byte> Inhalt, GepruefterAusweis Unterzeichner)? Echt, Ablehnungsgrund Grund) PruefeEchtheit(
        ReadOnlyMemory<byte> bytes, UmschlagArt art, Vertrauensanker anker)
    {
        if (Unterzeichnerregeln.Rolle(art) is not { } rolle)
        {
            throw new ArgumentException($"{art} prüft {nameof(Vertrauensliste)}.{nameof(Vertrauensliste.Pruefe)}.", nameof(art));
        }

        var (umschlag, grund) = LeseRahmen(bytes, art, anker.Kundengruppe);
        if (umschlag is null)
        {
            return (null, grund);
        }

        if (umschlag.Ausweis is null || AusweisPruefer.Pruefe(umschlag.Ausweis, anker) is not { } unterzeichner)
        {
            return (null, Ablehnungsgrund.AusweisUngueltig);
        }

        if (!unterzeichner.Schluessel.Prueft(umschlag.SignierteBytes.Span, umschlag.Signatur.Span))
        {
            return (null, Ablehnungsgrund.SignaturUngueltig);
        }

        return unterzeichner.Rolle == rolle
            ? ((umschlag.Inhalt, unterzeichner), default)
            : (null, Ablehnungsgrund.FalscheRolle);
    }
}
