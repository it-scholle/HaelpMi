using System.Diagnostics;

namespace HaelpMi.Core.UpdateService.Windows;

/// <summary>
/// Windows-Programme nur mit vollem Pfad und festem Arbeitsordner, ohne Shell und mit Argumentliste. Der Dienst läuft als SYSTEM;
/// ein Suchpfad oder der Arbeitsordner eines Nutzers darf nie eine Rolle spielen.
/// </summary>
public static class SystemTools
{
    public static string System32(string exe) => Path.Combine(Environment.SystemDirectory, exe);

    /// <returns>Exit-Code, -1 bei Zeitüberschreitung (der Prozess wird beendet).</returns>
    public static int Run(string exe, IEnumerable<string> arguments, TimeSpan timeout, string? workingDirectory = null)
    {
        var start = new ProcessStartInfo(exe)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = workingDirectory ?? Environment.SystemDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        using var process = Process.Start(start) ?? throw new InvalidOperationException($"{Path.GetFileName(exe)} ließ sich nicht starten.");
        process.OutputDataReceived += static (_, _) => { };
        process.ErrorDataReceived += static (_, _) => { };
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        if (process.WaitForExit(timeout))
        {
            process.WaitForExit();
            return process.ExitCode;
        }

        process.Kill(entireProcessTree: true);
        return -1;
    }
}
