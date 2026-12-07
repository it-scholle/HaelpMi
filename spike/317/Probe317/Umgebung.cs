using System.Diagnostics;
using System.DirectoryServices;
using System.Security;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text.Json;

namespace Probe317;

/// <summary>Wegwerfkonten, Aufrufe unter fremden Konten und als SYSTEM. Räumt nur Selbstangelegtes auf.</summary>
internal sealed class Umgebung(string ordner) : IDisposable
{
    public sealed record Konto(string Name, string Kennwort, string Sid);

    private readonly List<string> _konten = [];
    private int _nr;
    public string Ordner { get; } = ordner;
    public static string Exe => Environment.ProcessPath!;

    public Konto NeuesKonto(string name, params string[] gruppenSids)
    {
        var kennwort = "Aa1!" + Convert.ToHexString(RandomNumberGenerator.GetBytes(12));
        using var rechner = new DirectoryEntry($"WinNT://{Environment.MachineName},computer");
        using var nutzer = rechner.Children.Add(name, "user");
        nutzer.Invoke("SetPassword", kennwort);
        nutzer.CommitChanges();
        _konten.Add(name);
        foreach (var g in gruppenSids)
        {
            var gruppe = new SecurityIdentifier(g).Translate(typeof(NTAccount)).Value.Split('\\')[^1];
            using var e = new DirectoryEntry($"WinNT://{Environment.MachineName}/{gruppe},group");
            e.Invoke("Add", $"WinNT://{Environment.MachineName}/{name},user");
        }
        return new(name, kennwort, new NTAccount(Environment.MachineName, name).Translate(typeof(SecurityIdentifier)).Value);
    }

    public Antwort Als(Konto k, params string[] argumente)
    {
        var datei = Ausgabe();
        var pw = new SecureString();
        foreach (var c in k.Kennwort) pw.AppendChar(c);
        var psi = new ProcessStartInfo(Exe) { UseShellExecute = false, CreateNoWindow = true, UserName = k.Name, Domain = Environment.MachineName, Password = pw, LoadUserProfile = true, WorkingDirectory = Path.GetDirectoryName(Exe)! };
        foreach (var a in (string[])["--nach", datei, .. argumente]) psi.ArgumentList.Add(a);
        using var p = Process.Start(psi)!;
        if (!p.WaitForExit(TimeSpan.FromMinutes(5))) { p.Kill(true); return new(false, "Zeitlimit"); }
        return Lies(datei);
    }

    public Antwort Selbst(params string[] argumente)
    {
        var datei = Ausgabe();
        using var p = Process.Start(Exe, ["--nach", datei, .. argumente]);
        p.WaitForExit();
        return Lies(datei) with { };
    }

    public Antwort AlsSystem(TimeSpan zeitlimit, params string[] argumente)
    {
        var datei = Ausgabe();
        var name = "Spike317-" + Path.GetFileNameWithoutExtension(datei);
        var zeile = string.Join(" ", ((string[])["--nach", datei, .. argumente]).Select(a => "\"" + a + "\""));
        Aufgabe(name, "<UserId>S-1-5-18</UserId>", Exe, zeile);
        try
        {
            Schtasks("/Run", "/TN", name);
            var uhr = Stopwatch.StartNew();
            while (!File.Exists(datei))
            {
                if (uhr.Elapsed > zeitlimit) return new(false, "Zeitlimit SYSTEM-Aufgabe");
                Thread.Sleep(200);
            }
            return Lies(datei);
        }
        finally { Schtasks("/Delete", "/TN", name, "/F"); }
    }

    /// <param name="konto">Principal-Inhalt, z. B. UserId oder GroupId.</param>
    public static void Aufgabe(string name, string konto, string exe, string argumente)
    {
        var xml = Path.Combine(Path.GetTempPath(), name + ".xml");
        File.WriteAllText(xml, $"""
            <?xml version="1.0" encoding="UTF-16"?>
            <Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
              <Principals><Principal id="P">{konto}</Principal></Principals>
              <Settings><MultipleInstancesPolicy>Parallel</MultipleInstancesPolicy><DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries><ExecutionTimeLimit>PT0S</ExecutionTimeLimit><Priority>4</Priority></Settings>
              <Actions Context="P"><Exec><Command>{SecurityElement.Escape(exe)}</Command><Arguments>{SecurityElement.Escape(argumente)}</Arguments></Exec></Actions>
            </Task>
            """, System.Text.Encoding.Unicode);
        try { Schtasks("/Create", "/TN", name, "/XML", xml, "/F"); } finally { File.Delete(xml); }
    }

    public static void Schtasks(params string[] a)
    {
        var (code, text) = Starte("schtasks.exe", a);
        if (code != 0) throw new InvalidOperationException($"schtasks {string.Join(' ', a)}: {code} {text}");
    }

    public static (int Code, string Text) Starte(string exe, params string[] a)
    {
        var psi = new ProcessStartInfo(exe) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var x in a) psi.ArgumentList.Add(x);
        using var p = Process.Start(psi)!;
        var fehler = p.StandardError.ReadToEndAsync();
        var text = p.StandardOutput.ReadToEnd() + fehler.Result;
        p.WaitForExit();
        return (p.ExitCode, text.Trim());
    }

    public string Ausgabe() => Path.Combine(Ordner, "aus", $"{++_nr:000}.json");

    public static Antwort Lies(string datei) =>
        File.Exists(datei) ? JsonSerializer.Deserialize<Antwort>(File.ReadAllText(datei))! : new(false, "keine Antwort von Kindprozess");

    public void Dispose()
    {
        using var rechner = new DirectoryEntry($"WinNT://{Environment.MachineName},computer");
        foreach (var k in _konten)
            try { rechner.Children.Remove(rechner.Children.Find(k, "user")); } catch (Exception ex) { Console.WriteLine($"Konto {k} nicht entfernt: {ex.Message}"); }
    }
}
