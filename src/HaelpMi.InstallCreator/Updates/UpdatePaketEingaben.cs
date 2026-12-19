using System.Text.RegularExpressions;

namespace HaelpMi.InstallCreator.Updates;

/// <summary>Prüft die Eingaben des Reiters „Update-Paket“, bevor etwas gebaut wird.</summary>
internal static partial class UpdatePaketEingaben
{
    [GeneratedRegex(@"^\d{1,5}\.\d{1,5}\.\d{1,5}$")]
    private static partial Regex Dreiteilig();

    /// <returns>null, wenn alles passt; sonst die Meldung mit Lösungsweg für das Feld.</returns>
    public static string? VersionPruefen(string version) =>
        Dreiteilig().IsMatch(version.Trim()) ? null : "Bitte die Version als HAUPT.NEBEN.FIX eintragen, z. B. 1.0.3.";

    /// <returns>null, wenn alles passt; sonst die Meldung mit Lösungsweg für das Feld.</returns>
    public static string? AusgangsversionPruefen(string ausgangsversion)
    {
        var text = ausgangsversion.Trim();
        return text.Length == 0
            ? "Bitte die kleinste Ausgangsversion eintragen, z. B. 1.0.0. Ältere Geräte brauchen zuerst eine Brückenversion."
            : Dreiteilig().IsMatch(text) ? null : "Bitte die kleinste Ausgangsversion als HAUPT.NEBEN.FIX eintragen, z. B. 1.0.0.";
    }

    /// <summary>Das Paket trägt die Version aus <c>Directory.Build.props</c>; eine andere Eingabe ließe sich nicht bauen.</summary>
    public static string? MitProgrammversionPruefen(string version, string programmVersion) =>
        string.Equals(version.Trim(), programmVersion, StringComparison.Ordinal)
            ? null
            : $"Das Paket trägt immer die Version aus Directory.Build.props ({programmVersion}). Bitte dort die Version ändern und den Creator neu starten, oder hier {programmVersion} eintragen.";

    /// <summary>Eine Ausgangsversion über der Paketversion könnte nie aktualisiert werden.</summary>
    public static string? AusgangsversionGroesserAlsVersion(string version, string ausgangsversion) =>
        System.Version.TryParse(version.Trim(), out var v) && System.Version.TryParse(ausgangsversion.Trim(), out var a) && a > v
            ? "Die kleinste Ausgangsversion darf nicht größer als die Version sein."
            : null;
}
