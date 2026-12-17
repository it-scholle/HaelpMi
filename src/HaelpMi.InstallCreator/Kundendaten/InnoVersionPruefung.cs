using System.Diagnostics;
using System.IO;

namespace HaelpMi.InstallCreator.Kundendaten;

/// <summary>
/// Prüft vor dem Bau, ob die gefundene Inno-Setup-Version getestet ist. Andere Versionen erzeugen
/// unter Umständen Installer, die beim Start abstürzen.
/// </summary>
internal static class InnoVersionPruefung
{
    /// <summary>Mit diesen Versionen sind die Installer dieses Stands getestet (Major.Minor.Build).</summary>
    public static readonly IReadOnlyList<string> GetesteteVersionen = ["7.1.1"];

    // ANNAHME: Wortlaut ist ein Platzhalter bis zur Freigabe.
    public const string MeldungNichtGetestet =
        "Inno Setup {0} ist nicht getestet (getestet: {1}). Download: https://jrsoftware.org/isdl.php (siehe Handbuch „Einmalige Einrichtung“).";

    public const string MeldungUnbekannt =
        "Die Inno-Setup-Version ließ sich nicht lesen (getestet: {0}). Der Bau läuft weiter.";

    public static string? VersionLesen(string isccPfad)
    {
        try
        {
            var info = FileVersionInfo.GetVersionInfo(isccPfad);
            return Normalisieren(info.ProductVersion ?? info.FileVersion);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    // ANNAHME: ProductVersion/FileVersion von ISCC.exe beginnt mit der Inno-Version (z. B. 7.1.1 oder 7.1.1.0); auf Windows noch zu belegen.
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
