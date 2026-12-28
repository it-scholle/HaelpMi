using Xunit;

namespace HaelpMi.E2E.Tests;

/// <summary>Lizenztexte Dritter im Programmordner (#396); geprüft nach jeder Installation, die auch Schlüssel und Ausweise prüft (T1, T27, T29, T38, T41).</summary>
internal static class Lizenztexte
{
    /// <summary>Altstände (produkt_ref) kennen die Dateien noch nicht.</summary>
    public static void Pruefe(string log)
    {
        if (E2EUmgebung.ProduktRef is not null)
        {
            return;
        }

        PruefeDatei("THIRD-PARTY-NOTICES.txt", "Lizenz: MIT", log);
        PruefeDatei("THIRD-PARTY-NOTICES-dotnet.txt", ".NET Runtime uses third-party libraries", log);
    }

    private static void PruefeDatei(string name, string erwarteterText, string log)
    {
        var pfad = Path.Combine(E2EUmgebung.ProgrammOrdner, "Lizenzen", name);
        Assert.True(File.Exists(pfad), $"Lizenztext fehlt im Programmordner: {pfad}, Log: {log}");
        var text = File.ReadAllText(pfad);
        Assert.True(text.Length > 1000 && text.Contains(erwarteterText, StringComparison.Ordinal),
            $"Lizenztext {name} ist leer oder unerwartet (Länge {text.Length}), Log: {log}");
    }
}
