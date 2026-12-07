using System.Globalization;

namespace HaelpMi.Core.Licensing;

/// <summary>
/// Betriebs-Log der Lizenz-Nachprüfung im Agent: eine INFO-Zeile je Prüfung, INFO beim Anzeigen des Hinweises,
/// WARNUNG, wenn er fällig ist, aber nicht angezeigt werden kann. Enthält nur Status, Warnstufen und Zeitpunkte,
/// nie Lizenzschlüssel, Signatur, Kundengruppe oder Nutzernamen.
/// </summary>
public static class LicenseCheckLog
{
    public const string Modul = "Lizenz";

    /// <param name="anlass">Was die Prüfung ausgelöst hat, z. B. „Start“ oder „Timer“.</param>
    /// <param name="vorher">Zuletzt ausgewertete Warnstufe; <c>null</c> bei der ersten Prüfung nach dem Start.</param>
    /// <param name="ohneHinweisGrund">Warum kein Hinweis fällig ist, obwohl er sonst geprüft würde (z. B. Installer-Start); sonst <c>null</c>.</param>
    public static string Pruefung(
        string anlass,
        LicenseCheckResult ergebnis,
        LicenseWarningLevel? vorher,
        LicenseWarningLevel jetzt,
        bool hinweisFaellig,
        string? ohneHinweisGrund,
        DateTime naechstePruefungUtc,
        DateTime jetztUtc)
    {
        var hinweis = hinweisFaellig ? "ja" : ohneHinweisGrund is null ? "nein" : $"nein ({ohneHinweisGrund})";
        var nichtLesbar = ergebnis.ReadFailedSinceUtc is { } seit ? $"Lizenzdatei nicht lesbar seit {Utc(seit)}, " : string.Empty;
        return $"Lizenz-Nachprüfung ({anlass}): Status {ergebnis.Status}, {nichtLesbar}{Restlaufzeit(ergebnis, jetztUtc)}, "
            + $"Warnstufe {vorher?.ToString() ?? "-"} -> {jetzt}, Hinweis fällig: {hinweis}, "
            + $"nächste Prüfung {Utc(naechstePruefungUtc)}.";
    }

    public static string HinweisAngezeigt(LicenseWarningLevel stufe, bool mitDashboardKnopf) =>
        $"Lizenz-Hinweis angezeigt (Warnstufe {stufe}, {(mitDashboardKnopf ? "mit" : "ohne")} „Dashboard öffnen“).";

    public static string HinweisGeschlossen(LicenseWarningLevel vorher, LicenseWarningLevel jetzt) =>
        $"Offener Lizenz-Hinweis geschlossen, Warnstufe {vorher} -> {jetzt}.";

    /// <param name="grund">Kurzer technischer Grund, ohne Nutzerinhalte.</param>
    public static string HinweisNichtAngezeigt(LicenseWarningLevel stufe, string grund) =>
        $"Lizenz-Hinweis fällig (Warnstufe {stufe}), aber nicht angezeigt: {grund}.";

    private static string Restlaufzeit(LicenseCheckResult ergebnis, DateTime jetztUtc)
    {
        if (ergebnis.License is not { } lizenz)
        {
            return "Restlaufzeit -";
        }

        var rest = lizenz.ExpiryDateUtc - jetztUtc;
        var text = rest >= TimeSpan.Zero ? $"Restlaufzeit {Dauer(rest)}" : $"seit {Dauer(rest.Negate())} abgelaufen";
        return $"{text} (Ablauf {Utc(lizenz.ExpiryDateUtc)})";
    }

    private static string Dauer(TimeSpan dauer) =>
        string.Create(CultureInfo.InvariantCulture, $"{(int)dauer.TotalDays} d {dauer:hh\\:mm\\:ss}");

    private static string Utc(DateTime zeit) =>
        DateTime.SpecifyKind(zeit, DateTimeKind.Utc).ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);
}
