using System.Diagnostics;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text.Json;
using Probe317;

Console.OutputEncoding = System.Text.Encoding.UTF8;
if (args is ["lauf", ..]) return Lauf.Alles(args[1], args[2], args.Length > 3 ? args[3] : "Lauf");

string? nach = null;
if (args is ["--nach", var d, ..]) { nach = d; args = args[2..]; }
var antwort = Antwort.Versuche(() => Befehl(args));
if (nach is null) { Console.WriteLine(antwort); return antwort.Ok ? 0 : 1; }
File.WriteAllText(nach + ".tmp", JsonSerializer.Serialize(antwort));
File.Move(nach + ".tmp", nach, true);
return 0;

static string Befehl(string[] a)
{
    switch (a[0])
    {
        case "wer": return JsonSerializer.Serialize(Wer.Jetzt());
        case "signiere": return Schluessel.Signiere(a[1]);
        case "exportiere": return Schluessel.Exportiere(a[1]);
        case "lockere": return Schluessel.Lockere(a[1]);
        case "rechte": return Schluessel.AendereRechte(a[1], a[2]);
        case "loesche": return Schluessel.Loesche(a[1]);
        case "erzeuge": Schluessel.Erzeuge(a[1], ""); return "";
        case "schluesselzeiten": return Schluessel.Zeiten(a[1]);
        case "kettenzeiten": return Ausweise.Zeiten();
        case "netz": return $"PID {Environment.ProcessId}; " + Ausweise.Netz(a[1] == "ja");
        case "lies": return $"{File.ReadAllBytes(a[1]).Length} Byte";
        case "junction":
            var (c, t) = Umgebung.Starte("cmd.exe", "/c", "mklink", "/J", a[1], a[2]);
            return c == 0 ? "" : throw new IOException(t);
        case "schreibe":
            if (a[2] == "guard") Win.RedirectionGuardEin();
            File.WriteAllText(a[1], "geschrieben");
            return $"RedirectionGuard {Win.RedirectionGuardAktiv()}";
        case "starte":
            var uhr = Stopwatch.StartNew();
            using (var p = Process.Start(a[1], a[2..]))
            {
                if (!p.WaitForExit(TimeSpan.FromMinutes(8))) { p.Kill(true); throw new TimeoutException(a[1]); }
                return $"Exit {p.ExitCode}, {uhr.ElapsedMilliseconds} ms";
            }
        case "starte-erhoeht":
            var psi = new ProcessStartInfo(a[1]) { UseShellExecute = true, Verb = "runas" };
            foreach (var x in a[2..]) psi.ArgumentList.Add(x);
            using (var p = Process.Start(psi)!)
            {
                if (!p.WaitForExit(TimeSpan.FromMinutes(4))) throw new TimeoutException(a[1]);
                return $"selbst erhöht: {Win.Erhoeht()}; Exit {p.ExitCode}";
            }
        case "je-sitzung":
            foreach (var s in Win.Sitzungen().Where(s => s.Nutzer.Length > 0))
                Win.StarteInSitzung(s.Id, Umgebung.Exe, $"--nach \"{Path.Combine(a[1], $"sitzung-{s.Id}.json")}\" wer");
            return "";
        case "aufgabe-je-sitzung":
            dynamic dienst = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service")!)!;
            dienst.Connect();
            var aufgabe = dienst.GetFolder("\\").GetTask(a[1]);
            const int MitSitzungsId = 4; // TASK_RUN_USE_SESSION_ID
            foreach (var s in Win.Sitzungen().Where(s => s.Nutzer.Length > 0)) aufgabe.RunEx(null, MitSitzungsId, s.Id, null);
            return "";
        case "update": return Update.Zyklen(a[1], a[2], int.Parse(a[3]), a[4]);
        default: throw new ArgumentException(a[0]);
    }
}

