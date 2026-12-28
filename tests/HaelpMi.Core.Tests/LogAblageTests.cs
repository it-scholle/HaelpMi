using System.Text.RegularExpressions;
using HaelpMi.Core.Diagnostics;
using HaelpMi.Core.Storage;
using Xunit;

namespace HaelpMi.Core.Tests;

/// <summary>
/// Protokolle liegen nur lokal. Ein verbundenes, aber nicht erreichbares Netzlaufwerk hält jeden Dateizugriff
/// sekundenlang auf; beim Audit-Log träfe das den UI-Thread und damit das Alarmfenster.
/// </summary>
public class LogAblageTests
{
    [Fact]
    public void AuditLog_SchreibtInDenLokalenDatenordner()
    {
        using var scope = new TestAppDataScope();
        Directory.Delete(AppPaths.RootFolder, recursive: true);

        new AuditLog().Append("Testeintrag");

        Assert.Contains("Testeintrag", File.ReadAllText(Path.Combine(AppPaths.RootFolder, "audit.log")));
    }

    [Fact]
    public void AuditLog_OhneSchreibrecht_HaeltDenAufruferNichtAuf()
    {
        using var scope = new TestAppDataScope();
        var datei = Path.Combine(AppPaths.RootFolder, "audit.log");
        File.WriteAllText(datei, string.Empty);
        File.SetAttributes(datei, FileAttributes.ReadOnly);
        try
        {
            new AuditLog().Append("Testeintrag");
        }
        finally
        {
            File.SetAttributes(datei, FileAttributes.Normal);
        }
    }

    [Fact]
    public void CrashLogger_SchreibtInDenLokalenDatenordner()
    {
        using var scope = new TestAppDataScope();
        Directory.Delete(AppPaths.RootFolder, recursive: true);

        CrashLogger.Log("Test", "Quelle", new InvalidOperationException("Testfehler"));

        Assert.Contains("Testfehler", File.ReadAllText(Path.Combine(AppPaths.RootFolder, "crash.log")));
    }

    [Fact]
    public void ProduktUndInstaller_EnthaltenKeinenZugriffAufLaufwerkZ()
    {
        var repo = RepoWurzel();
        var endungen = new[] { ".cs", ".xaml", ".iss", ".inc", ".json", ".cmd", ".ps1" };
        var dateien = new[] { "src", "installer", "tools" }
            .SelectMany(ordner => Directory.EnumerateFiles(Path.Combine(repo, ordner), "*", SearchOption.AllDirectories))
            .Where(datei => endungen.Contains(Path.GetExtension(datei), StringComparer.OrdinalIgnoreCase))
            .Where(datei => !Regex.IsMatch(Path.GetRelativePath(repo, datei), @"(^|[\\/])(bin|obj)[\\/]"))
            .ToList();
        Assert.NotEmpty(dateien);

        var funde = dateien
            .SelectMany(datei => File.ReadLines(datei).Select((zeile, i) => (Datei: Path.GetRelativePath(repo, datei), Nummer: i + 1, Zeile: zeile.Trim())))
            .Where(z => Regex.IsMatch(z.Zeile, @"(?<![A-Za-z0-9])Z:", RegexOptions.IgnoreCase))
            .Select(z => $"{z.Datei}:{z.Nummer}: {z.Zeile}")
            .ToList();

        Assert.True(funde.Count == 0, "Zugriff auf Laufwerk Z: gefunden:\n" + string.Join("\n", funde));
    }

    private static string RepoWurzel()
    {
        var ordner = new DirectoryInfo(AppContext.BaseDirectory);
        while (ordner is not null && !File.Exists(Path.Combine(ordner.FullName, "HaelpMi.sln")))
        {
            ordner = ordner.Parent;
        }

        return ordner?.FullName ?? throw new InvalidOperationException("HaelpMi.sln oberhalb des Testordners nicht gefunden.");
    }
}
