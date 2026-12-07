using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Security.Cryptography;

namespace Probe317;

/// <summary>Läuft als SYSTEM wie der geplante Helfer: sichern, Installer still starten, Agent je Sitzung starten, Rückweg.</summary>
internal static class Update
{
    private const int AlarmPort = 51501;
    private static readonly string Programm = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "HaelpMi");

    public static bool PortOffen() => IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Any(e => e.Port == AlarmPort);

    public static bool WartePort(bool offen, TimeSpan zeit)
    {
        var uhr = Stopwatch.StartNew();
        while (PortOffen() != offen) { if (uhr.Elapsed > zeit) return false; Thread.Sleep(50); }
        return true;
    }

    public static int[] AgentSitzungen()
    {
        var p = Process.GetProcessesByName("HaelpMi.Agent");
        try { return [.. p.Select(x => x.SessionId).Distinct().Order()]; } finally { foreach (var x in p) x.Dispose(); }
    }

    public static string Zyklen(string installer, string sicherung, int anzahl, string logOrdner)
    {
        List<string> zeilen = [];
        List<double> luecken = [], rueckwege = [];
        for (var i = 1; i <= anzahl; i++)
        {
            var sitzungen = Win.Sitzungen().Where(s => s.Nutzer.Length > 0).Select(s => s.Id).Order().ToArray();
            var uhr = Stopwatch.StartNew();
            if (Directory.Exists(sicherung)) Directory.Delete(sicherung, true);
            Kopiere(Programm, sicherung);
            var sichern = uhr.ElapsedMilliseconds;

            using var luecke = new Luecke();
            uhr.Restart();
            using (var p = Process.Start(installer, ["/VERYSILENT", "/SUPPRESSMSGBOXES", "/NORESTART", "/SP-", "/LOG=" + Path.Combine(logOrdner, $"update-{i}.log")]))
            {
                if (!p.WaitForExit(TimeSpan.FromMinutes(10))) throw new TimeoutException("Installer");
                if (p.ExitCode != 0) throw new InvalidOperationException($"Installer endete mit {p.ExitCode}");
            }
            var setup = uhr.ElapsedMilliseconds;
            StarteAgents(sitzungen);
            if (!WartePort(true, TimeSpan.FromMinutes(2))) throw new TimeoutException("Alarm-Port nach Update nicht offen");
            var (ms, auf) = luecke.Ende();
            luecken.Add(ms);
            var agents = AgentsWarten(sitzungen);

            // Die neue Nutzlast ist hier gleich der alten. Eine veränderte, eine fehlende und eine zusätzliche Datei zeigen,
            // dass der Rückweg wirklich den gesicherten Stand herstellt.
            var soll = Stand(sicherung);
            File.AppendAllText(Path.Combine(Programm, "HaelpMi.Notify.dll"), "verändert");
            File.Delete(Path.Combine(Programm, "HaelpMi.UpdateService.dll"));
            File.WriteAllText(Path.Combine(Programm, "neu-im-update.txt"), "");
            if (Stand(Programm) == soll) throw new InvalidOperationException("Vergleich erkennt die Veränderung nicht");

            using var rueck = new Luecke();
            uhr.Restart();
            BeendeAgents();
            var beendet = uhr.ElapsedMilliseconds;
            Directory.Delete(Programm, true);
            Kopiere(sicherung, Programm);
            var kopiert = uhr.ElapsedMilliseconds;
            StarteAgents(sitzungen);
            if (!WartePort(true, TimeSpan.FromMinutes(2))) throw new TimeoutException("Alarm-Port nach Rückweg nicht offen");
            var (rueckMs, rueckAuf) = rueck.Ende();
            rueckwege.Add(rueckMs);
            if (Stand(Programm) != soll) throw new InvalidOperationException("Rückweg hat den gesicherten Stand nicht hergestellt");
            AgentsWarten(sitzungen);
            zeilen.Add(FormattableString.Invariant($"Zyklus {i}: Sichern {sichern} ms, Installer {setup} ms, Unterbrechung {ms:0} ms (Port {auf}× geöffnet), Rückweg-Unterbrechung {rueckMs:0} ms (beendet nach {beendet} ms, kopiert nach {kopiert} ms, Port {rueckAuf}× geöffnet), Agent in Sitzung {agents}"));
        }
        zeilen.Add($"Unterbrechung Update: {Statistik.Ms(luecken)}");
        zeilen.Add($"Unterbrechung Rückweg: {Statistik.Ms(rueckwege)}");
        return string.Join("\n", zeilen);
    }

    /// <summary>Prüfsumme über alle relativen Pfade und Inhalte eines Ordners.</summary>
    private static string Stand(string ordner)
    {
        using var h = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var d in Directory.EnumerateFiles(ordner, "*", SearchOption.AllDirectories).Order(StringComparer.OrdinalIgnoreCase))
        {
            h.AppendData(System.Text.Encoding.UTF8.GetBytes(Path.GetRelativePath(ordner, d).ToLowerInvariant()));
            using var s = new FileStream(d, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            h.AppendData(SHA256.HashData(s));
        }
        return Convert.ToHexString(h.GetHashAndReset());
    }

    private static string AgentsWarten(int[] sitzungen)
    {
        var uhr = Stopwatch.StartNew();
        while (!AgentSitzungen().SequenceEqual(sitzungen))
        {
            if (uhr.Elapsed > TimeSpan.FromSeconds(30)) throw new InvalidOperationException($"Agent in Sitzung {string.Join(",", AgentSitzungen())}, erwartet {string.Join(",", sitzungen)}");
            Thread.Sleep(200);
        }
        return string.Join(",", sitzungen);
    }

    private static void StarteAgents(int[] sitzungen)
    {
        foreach (var s in sitzungen) Win.StarteInSitzung(s, Path.Combine(Programm, "HaelpMi.Agent.exe"), "--post-install");
    }

    public static void BeendeAgents()
    {
        foreach (var p in Process.GetProcessesByName("HaelpMi.Agent")) using (p) { p.Kill(); p.WaitForExit(10000); }
    }

    private static void Kopiere(string von, string nach)
    {
        // Robocopy: Exit-Codes unter 8 sind Erfolg.
        var (code, text) = Umgebung.Starte(Path.Combine(Environment.SystemDirectory, "robocopy.exe"), von, nach, "/MIR", "/R:2", "/W:1", "/NFL", "/NDL", "/NP", "/NJH");
        if (code >= 8) throw new IOException($"robocopy {code}: {text}");
    }

    /// <summary>Misst, wie lange der Alarm-Port nicht lauscht (Auflösung etwa 25 ms).</summary>
    private sealed class Luecke : IDisposable
    {
        private readonly Stopwatch _uhr = Stopwatch.StartNew();
        private readonly CancellationTokenSource _ende = new();
        private readonly Task _t;
        private double _zu = -1, _auf = -1;
        private int _oeffnungen;

        // Bis zum letzten Öffnen messen: Wird ein Agent beendet, kann der Agent einer anderen Sitzung den Port kurz übernehmen.
        public Luecke() => _t = Task.Run(() =>
        {
            var vorher = true;
            while (!_ende.IsCancellationRequested)
            {
                var offen = PortOffen();
                if (!offen && _zu < 0) _zu = _uhr.Elapsed.TotalMilliseconds;
                if (offen && !vorher) { _auf = _uhr.Elapsed.TotalMilliseconds; _oeffnungen++; }
                vorher = offen;
                Thread.Sleep(25);
            }
        });

        public (double Ms, int Oeffnungen) Ende()
        {
            Thread.Sleep(500);
            _ende.Cancel();
            _t.Wait();
            if (_zu < 0 || _auf < 0) throw new InvalidOperationException("Port-Lücke nicht erfasst");
            return (_auf - _zu, _oeffnungen);
        }

        public void Dispose() { _ende.Cancel(); _t.Wait(); }
    }
}