internal sealed record Wer(string Nutzer, string Sid, int Sitzung, string SitzungsNutzer, bool Erhoeht, bool RedirectionGuard, string Fensterstation, string Profil)
{
    public static Wer Jetzt()
    {
        using var id = WindowsIdentity.GetCurrent();
        using var p = Process.GetCurrentProcess();
        return new(id.Name, id.User!.Value, p.SessionId, Win.SitzungsNutzer(p.SessionId), Win.Erhoeht(), Win.RedirectionGuardAktiv(), Win.Fensterstation(), Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData));
    }

    public static Wer Aus(string datei)
    {
        var a = Umgebung.Lies(datei);
        return a.Ok ? JsonSerializer.Deserialize<Wer>(a.Text)! : throw new IOException($"{datei}: {a.Text}");
    }
}

internal static class Lauf
{
    private static readonly TimeSpan Kurz = TimeSpan.FromMinutes(5);

    /// <param name="ordner">Arbeitsordner, für alle Konten les- und schreibbar.</param>
    /// <param name="setups">Ordner mit Spike-Guard.exe, Spike-OhneGuard.exe, HaelpMi-User-Setup.exe, HaelpMi-Update.exe.</param>
    public static int Alles(string ordner, string setups, string titel)
    {
        var b = new Bericht();
        Directory.CreateDirectory(Path.Combine(ordner, "aus"));
        Oeffne(ordner);
        using (var u = new Umgebung(ordner))
        {
            b.Messung($"Windows {Environment.OSVersion.Version}, {Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion", "ProductName", "?")}, {Environment.ProcessorCount} Kerne; Start als {JsonSerializer.Serialize(Wer.Jetzt())}");
            b.Messung("UAC EnableLUA=" + Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System", "EnableLUA", "?"));
            var anna = u.NeuesKonto("spike317a", "S-1-5-32-545");
            var bert = u.NeuesKonto("spike317b", "S-1-5-32-545", "S-1-5-32-555");
            var fremd = u.NeuesKonto("spike317adm", "S-1-5-32-544");
            b.Abschnitt("K Schlüssel", () => Keys(b, u, anna, bert));
            b.Abschnitt("X Ausweise", () => { Ausweise.Alle(b); Netz(b, u); b.Messung(u.Selbst("kettenzeiten").Text); });
            b.Abschnitt("R RedirectionGuard", () => Guard(b, u, anna, setups));
            b.Abschnitt("F fremdes Administratorkonto", () => Fremd(b, u, fremd, setups));
            b.Abschnitt("S Sitzungen", () => Sitzungen(b, u, bert));
            b.Abschnitt("U Update", () => Produkt(b, u, setups));
            foreach (var s in Win.Sitzungen().Where(s => s.Nutzer.EndsWith("\\spike317b", StringComparison.OrdinalIgnoreCase))) Win.Abmelden(s.Id);
        }
        File.WriteAllText(Path.Combine(ordner, "bericht.json"), JsonSerializer.Serialize(b, Bericht.Json));
        File.WriteAllText(Path.Combine(ordner, "bericht.md"), b.Markdown(titel));
        return b.Zeilen.All(z => z.Ok) ? 0 : 1;
    }

