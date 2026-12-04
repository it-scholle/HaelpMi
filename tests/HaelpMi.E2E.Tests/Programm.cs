namespace HaelpMi.E2E.Tests;

/// <summary>
/// Einstiegspunkt der Test-Assembly, nur für den erhöhten Hilfsprozess des Installer-Assistenten
/// (<c>dotnet HaelpMi.E2E.Tests.dll assistent &lt;auftrag.json&gt; &lt;ergebnis.json&gt;</c>). Die Tests selbst startet
/// der Testhost, der diesen Einstieg nicht nutzt.
/// </summary>
internal static class Programm
{
    public const string AssistentBefehl = "assistent";

    public static async Task<int> Main(string[] args)
    {
        if (args is [AssistentBefehl, var auftrag, var ergebnis])
        {
            return await InstallerAssistent.HilfsprozessAsync(auftrag, ergebnis);
        }

        Console.Error.WriteLine($"Aufruf: dotnet HaelpMi.E2E.Tests.dll {AssistentBefehl} <auftrag.json> <ergebnis.json>");
        return 2;
    }
}
