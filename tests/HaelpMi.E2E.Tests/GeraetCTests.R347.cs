using System.Net;
using System.Net.Sockets;
using HaelpMi.Core.Models;
using HaelpMi.Installer.Tests;
using Xunit;
using static HaelpMi.E2E.Tests.HaelpMiApp;

namespace HaelpMi.E2E.Tests;

public partial class GeraetCTests
{
    private static readonly TimeSpan BindLogFrist = TimeSpan.FromSeconds(60);

    /// <summary>
    /// T57 (#347): Ein fremdes Programm belegt den Port der Alarm-Rückmeldung (51505), bevor der Agent startet. Der Agent meldet
    /// das als WARNUNG im Betriebs-Log und bindet den Port nach der Freigabe von selbst. Nur C, ohne Gegenstück; läuft nach T47
    /// und lässt den Agent wie vorgefunden laufend zurück.
    /// </summary>
    [Fact, TestPriority(55), Trait("Bereich", "R347")]
    public Task T57_Regression347_BelegterPortWirdGemeldetUndSpaeterGebunden() =>
        Artefakte.SichereAsync(nameof(T57_Regression347_BelegterPortWirdGemeldetUndSpaeterGebunden), async () =>
        {
            var port = AppConstants.AlarmFeedbackTcpPort;
            var logDatei = Path.Combine(E2EUmgebung.DatenOrdner, "agent.log");
            TcpListener? fremd = null;
            try
            {
                BeendeAlles();
                await Task.Delay(TimeSpan.FromSeconds(2));
                var ab = LogLaenge(logDatei);

                fremd = new TcpListener(IPAddress.Any, port);
                fremd.Start();
                StarteAgentUeberAutostart();
                await WarteAufAgentAsync(TimeSpan.FromSeconds(60));

                await WarteBisAsync(
                    () => NeueLogZeilen(logDatei, ab).Any(z => z.Contains("Alarmrückmeldung", StringComparison.Ordinal)
                        && z.Contains("WARNUNG", StringComparison.Ordinal) && z.Contains($"Port {port}", StringComparison.Ordinal)),
                    BindLogFrist,
                    () => $"T57: agent.log enthält keine WARNUNG zum belegten Port {port}. Zeilen seit dem Start: {string.Join(" | ", NeueLogZeilen(logDatei, ab))}");

                fremd.Stop();
                fremd = null;

                await WarteBisAsync(
                    () => NeueLogZeilen(logDatei, ab).Any(z => z.Contains("gebunden", StringComparison.Ordinal) && z.Contains($"Port {port}", StringComparison.Ordinal)),
                    TimeSpan.FromSeconds(120),
                    () => $"T57: Der Agent bindet den freigegebenen Port {port} nicht nachträglich. Zeilen seit dem Start: {string.Join(" | ", NeueLogZeilen(logDatei, ab))}");
            }
            finally
            {
                fremd?.Stop();
                BeendeAlles();
                await Task.Delay(TimeSpan.FromSeconds(2));
                await StarteAgentAsync();
            }
        });

    private static long LogLaenge(string datei) => File.Exists(datei) ? new FileInfo(datei).Length : 0;

    private static List<string> NeueLogZeilen(string datei, long ab)
    {
        var zeilen = new List<string>();
        if (!File.Exists(datei))
        {
            return zeilen;
        }

        try
        {
            using var stream = new FileStream(datei, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            stream.Seek(Math.Min(ab, stream.Length), SeekOrigin.Begin);
            using var leser = new StreamReader(stream);
            while (leser.ReadLine() is { } zeile)
            {
                zeilen.Add(zeile);
            }
        }
        catch (IOException)
        {
            // Der Agent schreibt gerade; der nächste Versuch liest weiter.
        }

        return zeilen;
    }
}