    private static void Oeffne(string ordner)
    {
        var info = new DirectoryInfo(ordner);
        var acl = info.GetAccessControl();
        acl.AddAccessRule(new(new SecurityIdentifier(WellKnownSidType.BuiltinUsersSid, null), FileSystemRights.Modify, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
        info.SetAccessControl(acl);
    }

    private static void Keys(Bericht b, Umgebung u, Umgebung.Konto anna, Umgebung.Konto bert)
    {
        var id = Guid.NewGuid().ToString("N")[..8];
        string geraet = $"Spike317-Geraet-{id}", admin = $"Spike317-Admin-{id}", vorab = $"Spike317-Vorab-{id}";
        // IU = interaktiv angemeldet: schließt reine Netzanmeldungen aus.
        const string Basis = "D:P(A;;GA;;;SY)(A;;GA;;;BA)";
        try
        {
            Schluessel.Erzeuge(geraet, Basis + "(A;;GR;;;IU)");
            Schluessel.Erzeuge(admin, Basis + $"(A;;GR;;;{anna.Sid})");
            b.Messung("Zugriffsliste Geräteschlüssel: " + Schluessel.Rechte(geraet));
            b.Messung("Zugriffsliste Admin-Schlüssel: " + Schluessel.Rechte(admin).Replace(anna.Sid, "<SID Anna>"));

            b.Pruefe("K1", "Geräteschlüssel: Standardnutzer Anna signiert", true, u.Als(anna, "signiere", geraet));
            b.Pruefe("K2", "Geräteschlüssel: Standardnutzer Bert signiert", true, u.Als(bert, "signiere", geraet));
            b.Pruefe("K3", "Admin-Schlüssel: berechtigte Nutzerin Anna signiert", true, u.Als(anna, "signiere", admin));
            b.Pruefe("K4", "Admin-Schlüssel: anderer Nutzer Bert signiert", false, u.Als(bert, "signiere", admin));
            b.Pruefe("K5", "SYSTEM signiert mit dem Geräteschlüssel", true, u.AlsSystem(Kurz, "signiere", geraet));
            b.Pruefe("K6", "Anna exportiert den Geräteschlüssel", false, u.Als(anna, "exportiere", geraet));
            b.Pruefe("K6a", "Administrator exportiert den Geräteschlüssel über die CNG-Schnittstelle", false, Antwort.Versuche(() => Schluessel.Exportiere(geraet)));
            b.Pruefe("K7", "Anna lockert die Exportrichtlinie", false, u.Als(anna, "lockere", geraet));
            b.Pruefe("K8", "Anna ändert die Zugriffsliste ihres Admin-Schlüssels", false, u.Als(anna, "rechte", admin, "D:(A;;GA;;;WD)"));
            b.Pruefe("K9", "Anna löscht den Geräteschlüssel", false, u.Als(anna, "loesche", geraet));
            b.Gleich("K9b", "Geräteschlüssel danach noch da", "True", Schluessel.Existiert(geraet).ToString());
            b.Pruefe("K10", "Bert liest die Schlüsseldatei des Admin-Schlüssels", false, u.Als(bert, "lies", Schluessel.Datei(admin)));

            b.Pruefe("K11", "Standardnutzer Bert schiebt vor der Installation einen Maschinenschlüssel unter dem geplanten Namen unter", false, u.Als(bert, "erzeuge", vorab));
            b.Gleich("K11b", "untergeschobener Schlüssel vorhanden", "False", Schluessel.Existiert(vorab).ToString());
            Schluessel.Erzeuge(vorab, Basis + $"(A;;GR;;;{bert.Sid})");
            b.Pruefe("K12", "vorhandener Schlüssel mit Recht für Bert: Bert signiert", true, u.Als(bert, "signiere", vorab));
            b.Pruefe("K13", "erneutes Anlegen ohne Überschreiben (Reparatur behält den Schlüssel)", false, Antwort.Versuche(() => { Schluessel.Erzeuge(vorab, Basis); return ""; }));
            b.Pruefe("K14", "Anlegen mit Überschreiben", true, Antwort.Versuche(() => { Schluessel.Erzeuge(vorab, Basis, true); return ""; }));
            b.Pruefe("K15", "Bert signiert nach dem Überschreiben (alte Rechte wirken nach)", false, u.Als(bert, "signiere", vorab));
            b.Messung("als Standardnutzer, " + u.Als(anna, "schluesselzeiten", geraet).Text);
        }
        finally { foreach (var n in (string[])[geraet, admin, vorab]) if (Schluessel.Existiert(n)) Schluessel.Loesche(n); }
    }

    private static void Netz(Bericht b, Umgebung u)
    {
        Umgebung.Starte("wevtutil.exe", "sl", "Microsoft-Windows-CAPI2/Operational", "/e:true");
        try
        {
            var aus = u.Selbst("netz", "nein");
            var an = u.Selbst("netz", "ja");
            b.Gleich("X11", "Netzabrufe mit NoCheck und DisableCertificateDownloads", "0 Abrufe; mit Zwischenstelle: True, ohne: False", Kern(aus.Text));
            b.Gleich("X11g", "Gegenprobe: mit erlaubten Abrufen fragt Windows den Testserver", "True", (!Kern(an.Text).StartsWith("0 ", StringComparison.Ordinal)).ToString());
            b.Messung($"Ketten mit Netzverweisen: Abruf aus: {aus.Text}; Abruf an: {an.Text}");
            Thread.Sleep(2000);
            b.Gleich("X12", "CAPI2-Protokoll: Netzabrufe (Ereignis 53) des Prüfprozesses", "0", Ereignisse(aus.Text).ToString());
            b.Gleich("X12g", "Gegenprobe: CAPI2-Protokoll zeigt die erlaubten Abrufe", "True", (Ereignisse(an.Text) > 0).ToString());
        }
        finally { Umgebung.Starte("wevtutil.exe", "sl", "Microsoft-Windows-CAPI2/Operational", "/e:false"); }

        static string Kern(string t) => string.Join("; ", t.Split("; ")[1..3]);
        static int Ereignisse(string t)
        {
            var pid = t.Split(';')[0].Replace("PID ", "");
            var (_, text) = Umgebung.Starte("wevtutil.exe", "qe", "Microsoft-Windows-CAPI2/Operational", $"/q:*[System[(EventID=53) and Execution[@ProcessID={pid}]]]", "/f:xml");
            return text.Split("<EventID>53<").Length - 1;
        }
    }

    private static void Guard(Bericht b, Umgebung u, Umgebung.Konto anna, string setups)
    {
        var offen = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Spike317");
        var ziel = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Spike317Ziel");
        Directory.CreateDirectory(offen);
        Oeffne(offen);
        Directory.CreateDirectory(ziel);
        try
        {
            b.Pruefe("R0", "Standardnutzerin schreibt direkt in den geschützten Ordner", false, u.Als(anna, "schreibe", Path.Combine(ziel, "direkt.txt"), "-"));
            b.Pruefe("R1", "Standardnutzerin ersetzt den Datenordner durch eine Junction auf den geschützten Ordner", true, u.Als(anna, "junction", Path.Combine(offen, "nutzer"), ziel));
            Directory.CreateDirectory(Path.Combine(offen, "normal"));
            b.Pruefe("R2", "Administrator legt eine Junction an", true, Antwort.Versuche(() => { var (c, t) = Umgebung.Starte("cmd.exe", "/c", "mklink", "/J", Path.Combine(offen, "admin"), ziel); return c == 0 ? "" : throw new IOException(t); }));

            Installiere("R3", "Installer als SYSTEM mit RedirectionGuard=yes, normaler Ordner", "Spike-Guard.exe", "normal", true);
            Installiere("R4", "Installer als SYSTEM mit RedirectionGuard=yes folgt der Nutzer-Junction", "Spike-Guard.exe", "nutzer", false);
            Installiere("R5", "Gegenprobe: RedirectionGuard=no folgt der Nutzer-Junction", "Spike-OhneGuard.exe", "nutzer", true);
            Installiere("R6", "RedirectionGuard=yes folgt der Administrator-Junction", "Spike-Guard.exe", "admin", true);

            var datei = Path.Combine(offen, "nutzer", "helfer.txt");
            b.Pruefe("R7", "Helfer (.NET) als SYSTEM mit selbst gesetztem RedirectionGuard folgt der Nutzer-Junction", false, u.AlsSystem(Kurz, "schreibe", datei, "guard"));
            b.Pruefe("R7g", "Gegenprobe: Helfer ohne RedirectionGuard folgt ihr", true, u.AlsSystem(Kurz, "schreibe", datei, "-"));
        }
        finally
        {
            // Junctions einzeln und nicht rekursiv entfernen, damit der Zielinhalt nicht über sie gelöscht wird.
            foreach (var j in (string[])["nutzer", "admin"]) if (Directory.Exists(Path.Combine(offen, j))) Directory.Delete(Path.Combine(offen, j), false);
            Directory.Delete(offen, true);
            Directory.Delete(ziel, true);
        }

        void Installiere(string nr, string text, string setup, string unterordner, bool erwartet)
        {
            var zielDatei = Path.Combine(offen, unterordner, "marke.txt");
            File.Delete(Path.Combine(unterordner == "normal" ? Path.Combine(offen, "normal") : ziel, "marke.txt"));
            var log = Path.Combine(u.Ordner, $"mini-{nr}.log");
            var a = u.AlsSystem(Kurz, ["starte", Path.Combine(setups, setup), .. MiniArgs(u, nr, unterordner, log)]);
            b.Messung($"{nr}: {a.Text}; {string.Join(" | ", File.ReadLines(log).Where(z => z.Contains("RedirectionGuard", StringComparison.OrdinalIgnoreCase) || z.Contains("448") || z.Contains("Spike:")).Select(z => z[(z.IndexOf("   ", StringComparison.Ordinal) + 3)..]).Take(8))}");
            b.Pruefe(nr, text, erwartet, new(File.Exists(Path.Combine(unterordner == "normal" ? Path.Combine(offen, "normal") : ziel, "marke.txt")), a.Text));
            if (nr != "R3") return;
            var wer = Wer.Aus(Path.Combine(u.Ordner, "R3-run.json"));
            var ursprung = Wer.Aus(Path.Combine(u.Ordner, "R3-original.json"));
            b.Gleich("R3a", "[Run] im SYSTEM-Installer läuft als", "S-1-5-18, Sitzung 0", $"{wer.Sid}, Sitzung {wer.Sitzung}");
            b.Gleich("R3b", "[Run] mit runasoriginaluser läuft im SYSTEM-Installer ebenfalls als", "S-1-5-18, Sitzung 0", $"{ursprung.Sid}, Sitzung {ursprung.Sitzung}");
            b.Messung($"RedirectionGuard an Kindprozesse des SYSTEM-Installers vererbt: {wer.RedirectionGuard} (runasoriginaluser: {ursprung.RedirectionGuard})");
        }
    }

    private static string[] MiniArgs(Umgebung u, string nr, string unterordner, string log) =>
        ["/VERYSILENT", "/SUPPRESSMSGBOXES", "/NORESTART", "/SP-", "/LOG=" + log, "/ordner=" + unterordner, "/aus=" + Path.Combine(u.Ordner, nr), "/probe=" + Umgebung.Exe];

    private static void Fremd(Bericht b, Umgebung u, Umgebung.Konto fremd, string setups)
    {
        var ich = Wer.Jetzt();
        var log = Path.Combine(u.Ordner, "fremd.log");
        // Nachgestellt: In der Sitzung des angemeldeten Nutzers läuft der Installer mit dem Token eines anderen Administrators.
        var a = u.Als(fremd, ["starte-erhoeht", Path.Combine(setups, "Spike-Guard.exe"), .. MiniArgs(u, "F", "fremd", log)]);
        b.Pruefe("F1", "Installer mit fremdem Administratorkonto in der Sitzung des angemeldeten Nutzers", true, a);
        var wer = Wer.Aus(Path.Combine(u.Ordner, "F-run.json"));
        b.Gleich("F2", "{username} im Installer (heute in installed-by.json)", fremd.Name, Marke(log, "username"));
        b.Gleich("F3", "Installer-Prozess läuft erhöht als", $"{fremd.Sid} True", $"{wer.Sid} {wer.Erhoeht}");
        b.Gleich("F4", "Sitzungsnutzer laut WTSQuerySessionInformation ist die angemeldete Person", ich.SitzungsNutzer, wer.SitzungsNutzer);
        b.Pruefe("F5", "SID aus Domäne\\Name des Sitzungsnutzers auflösbar und richtig", true, Antwort.Versuche(() =>
            new NTAccount(wer.SitzungsNutzer).Translate(typeof(SecurityIdentifier)).Value == ich.Sid ? "" : throw new InvalidOperationException("andere SID")));
        b.Messung($"Startmenü-Ordner {{userprograms}} zeigt auf das Profil von: {Marke(log, "userprograms")}");
        var daten = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Spike317");
        if (Directory.Exists(daten)) Directory.Delete(daten, true);

        static string Marke(string log, string name) => File.ReadLines(log).Select(z => z.Split($"Spike:{name}=")).First(t => t.Length == 2)[1].Trim();
    }

    private static void Sitzungen(Bericht b, Umgebung u, Umgebung.Konto bert)
    {
        ZweiteSitzung(b, bert);
        var alle = Win.Sitzungen().Where(s => s.Nutzer.Length > 0).ToList();
        b.Messung("Sitzungen: " + string.Join("; ", Win.Sitzungen().Select(s => $"{s.Id} {s.Zustand} {s.Nutzer}")));
        b.Gleich("S0", "zwei Nutzer gleichzeitig angemeldet", "True", (alle.Count >= 2).ToString());

        var direkt = Directory.CreateDirectory(Path.Combine(u.Ordner, "direkt")).FullName;
        b.Pruefe("S1", "SYSTEM startet je Sitzung per WTSQueryUserToken und CreateProcessAsUser", true, u.AlsSystem(Kurz, "je-sitzung", direkt));
        foreach (var s in alle) Vergleiche("S2", s, Path.Combine(direkt, $"sitzung-{s.Id}.json"));

        // Wie der Autostart des Produkts: eine Aufgabe für die Gruppe Benutzer, hier gezielt je Sitzung gestartet.
        const string Name = "Spike317-Gruppenaufgabe";
        var gruppe = Directory.CreateDirectory(Path.Combine(u.Ordner, "aufgabe")).FullName;
        Umgebung.Aufgabe(Name, "<GroupId>S-1-5-32-545</GroupId><RunLevel>LeastPrivilege</RunLevel>", "cmd.exe", $"/c \"\"{Umgebung.Exe}\" --nach \"{gruppe}\\%USERNAME%.json\" wer\"");
        try
        {
            b.Pruefe("S3", "SYSTEM startet die Autostart-Aufgabe gezielt je Sitzung (RunEx mit Sitzungs-ID)", true, u.AlsSystem(Kurz, "aufgabe-je-sitzung", Name));
            foreach (var s in alle) Vergleiche("S4", s, Path.Combine(gruppe, s.Nutzer.Split('\\')[1] + ".json"));
        }
        finally { Umgebung.Schtasks("/Delete", "/TN", Name, "/F"); }

        void Vergleiche(string nr, Win.Sitzung s, string datei)
        {
            for (var i = 0; i < 60 && !File.Exists(datei); i++) Thread.Sleep(500);
            var w = Wer.Aus(datei);
            // Das eingebaute Administratorkonto (RID 500) hat kein eingeschränktes Token; dort ist „erhöht“ das normale Verhalten von Windows.
            b.Gleich(nr, $"Prozess in Sitzung {s.Id} ({s.Zustand}): Nutzer, Sitzung, erhöht, Fensterstation", $"{s.Nutzer}, {s.Id}, {w.Sid.EndsWith("-500", StringComparison.Ordinal)}, WinSta0", $"{w.Nutzer}, {w.Sitzung}, {w.Erhoeht}, {w.Fensterstation}");
        }
    }

    /// <summary>RDP-Verbindung des PCs mit sich selbst, damit ohne Mensch ein zweiter Nutzer angemeldet ist.</summary>
    private static void ZweiteSitzung(Bericht b, Umgebung.Konto bert)
    {
        const string Server = @"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\Terminal Server";
        Microsoft.Win32.Registry.SetValue(Server, "fDenyTSConnections", 0);
        Microsoft.Win32.Registry.SetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Terminal Server Client", "AuthenticationLevelOverride", 0);
        const string Ziel = "127.0.0.2";
        Umgebung.Starte("cmdkey.exe", $"/generic:TERMSRV/{Ziel}", $"/user:{Environment.MachineName}\\{bert.Name}", $"/pass:{bert.Kennwort}");
        try
        {
            Process.Start("mstsc.exe", [$"/v:{Ziel}", "/w:1024", "/h:768"]);
            for (var i = 0; i < 120; i++)
            {
                if (Win.Sitzungen().Any(s => s.Nutzer.EndsWith("\\" + bert.Name, StringComparison.OrdinalIgnoreCase))) { Thread.Sleep(15000); return; }
                Thread.Sleep(1000);
            }
            b.Messung("Keine zweite Sitzung per RDP-Schleife: " + string.Join("; ", Process.GetProcessesByName("mstsc").Select(p => p.MainWindowTitle)));
        }
        finally { Umgebung.Starte("cmdkey.exe", $"/delete:TERMSRV/{Ziel}"); }
    }

    private static void Produkt(Bericht b, Umgebung u, string setups)
    {
        var daten = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "HaelpMi");
        var programm = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "HaelpMi");
        if (Directory.Exists(programm)) throw new InvalidOperationException("HälpMi ist schon installiert, Messung nur auf einer frischen Umgebung.");
        Directory.CreateDirectory(daten);
        var settings = Path.Combine(daten, "settings.json");
        var einstellungen = JsonSerializer.Serialize(new { DeviceId = Guid.NewGuid(), ComputerName = Environment.MachineName, RoomName = "Spike", RoomNumber = "317", IncomingSoundId = "ton-1", Role = 0, CustomerGroupId = Guid.NewGuid(), AppliedConfigVersion = 0, FirstRunCompleted = true });
        File.WriteAllText(settings, einstellungen);
        b.Pruefe("U1", "Grundinstallation (User-Installer, still)", true, Grund("grund.log"));
        b.Gleich("U2", "Agent lauscht auf dem Alarm-Port", "True", Update.WartePort(true, TimeSpan.FromMinutes(2)).ToString());
        // Der Installer startet den Agent hier erhöht, weil schon der Aufrufer erhöht ist. Vergleichswerte erst danach nehmen: Der Agent schreibt settings.json beim ersten Start.
        Thread.Sleep(5000);
        var vorher = (Hash(Path.Combine(programm, "deployment.json")), Hash(Path.Combine(programm, "installed-by.json")), GeraeteId(settings));
        var sicherung = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Spike317Sicherung");

        var a = u.AlsSystem(TimeSpan.FromMinutes(40), "update", Path.Combine(setups, "HaelpMi-Update.exe"), sicherung, "5", u.Ordner);
        b.Pruefe("U3", "fünfmal: stiller Update-Installer als SYSTEM, Agent je Sitzung, Rückweg aus der Sicherung", true, a.Ok ? a with { Text = "" } : a);
        foreach (var z in a.Text.Split('\n')) b.Messung(z);

        // Zum Schluss einmal ohne Rückweg, damit der aktualisierte Stand geprüft wird.
        b.Pruefe("U4", "Update-Installer als SYSTEM, ohne Rückweg", true, u.AlsSystem(Kurz, "starte", Path.Combine(setups, "HaelpMi-Update.exe"), "/VERYSILENT", "/SUPPRESSMSGBOXES", "/NORESTART", "/SP-", "/LOG=" + Path.Combine(u.Ordner, "update-ende.log")));
        b.Gleich("U5", "deployment.json, installed-by.json und Geräte-ID unverändert", vorher.ToString(), (Hash(Path.Combine(programm, "deployment.json")), Hash(Path.Combine(programm, "installed-by.json")), GeraeteId(settings)).ToString());
        const string Uninstall = @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\{4B6C0A6E-6D9C-4A2E-8C7E-2E7B7E1A5F3D}_is1";
        b.Gleich("U6", "Version in „Installierte Apps“", "99.0.0", Microsoft.Win32.Registry.GetValue(Uninstall, "DisplayVersion", "")?.ToString() ?? "");
        b.Gleich("U7", "Update-Installer startet keinen Agent", "0", Update.AgentSitzungen().Length.ToString());

        b.Pruefe("U8", "Deinstallation nach dem Update", true, u.Selbst("starte", Path.Combine(programm, "unins000.exe"), "/VERYSILENT", "/SUPPRESSMSGBOXES", "/NORESTART"));
        b.Gleich("U9", "Reste nach der Deinstallation (Update-Installer mit Deinstallations-Code des Produkts)", "keine", Reste());

        Directory.CreateDirectory(daten);
        File.WriteAllText(settings, einstellungen);
        b.Pruefe("U10", "Gegenprobe: neu installieren", true, Grund("grund-2.log"));
        b.Pruefe("U11", "Gegenprobe: Update-Installer ohne eigenen Deinstallations-Code", true, u.AlsSystem(Kurz, "starte", Path.Combine(setups, "HaelpMi-Update-OhneCode.exe"), "/VERYSILENT", "/SUPPRESSMSGBOXES", "/NORESTART", "/SP-"));
        b.Pruefe("U12", "Gegenprobe: deinstallieren", true, u.Selbst("starte", Path.Combine(programm, "unins000.exe"), "/VERYSILENT", "/SUPPRESSMSGBOXES", "/NORESTART"));
        var reste = Reste();
        b.Gleich("U13", "Gegenprobe: ohne diesen Code bleiben Reste", "True", (reste != "keine").ToString());
        b.Messung("Reste ohne Deinstallations-Code: " + reste);
        if (Directory.Exists(sicherung)) Directory.Delete(sicherung, true);

        Antwort Grund(string log) => u.Selbst("starte", Path.Combine(setups, "HaelpMi-User-Setup.exe"), "/VERYSILENT", "/SUPPRESSMSGBOXES", "/NORESTART", "/SP-", "/LOG=" + Path.Combine(u.Ordner, log));

        string Reste()
        {
            for (var i = 0; i < 60 && Directory.Exists(programm); i++) Thread.Sleep(500);
            Thread.Sleep(3000);
            List<string> r = [];
            if (Directory.Exists(programm)) r.Add("Programmordner mit " + string.Join(", ", Directory.EnumerateFileSystemEntries(programm).Select(Path.GetFileName).Take(8)));
            if (Directory.Exists(daten)) r.Add("Datenordner");
            if (Microsoft.Win32.Registry.GetValue(Uninstall, "DisplayVersion", null) is not null) r.Add("Registry-Eintrag");
            if (Umgebung.Starte("schtasks.exe", "/Query", "/TN", "HaelpMi Agent").Code == 0) r.Add("Autostart-Aufgabe");
            if (Umgebung.Starte("netsh.exe", "advfirewall", "firewall", "show", "rule", "name=HälpMi Agent").Code == 0) r.Add("Firewall-Regel");
            if (Update.AgentSitzungen().Length > 0) r.Add("laufender Agent");
            return r.Count == 0 ? "keine" : string.Join("; ", r);
        }

        static string Hash(string datei) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(datei)))[..12];
        static string GeraeteId(string datei) { using var d = JsonDocument.Parse(File.ReadAllText(datei)); return d.RootElement.GetProperty("DeviceId").GetString()!; }
    }
}
