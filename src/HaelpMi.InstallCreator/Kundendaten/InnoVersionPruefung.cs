using System.Diagnostics;

namespace HaelpMi.InstallCreator.Kundendaten;

/// <summary>
/// Prüft vor dem Bau, ob die gefundene Inno-Setup-Version getestet ist. Andere Versionen erzeugen
/// unter Umständen Installer, die beim Start abstürzen.
/// </summary>
internal static class InnoVersionPruefung
{
    /// <summary>Mit diesen Versionen sind die Installer dieses Stands getestet (Major.Minor.Build).</summary>
    public static readonly IReadOnlyList<string> GetesteteVersionen = ["7.1.1"];

    // Platzhalter bis zur Freigabe des Wortlauts durch Hannes.
    public const string MeldungNichtGetestet =
        "Inno Setup {0} ist nicht getestet (getestet: {1}). Bitte die getestete Version installieren.";

    public const string MeldungUnbekannt =
        "Die Inno-Setup-Version ließ sich nicht lesen (getestet: {0}). Der Bau läuft weiter.";

    public static string? VersionLesen(string isccPfad)
    {
        var info = FileVersionInfo.GetVersionInfo(isccPfad);
        var roh = info.ProductVersion ?? info.FileVersion;
        return Normalisieren(roh);
    }

    /// <summary>Kürzt auf Major.Minor.Build; null, wenn nichts Lesbares drinsteht.</summary>
    public static string? Normalisieren(string? roh)
    {
        if (string.IsNullOrWhiteSpace(roh))
        {
            return null;
        }
        var teile = roh.Trim().Split(['.', ' ', '-', '+', ','], StringSplitOptions.RemoveEmptyEntries);
        var zahlen = new List<int>();
        foreach (var teil in teile.Take(3))
        {
            if (!int.TryParse(teil, out var zahl))
            {
                break;
            }
            zahlen.Add(zahl);
        }
        if (zahlen.Count < 2)
        {
            return null;
        }
        while (zahlen.Count < 3)
        {
            zahlen.Add(0);
        }
        return string.Join('.', zahlen);
    }

    public enum Ergebnis { Getestet, NichtGetestet, Unbekannt }

    public static Ergebnis Pruefen(string? version) =>
        version is null ? Ergebnis.Unbekannt
        : GetesteteVersionen.Contains(version) ? Ergebnis.Getestet
        : Ergebnis.NichtGetestet;

    public static string Meldung(string? version) =>
        version is null
            ? string.Format(MeldungUnbekannt, string.Join(", ", GetesteteVersionen))
            : string.Format(MeldungNichtGetestet, version, string.Join(", ", GetesteteVersionen));
}
