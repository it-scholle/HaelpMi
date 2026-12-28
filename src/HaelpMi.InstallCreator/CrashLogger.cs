using System.IO;
using HaelpMi.InstallCreator.Kundendaten;

namespace HaelpMi.InstallCreator;

/// <summary>
/// Eigenständige Kopie von HaelpMi.Core.Diagnostics.CrashLogger, bewusst nicht von dort
/// referenziert (siehe Kommentar in HaelpMi.InstallCreator.csproj: dieses Tool bleibt
/// absichtlich ohne ProjectReference auf HaelpMi.Core). Läuft nie beim Kunden, daher eigener,
/// einfacher Log-Ort statt des geteilten %ProgramData%\HaelpMi - dieser Ordner existiert auf
/// einem Entwickler-Rechner ohne Installation gar nicht.
/// </summary>
internal static class CrashLogger
{
    public static void InstallProcessWideHooks()
    {
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            if (e.ExceptionObject is Exception ex)
            {
                Log("AppDomain.UnhandledException", ex);
            }
        };

        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            Log("TaskScheduler.UnobservedTaskException", e.Exception);
            e.SetObserved();
        };
    }

    public static void Log(string source, Exception ex)
    {
        try
        {
            var dir = ResolveLogDirectory();
            var entry = $"{DateTimeOffset.UtcNow:O}\t{source}\t{Beschreiben(ex)}{Environment.NewLine}{new string('-', 40)}{Environment.NewLine}";
            File.AppendAllText(Path.Combine(dir, "crash.log"), entry);
        }
        catch (Exception)
        {
            // Das Loggen selbst darf nie eine weitere, die ursprüngliche Ausnahme
            // verdeckende Ausnahme werfen.
        }
    }

    /// <summary>Meldungen zu Tresor, Altdaten und Dateipfaden können Kundennamen nennen; im Klartext-Log steht nur ihr Typ.</summary>
    internal static string Beschreiben(Exception ex)
    {
        var meldung = ex is TresorException or AltdatenException or IOException or UnauthorizedAccessException
            ? $"(Meldung nicht protokolliert, 0x{ex.HResult:X8})"
            : ex.Message;
        var innere = ex is AggregateException mehrere ? mehrere.InnerExceptions : (IEnumerable<Exception>)(ex.InnerException is { } i ? [i] : []);
        return string.Join(Environment.NewLine, new[]
        {
            // AggregateException.Message enthält die Meldungen aller inneren Ausnahmen.
            ex is AggregateException ? ex.GetType().FullName! : $"{ex.GetType().FullName}: {meldung}",
            ex.StackTrace ?? string.Empty,
        }.Concat(innere.Select(e => "---> " + Beschreiben(e))));
    }

    private static string ResolveLogDirectory()
    {
        var dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "HaelpMi-InstallCreator");
        Directory.CreateDirectory(dir);
        return dir;
    }
}
