using System.Diagnostics;
using System.Text;

namespace HaelpMi.E2E.Tests;

internal sealed record ProzessErgebnis(int ExitCode, string StdOut, string StdErr)
{
    public string Ausgabe => StdOut + StdErr;
}

internal static class Prozess
{
    public static ProzessErgebnis Ausfuehren(string exe, string argumente, TimeSpan? timeout = null)
    {
        var psi = new ProcessStartInfo(exe, argumente)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };

        using var p = Process.Start(psi) ?? throw new InvalidOperationException($"{exe} ließ sich nicht starten.");
        var stdout = p.StandardOutput.ReadToEndAsync();
        var stderr = p.StandardError.ReadToEndAsync();
        if (!p.WaitForExit(timeout ?? TimeSpan.FromSeconds(60)))
        {
            try { p.Kill(entireProcessTree: true); } catch (InvalidOperationException) { }
            throw new TimeoutException($"{exe} {argumente} hat sich nicht rechtzeitig beendet.");
        }

        return new ProzessErgebnis(p.ExitCode, stdout.Result, stderr.Result);
    }

    /// <summary>
    /// Per -EncodedCommand, damit Umlaute (z. B. "HälpMi Alarm") unabhängig von der Konsolen-Codepage ankommen.
    /// Liefert nur stdout: Windows PowerShell schreibt bei umgeleiteter Ausgabe Fortschrittsdatensätze als CLIXML nach stderr.
    /// </summary>
    public static string PowerShell(string skript, TimeSpan? timeout = null)
    {
        var kodiert = Convert.ToBase64String(Encoding.Unicode.GetBytes(skript));
        // Der PowerShell-Start brauchte auf den Test-VMs unter Last zeitweise mehr als 60 s.
        var ergebnis = Ausfuehren("powershell.exe", "-NoProfile -NonInteractive -EncodedCommand " + kodiert, timeout ?? TimeSpan.FromMinutes(3));
        if (ergebnis.ExitCode != 0)
        {
            throw new InvalidOperationException($"PowerShell-Aufruf fehlgeschlagen ({ergebnis.ExitCode}): {ergebnis.Ausgabe}");
        }

        return ergebnis.StdOut.Trim();
    }

    /// <summary>
    /// Startet über die Shell statt CreateProcess: die Inno-Installer verlangen per Manifest
    /// Adminrechte, CreateProcess scheitert daran (Fehler 740), ShellExecute erhöht über UAC.
    /// </summary>
    public static async Task<int> UeberShellStartenUndWartenAsync(string exe, string argumente, TimeSpan timeout)
    {
        using var p = Process.Start(new ProcessStartInfo(exe, argumente) { UseShellExecute = true })
            ?? throw new InvalidOperationException($"{exe} ließ sich nicht starten.");
        using var cts = new CancellationTokenSource(timeout);
        try
        {
            await p.WaitForExitAsync(cts.Token);
        }
        catch (OperationCanceledException)
        {
            throw new TimeoutException($"{Path.GetFileName(exe)} lief länger als {timeout}.");
        }

        return p.ExitCode;
    }

    public static int EigeneSitzung { get; } = Process.GetCurrentProcess().SessionId;

    public static bool LaeuftInEigenerSitzung(string prozessName)
    {
        var prozesse = Process.GetProcessesByName(prozessName);
        var gefunden = prozesse.Any(p => p.SessionId == EigeneSitzung);
        foreach (var p in prozesse) p.Dispose();
        return gefunden;
    }

    /// <summary>
    /// Kill wirkt asynchron: Ein Prozess mit offener Ein-/Ausgabe (z. B. Ton) kann noch Sekunden weiterleben und
    /// hält so die Einzelinstanz-Sperre und die Ports. Ein direkt danach gestarteter Agent beendet sich dann
    /// sofort wieder, deshalb erst zurückkehren, wenn der Prozess wirklich weg ist.
    /// </summary>
    public static void Beenden(string prozessName)
    {
        foreach (var p in Process.GetProcessesByName(prozessName))
        {
            using (p)
            {
                bool beendet;
                try
                {
                    p.Kill(entireProcessTree: true);
                    beendet = p.WaitForExit(BeendenTimeout);
                }
                catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
                {
                    // Bereits beendet oder fremde Sitzung.
                    continue;
                }

                if (!beendet)
                {
                    throw new InvalidOperationException(
                        $"{prozessName} (PID {p.Id}) läuft {BeendenTimeout.TotalSeconds:0} s nach dem Beenden noch; " +
                        "ein danach gestarteter Agent fände die Einzelinstanz-Sperre belegt und beendete sich sofort.");
                }
            }
        }
    }

    private static readonly TimeSpan BeendenTimeout = TimeSpan.FromSeconds(30);
}
