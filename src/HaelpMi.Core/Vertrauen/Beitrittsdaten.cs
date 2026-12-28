using System.Security.Cryptography;

namespace HaelpMi.Core.Vertrauen;

/// <summary>Vom Installer ausgepackte Dateien (docs/wissen/installer-schluessel.md).</summary>
internal sealed class Beitrittsdaten : IDisposable
{
    private Beitrittsdaten(byte[] vertrauensliste, Beitrittsschluessel user, Beitrittsschluessel? admin)
    {
        Vertrauensliste = vertrauensliste;
        User = user;
        Admin = admin;
    }

    public byte[] Vertrauensliste { get; }

    public Beitrittsschluessel User { get; }

    /// <summary>Nur im Admin-Installer.</summary>
    public Beitrittsschluessel? Admin { get; }

    /// <summary>Liest die Dateien und löscht die geheimen Schlüssel sofort, auch wenn danach etwas scheitert.</summary>
    /// <exception cref="IOException">Eine Datei fehlt, oder ein geheimer Schlüssel ließ sich nicht löschen.</exception>
    public static Beitrittsdaten LiesUndLoesche(string ordner, bool admin)
    {
        Beitrittsschluessel? user = null;
        Beitrittsschluessel? adminSchluessel = null;
        try
        {
            user = LiesSchluessel(ordner, "beitritt-user");
            adminSchluessel = admin ? LiesSchluessel(ordner, "beitritt-admin") : null;
            return new Beitrittsdaten(File.ReadAllBytes(Path.Combine(ordner, "vertrauensliste.bin")), user, adminSchluessel);
        }
        catch
        {
            user?.Dispose();
            adminSchluessel?.Dispose();
            throw;
        }
        finally
        {
            LoescheGeheime(ordner);
        }
    }

    public static void LoescheGeheime(string ordner)
    {
        foreach (var datei in Directory.EnumerateFiles(ordner, "*.p8"))
        {
            File.Delete(datei);
        }
    }

    public void Dispose()
    {
        User.Dispose();
        Admin?.Dispose();
    }

    private static Beitrittsschluessel LiesSchluessel(string ordner, string name)
    {
        var geheim = File.ReadAllBytes(Path.Combine(ordner, name + ".p8"));
        var schluessel = ECDsa.Create();
        try
        {
            schluessel.ImportPkcs8PrivateKey(geheim, out _);
            return new Beitrittsschluessel(File.ReadAllBytes(Path.Combine(ordner, name + ".cer")), schluessel);
        }
        catch
        {
            schluessel.Dispose();
            throw;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(geheim);
        }
    }
}

internal sealed record Beitrittsschluessel(byte[] Zwischenstelle, ECDsa Schluessel) : IDisposable
{
    public void Dispose() => Schluessel.Dispose();
}
