using System.Diagnostics;

namespace HaelpMi.E2E.Tests;

/// <summary>
/// Läufe mit <c>produkt_ref</c> installieren einen älteren Produktstand. Teilprüfungen für Features, die es dort noch
/// nicht gibt, würden sonst jeden Lauf gegen den Altstand rot machen und Negativtests unmöglich. Ohne <c>produkt_ref</c>
/// wird immer alles geprüft.
/// </summary>
internal static class Altstand
{
    /// <summary>Firewall-Programmregeln „HälpMi Agent“/„HälpMi Konfiguration“ aus dem Installer (#150).</summary>
    public static readonly Merkmal Programmregeln = new("Firewall-Programmregeln des Installers", new Version(0, 47, 26), "T1P");

    /// <summary>Regeln vor dem ersten Agent-Start, keine Block-Regel nach einer Windows-Abfrage (#222).</summary>
    public static readonly Merkmal RegelnVorErstemStart = new("Firewall-Regeln vor dem ersten Start, keine Block-Regel", new Version(0, 47, 28), "T1R", Programmregeln);

    /// <summary>Betriebs-Log agent.log (#227).</summary>
    public static readonly Merkmal BetriebsLog = new("Betriebs-Log agent.log", new Version(0, 47, 35), "T1L");

    /// <summary>Update-Dienst und Ordner HaelpMi-Update aus dem Installer (#346).</summary>
    public static readonly Merkmal UpdateDienst = new("Update-Dienst und Ordner HaelpMi-Update", new Version(0, 48, 32), "T1D");

    /// <param name="Marke">Fehlerbild-Kürzel, das die Prüfung als „[Marke]“ in ihre Assert-Meldung setzt, z. B. „T1R“.</param>
    /// <param name="Voraussetzung">Merkmal, ohne das die Prüfung auch aus einem anderen Grund scheitert (T1R braucht Programmregeln).</param>
    public sealed record Merkmal(string Name, Version Ab, string Marke, Merkmal? Voraussetzung = null);

    /// <summary>Datei im Artefakt des Geräts, je übersprungener Prüfung eine Zeile; der Workflow zeigt sie in der Summary.</summary>
    public static string ProtokollDatei => Path.Combine(Artefakte.Ordner, "uebersprungen.txt");

    /// <summary>
    /// true, wenn <paramref name="test"/> die Prüfung für <paramref name="merkmal"/> ausführen muss. Übersprungen wird nur
    /// mit <c>produkt_ref</c>, bei lesbarer Agent-Version unter <see cref="Merkmal.Ab"/> und wenn weder der Test noch die
    /// Marke des Merkmals in <c>erwartet_rot</c> steht (sonst wäre ein Negativtest für genau dieses Merkmal unmöglich).
    /// </summary>
    /// <param name="test">T-Kürzel ohne Fehlerbild-Buchstaben, z. B. „T1“.</param>
    public static bool Pruefen(string test, Merkmal merkmal)
    {
        var erwartetRot = ErwartetRot();
        if (E2EUmgebung.ProduktRef is null || erwartetRot.Contains(test))
        {
            return true;
        }

        var version = AgentVersion();
        if (erwartetRot.Contains(merkmal.Marke))
        {
            // Ohne Marke in der Meldung, damit der Negativtest rot wird statt aus dem falschen Grund grün.
            if (version is not null && merkmal.Voraussetzung is { } vor && version < vor.Ab)
            {
                Xunit.Assert.Fail($"{merkmal.Marke} ist auf Agent v{version} nicht nachweisbar: die Prüfung „{merkmal.Name}“ " +
                    $"setzt „{vor.Name}“ voraus (ab v{vor.Ab}). produkt_ref auf einen Stand ab v{vor.Ab} setzen.");
            }

            return true;
        }

        if (version is null || version >= merkmal.Ab)
        {
            return true;
        }

        Directory.CreateDirectory(Artefakte.Ordner);
        File.AppendAllText(ProtokollDatei,
            $"{test}: übersprungen: {merkmal.Name} – Feature erst ab v{merkmal.Ab}, installiert ist Agent v{version} " +
            $"(PRODUKT_REF={E2EUmgebung.ProduktRef}){Environment.NewLine}");
        return false;
    }

    /// <summary>
    /// true, wenn <paramref name="test"/> den Installer wie ein Kunde über den Assistenten bedienen soll. Mit
    /// <c>produkt_ref</c> nicht: Stände vor dem Fix des Installer-Absturzes bei der Erstinstallation, mit Inno Setup ab 7.1 gebaut, stürzen im Assistenten ab, jeder
    /// Negativtest gegen sie wäre schon an der Installation rot. Dann installiert T1 still mit vorab geschriebener
    /// settings.json (Testvorbereitung) und die übrigen Kundenweg-Installationen entfallen, außer der Test steht in
    /// <c>erwartet_rot</c>.
    /// </summary>
    /// <param name="test">T-Kürzel ohne Fehlerbild-Buchstaben, z. B. „T1“.</param>
    public static bool Kundenweg(string test)
    {
        if (E2EUmgebung.ProduktRef is null || ErwartetRot().Contains(test) || ErwartetRot().Contains(test + "A"))
        {
            return true;
        }

        Directory.CreateDirectory(Artefakte.Ordner);
        File.AppendAllText(ProtokollDatei,
            $"{test}: übersprungen: Installer-Assistent (Kundenweg) – mit produkt_ref nur Testvorbereitung " +
            $"(PRODUKT_REF={E2EUmgebung.ProduktRef}){Environment.NewLine}");
        return false;
    }

    /// <summary>Major.Minor.Build der installierten HaelpMi.Agent.exe, null wenn nicht lesbar (dann wird geprüft).</summary>
    public static Version? AgentVersion()
    {
        var exe = Path.Combine(E2EUmgebung.ProgrammOrdner, HaelpMiApp.AgentProzess + ".exe");
        if (!File.Exists(exe))
        {
            return null;
        }

        var info = FileVersionInfo.GetVersionInfo(exe);
        return info.FileMajorPart == 0 && info.FileMinorPart == 0 && info.FileBuildPart == 0
            ? null
            : new Version(info.FileMajorPart, info.FileMinorPart, info.FileBuildPart);
    }

    private static HashSet<string> ErwartetRot()
    {
        var wert = Environment.GetEnvironmentVariable("HAELPMI_E2E_ERWARTET_ROT") ?? "";
        return wert.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToHashSet(StringComparer.Ordinal);
    }
}
