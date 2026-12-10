using System.Net;
using System.Net.Sockets;
using HaelpMi.Core.Diagnostics;

namespace HaelpMi.Core.Networking;

/// <summary>
/// Meldungen und Wartezeiten, wenn ein Dienst seinen TCP-Port nicht binden kann. Ein belegter Alarmport darf nie still
/// bleiben (das Gerät verpasst sonst unbemerkt Alarme), ist bei Fast User Switching aber auch der Normalfall.
/// Darum unterscheidet das Log „belegt, Primary erreichbar“ (INFO) von „belegt, niemand antwortet“ (WARNUNG).
/// </summary>
internal static class PortBindung
{
    private const string Loesungsweg =
        "Ein anderes Programm oder ein Restprozess belegt den Port. Mit `netstat -ano | findstr :<Port>` den Prozess suchen und beenden, " +
        "danach den PC neu starten; HälpMi versucht es mit wachsendem Abstand weiter. Siehe docs/betrieb.md, Abschnitt „Logs“.";

    public static void MeldeBelegtMitPrimary(string modul, int port, SocketError code) =>
        BetriebsLog.Info(modul, $"Port {port} ist belegt (Fehlercode {code}), die Primary-Instanz ist erreichbar. Diese Sitzung arbeitet als Satellite.");

    public static void MeldeBelegtOhneAntwort(string modul, int port, SocketError code, int versuche) =>
        BetriebsLog.Warnung(modul, $"Port {port} lässt sich nicht binden (Fehlercode {code}) und niemand antwortet darauf, Versuch {versuche}. " +
            "Das Gerät kann so keine Alarme oder Rückmeldungen empfangen. " + Loesungsweg.Replace("<Port>", port.ToString()));

    public static void MeldeGebunden(string modul, int port, int versuche) =>
        BetriebsLog.Info(modul, $"Port {port} ist nach {versuche} Versuchen gebunden, das Gerät empfängt wieder.");

    /// <summary>true, wenn auf dem lokalen Port jemand eine Verbindung annimmt (kurzer Test, nur im Fehlerfall).</summary>
    public static bool AntwortetLokal(int port, TimeSpan timeout)
    {
        try
        {
            using var client = new TcpClient();
            return client.ConnectAsync(IPAddress.Loopback, port).Wait(timeout) && client.Connected;
        }
        catch (Exception ex) when (ex is SocketException or AggregateException or ObjectDisposedException)
        {
            return false;
        }
    }
}

/// <summary>
/// Wachsender Abstand für Bind-Wiederholungen: verdoppelt sich bis zur Obergrenze, mit etwas Zufall gegen Gleichtakt mehrerer
/// Sitzungen. Läuft nur im Fehlerfall, kein Heartbeat.
/// </summary>
internal sealed class BindBackoff(TimeSpan start, TimeSpan obergrenze, Random? zufall = null)
{
    private readonly Random _zufall = zufall ?? Random.Shared;
    private TimeSpan _aktuell = start;

    public int Versuche { get; private set; }

    public TimeSpan Naechster()
    {
        Versuche++;
        var basis = _aktuell;
        _aktuell = TimeSpan.FromTicks(Math.Min(obergrenze.Ticks, _aktuell.Ticks * 2));
        var jitter = 0.75 + _zufall.NextDouble() * 0.5;
        return TimeSpan.FromTicks(Math.Min(obergrenze.Ticks, (long)(basis.Ticks * jitter)));
    }
}
