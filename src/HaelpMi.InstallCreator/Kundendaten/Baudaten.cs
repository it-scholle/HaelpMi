using System.IO;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;

namespace HaelpMi.InstallCreator.Kundendaten;

/// <param name="User">Ordner mit den Dateien für den User-Installer.</param>
/// <param name="Admin">Ordner mit den Dateien für den Admin-Installer, einschließlich Passwort. Hierhin kommt auch der
/// fertige User-Installer, den der Admin-Installer einbettet: Er enthält den Beitrittsschlüssel User.</param>
internal sealed record Bauordner(string User, string Admin);

/// <summary>
/// Übergibt Beitrittsschlüssel und Installer-Passwort als Dateien an Inno Setup: Kommandozeilen-Argumente kann jedes
/// Programm auf dem Rechner mitlesen. Die Dateien gibt es nur, solange kompiliert wird.
/// Dateinamen wie in installer/HaelpMiBaudaten.iss.inc.
/// </summary>
internal static class Baudaten
{
    internal const string OrdnerVorsilbe = "haelpmi-bau-";
    internal const string PasswortDatei = "passwort.txt";
    internal const string SperrDatei = "in-benutzung";

    // Ohne 0/O/1/l/I, falls das Passwort am Telefon oder auf Papier weitergegeben wird.
    private const string PasswortZeichen = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789";
    private const int PasswortLaenge = 20;

    public static string PasswortErzeugen() => RandomNumberGenerator.GetString(PasswortZeichen, PasswortLaenge);

    /// <param name="tempOrdner">Hier entsteht ein eigener Ordner, der danach gelöscht wird.</param>
    /// <exception cref="IOException">Auch, wenn sich die Dateien danach nicht löschen ließen.</exception>
    public static async Task<T> BereitstellenAsync<T>(string tempOrdner, Beitrittsdaten daten, string passwort, Func<Bauordner, Task<T>> bauen)
    {
        var ordner = KurzlebigerOrdner.NeuerPfad(tempOrdner, OrdnerVorsilbe);
        try
        {
            NurFuerMichAnlegen(ordner);
            await using var sperre = SperreOeffnen(ordner, FileMode.CreateNew);
            var bau = new Bauordner(Path.Combine(ordner, "user"), Path.Combine(ordner, "admin"));
            Directory.CreateDirectory(bau.User);
            Directory.CreateDirectory(bau.Admin);
            foreach (var ziel in new[] { bau.User, bau.Admin })
            {
                File.WriteAllBytes(Path.Combine(ziel, "kundenwurzel.cer"), daten.Kundenwurzel);
                File.WriteAllBytes(Path.Combine(ziel, "vertrauensliste.bin"), daten.Vertrauensliste);
                BeitrittSchreiben(ziel, "user", daten.User);
            }
            BeitrittSchreiben(bau.Admin, "admin", daten.Admin);
            File.WriteAllText(Path.Combine(bau.Admin, PasswortDatei), passwort);
            return await bauen(bau);
        }
        finally
        {
            if (!await KurzlebigerOrdner.LoeschenAsync(ordner))
            {
                throw new IOException(
                    $"Dateien mit geheimen Schlüsseln ließen sich nicht löschen. Es wurde kein Installer herausgegeben. Bitte den Ordner von Hand löschen: {ordner}");
            }
        }
    }

    /// <summary>Entfernt, was nach einem Absturz oder Stromausfall mitten im Kompilieren liegen blieb.</summary>
    /// <returns>Ordner, die sich nicht löschen ließen.</returns>
    public static async Task<List<string>> ResteLoeschenAsync(string tempOrdner)
    {
        List<string> geblieben = [];
        foreach (var ordner in KurzlebigerOrdner.Eigene(tempOrdner, OrdnerVorsilbe))
        {
            if (!InBenutzung(ordner) && !await KurzlebigerOrdner.LoeschenAsync(ordner))
            {
                geblieben.Add(ordner);
            }
        }
        return geblieben;
    }

    private static void BeitrittSchreiben(string ordner, string rolle, Beitrittsschluessel schluessel)
    {
        File.WriteAllBytes(Path.Combine(ordner, $"beitritt-{rolle}.cer"), schluessel.Zertifikat);
        File.WriteAllBytes(Path.Combine(ordner, $"beitritt-{rolle}.p8"), schluessel.Privat);
    }

    /// <summary>Der Ordner für temporäre Dateien kann umgeleitet und für andere Nutzer lesbar sein.</summary>
    private static void NurFuerMichAnlegen(string ordner)
    {
        if (!OperatingSystem.IsWindows())
        {
            Directory.CreateDirectory(ordner, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            return;
        }
        using var ich = WindowsIdentity.GetCurrent();
        var rechte = new DirectorySecurity();
        rechte.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        rechte.AddAccessRule(new FileSystemAccessRule(
            ich.User!, FileSystemRights.FullControl, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit,
            PropagationFlags.None, AccessControlType.Allow));
        rechte.CreateDirectory(ordner);
    }

    /// <summary>Offen, solange gebaut wird; daran erkennt ein zweiter InstallCreator, dass der Ordner kein Rest ist.</summary>
    private static FileStream SperreOeffnen(string ordner, FileMode modus) =>
        new(Path.Combine(ordner, SperrDatei), modus, FileAccess.ReadWrite, FileShare.None);

    private static bool InBenutzung(string ordner)
    {
        try
        {
            SperreOeffnen(ordner, FileMode.Open).Dispose();
            return false;
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return false;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return true;
        }
    }
}
