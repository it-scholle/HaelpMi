using Xunit;

namespace HaelpMi.Core.Tests;

/// <summary>
/// Sichert am Quelltext, dass der Update-Dienst sich beim Dienststeuerungs-Manager meldet, bevor etwas Schweres geladen wird (#352):
/// Windows gibt 30 s vom Prozessstart bis zu dieser Meldung, sonst endet der Start mit Fehler 1053. Den Lauf auf einem PC mit
/// Echtzeitscan beweist der E2E-Lauf.
/// </summary>
public class UpdateDienstStartTests
{
    private static readonly string Ordner = Path.Combine(FindRepoRoot(), "src", "HaelpMi.UpdateService");

    private static string Quelle(string datei) => File.ReadAllText(Path.Combine(Ordner, datei)).ReplaceLineEndings("\n");

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "HaelpMi.sln")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Repo-Wurzel nicht gefunden.");
    }

    [Fact]
    public void DerDienstLaedtKeinenGenericHost()
    {
        var projekt = Quelle("HaelpMi.UpdateService.csproj");
        Assert.DoesNotContain("Microsoft.NET.Sdk.Worker", projekt);
        Assert.DoesNotContain("Microsoft.Extensions.Hosting", projekt);
        Assert.DoesNotContain("UseWindowsService", projekt);

        foreach (var datei in Directory.GetFiles(Ordner, "*.cs", SearchOption.TopDirectoryOnly))
        {
            Assert.DoesNotContain("Microsoft.Extensions.Hosting", File.ReadAllText(datei));
        }
    }

    [Fact]
    public void DerEinstiegNenntKeinenCoreTypUndMeldetSichVorDerArbeit()
    {
        Assert.DoesNotContain("HaelpMi.Core", Quelle("Program.cs"));

        var einstieg = Quelle("ServiceEntry.cs");
        Assert.Contains("ServiceBase.Run(new UpdateServiceHost", einstieg);
        Assert.DoesNotContain("HaelpMi.Core", einstieg);
    }

    [Fact]
    public void OnStartKehrtSofortZurueckUndDieArbeitLaeuftAufEinemEigenenThread()
    {
        var host = Quelle("UpdateServiceHost.cs");
        Assert.Contains("protected override void OnStart(string[] args) => _run = Task.Run(RunAsync);", host);
        Assert.DoesNotContain(".GetAwaiter().GetResult()", host);
    }
}
