using System.Security.Cryptography;
using System.Security.Principal;
using HaelpMi.Core.Models;
using HaelpMi.Core.Storage;
using HaelpMi.Core.Vertrauen;
using Xunit;

namespace HaelpMi.E2E.Tests;

/// <summary>T41 sowie Zusatzprüfungen in T1, T27, T29 und T38: Schlüssel und Ausweise nach Installation, Update vom Kundenstand, Reparatur und Deinstallation.</summary>
internal static class Ausweise
{
    private static DeploymentInfo Installation => JsonFileStore.Load<DeploymentInfo>(Path.Combine(E2EUmgebung.ProgrammOrdner, "deployment.json"))
        ?? throw new InvalidOperationException("deployment.json fehlt.");

    /// <summary>Altstände (produkt_ref) haben Installer ohne Schlüssel; der aktuelle Stand muss welche haben.</summary>
    private static bool Erwartet => E2EUmgebung.ProduktRef is null || !string.IsNullOrEmpty(Installation.KundenwurzelHex);

    /// <summary>T41: Lizenztexte vorhanden (#396), beide Schlüssel nutzbar, Ausweise gültig, Dashboard an die angemeldete Person gebunden, keine Beitrittsschlüssel auf dem PC.</summary>
    public static void Pruefe(Role rolle, Guid geraeteId, string log)
    {
        Lizenztexte.Pruefe(log);
        if (!Erwartet)
        {
            return;
        }

        var pruefung = new Eigenpruefung(new WindowsSchluesselverwaltung(), new Ausweisablage(E2EUmgebung.ProgrammOrdner));
        var geraet = pruefung.Pruefe(Schluesselzweck.Geraet, Installation, geraeteId);
        Assert.True(geraet is null, $"Geräteausweis: {geraet}, Log: {log}");
        if (rolle == Role.Admin)
        {
            var admin = pruefung.Pruefe(Schluesselzweck.Admin, Installation, geraeteId);
            Assert.True(admin is null, $"Admin-Ausweis: {admin}, Log: {log}");
            var bestaetigt = InstalledByInfoStore.TryLoad(Path.Combine(E2EUmgebung.ProgrammOrdner, "installed-by.json"));
            using var ich = WindowsIdentity.GetCurrent();
            Assert.Equal(ich.User!.Value, bestaetigt?.InstallingUserSid);
        }
        else
        {
            Assert.Null(new Ausweisablage(E2EUmgebung.ProgrammOrdner).Lade(Schluesselzweck.Admin));
        }

        var reste = new[] { E2EUmgebung.ProgrammOrdner, E2EUmgebung.DatenOrdner, Path.GetTempPath() }
            .SelectMany(o => Directory.EnumerateFiles(o, "*.p8", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true }))
            .ToList();
        Assert.True(reste.Count == 0, $"Beitrittsschlüssel noch auf dem PC: {string.Join(", ", reste)}");
    }

    public static void PruefeKontoVorschlag(Role rolle, AssistentErgebnis ergebnis, string log)
    {
        if (rolle == Role.Admin && Erwartet)
        {
            Assert.True(ergebnis.PasswortEingegeben, $"Der Admin-Installer fragte nicht nach dem Passwort, Log: {log}");
            Assert.Equal($@"{Environment.UserDomainName}\{Environment.UserName}", ergebnis.VorgeschlagenesKonto, ignoreCase: true);
        }
    }

    /// <summary>T29: Reparatur über den Assistenten lässt beide Schlüssel unverändert.</summary>
    public static async Task ReparaturBehaeltSchluesselAsync(Role rolle, string geraet)
    {
        if (!Erwartet)
        {
            await Installerwege.ReparaturUeberAssistentAsync(rolle, geraet);
            return;
        }

        var vorher = Oeffentlich();
        await Installerwege.ReparaturUeberAssistentAsync(rolle, geraet);
        Assert.Equal(vorher, Oeffentlich());
        Pruefe(rolle, ZweiGeraete.EigeneDeviceId(), $"installer-{geraet}-t29-ja.log");

        string Oeffentlich() => string.Join(" ", new[] { Schluesselzweck.Geraet }.Concat(rolle == Role.Admin ? [Schluesselzweck.Admin] : []).Select(z =>
        {
            using var schluessel = new WindowsSchluesselverwaltung().Oeffne(z);
            return Convert.ToHexString(schluessel.ExportSubjectPublicKeyInfo());
        }));
    }

    /// <summary>T32: Nach der Deinstallation mit „Nein“ bleibt der Geräteschlüssel; <c>null</c> bei Altständen ohne Schlüssel.</summary>
    public static string? Geraeteschluessel()
    {
        try
        {
            using var schluessel = new WindowsSchluesselverwaltung().Oeffne(Schluesselzweck.Geraet);
            return Convert.ToHexString(schluessel.ExportSubjectPublicKeyInfo());
        }
        catch (CryptographicException)
        {
            return null;
        }
    }

    /// <summary>Nach der Deinstallation mit „Daten entfernen“ (still immer) darf kein Schlüssel zurückbleiben.</summary>
    public static void PruefeEntfernt(string log)
    {
        foreach (var zweck in Enum.GetValues<Schluesselzweck>())
        {
            var fehler = Record.Exception(() => new WindowsSchluesselverwaltung().Oeffne(zweck).Dispose());
            Assert.True(fehler is CryptographicException, $"Schlüssel {zweck} nach der Deinstallation noch vorhanden, Log: {log}");
        }
    }
}
