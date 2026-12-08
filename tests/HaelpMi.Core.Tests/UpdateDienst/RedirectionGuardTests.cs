using System.Diagnostics;
using HaelpMi.Core.UpdateService.Windows;
using Xunit;

namespace HaelpMi.Core.Tests.UpdateDienst;

/// <summary>
/// RedirectionGuard im Dienst und im Helfer. Der Schutz wirkt für den ganzen Prozess; der Test-Host darf ihn deshalb nie selbst
/// einschalten, und die Versuche laufen in eigenen Prozessen. Die Wirkung gegen eine echte Umleitung zeigt der E2E-Fall „Datenordner
/// durch Junction ersetzt“ (Arbeitspaket 8).
/// </summary>
public sealed class RedirectionGuardTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("hm-rg-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private const string Declarations = """
        Add-Type -TypeDefinition @'
        using System; using System.Runtime.InteropServices;
        public static class Guard {
          [DllImport("kernel32.dll", SetLastError=true)] public static extern bool SetProcessMitigationPolicy(int policy, ref uint value, UIntPtr size);
          [DllImport("kernel32.dll", SetLastError=true)] public static extern bool GetProcessMitigationPolicy(IntPtr process, int policy, out uint value, UIntPtr size);
          [DllImport("kernel32.dll")] public static extern IntPtr GetCurrentProcess();
          public static uint Read() { uint v; GetProcessMitigationPolicy(GetCurrentProcess(), 16, out v, (UIntPtr)4); return v & 1; }
          public static bool Enable() { uint v = 1; return SetProcessMitigationPolicy(16, ref v, (UIntPtr)4); }
        }
        '@
        """;

    private string Run(string parentBody, string childBody)
    {
        var child = Path.Combine(_folder, "child.ps1");
        File.WriteAllText(child, Declarations + "\n" + childBody);
        var parent = Path.Combine(_folder, "parent.ps1");
        File.WriteAllText(parent, Declarations + "\n" + parentBody.Replace("{CHILD}", child));
        using var process = Process.Start(new ProcessStartInfo(
            Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe"),
            ["-NoProfile", "-ExecutionPolicy", "Bypass", "-File", parent])
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        })!;
        var output = process.StandardOutput.ReadToEnd();
        var error = process.StandardError.ReadToEnd();
        process.WaitForExit();
        Assert.True(process.ExitCode == 0, $"Exit {process.ExitCode}: {output} {error}");
        return output;
    }

    [Fact]
    public void EinschaltenWirkt_UndEinNormalerProzessHatDenSchutzNichtVonAlleine()
    {
        var output = Run(
            "$vorher = [Guard]::Read(); $ok = [Guard]::Enable(); Write-Output \"vorher=$vorher ok=$ok nachher=$([Guard]::Read())\"",
            "");

        Assert.Contains("vorher=0 ok=True nachher=1", output);
    }

    [Fact]
    public void KindprozessErbtDenSchutz_NichtAutomatisch_DerAgentLaeuftAlsoOhneIhn()
    {
        // Antwort auf die Frage aus AP 0: Der Helfer schaltet den Schutz für sich ein; ein von ihm gestarteter Prozess
        // (der Agent in der Benutzersitzung) übernimmt ihn nicht von selbst. Der Agent wird dadurch weder geschützt noch gestört.
        var output = Run(
            "[void][Guard]::Enable(); & \"$env:SystemRoot\\System32\\WindowsPowerShell\\v1.0\\powershell.exe\" -NoProfile -ExecutionPolicy Bypass -File \"{CHILD}\"",
            "Write-Output \"kind=$([Guard]::Read())\"");

        Assert.Contains("kind=0", output);
    }

    [Fact]
    public void ProcessHardening_FragtDenZustandDesEigenenProzessesAb()
    {
        // Der Test-Host selbst ist nie gehärtet; die Abfrage darf nicht fälschlich „aktiv“ melden.
        Assert.False(ProcessHardening.IsRedirectionGuardActive());
    }
}
