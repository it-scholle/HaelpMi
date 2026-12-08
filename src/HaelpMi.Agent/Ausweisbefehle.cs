using System.IO;
using System.Text.Json;
using HaelpMi.Core.Models;
using HaelpMi.Core.Storage;
using HaelpMi.Core.Vertrauen;

namespace HaelpMi.Agent;

/// <summary>Aufrufe des Installers mit Administratorrechten (installer/HaelpMiAusweise.iss.inc, HaelpMiDeinstallation.iss.inc).</summary>
internal static class Ausweisbefehle
{
    private const string Einrichten = "--ausweise-einrichten=";
    private const string Konto = "--konto=";
    private const string Entfernen = "--schluessel-entfernen";

    /// <returns>Exit-Code, oder <c>null</c>, wenn keiner dieser Aufrufe vorliegt.</returns>
    public static int? FuehreAus(string[] args)
    {
        if (args.Contains(Entfernen, StringComparer.Ordinal))
        {
            return EntferneSchluessel();
        }

        return Wert(args, Einrichten) is { } ordner ? RichteEin(ordner, Wert(args, Konto)) : null;
    }

    /// <summary>Den Grund eines Fehlers liest der Installer aus ergebnis.txt im Ordner.</summary>
    private static int RichteEin(string ordner, string? kontoSid)
    {
        string? fehler = null;
        try
        {
            new Ausweiseinrichtung(new WindowsSchluesselverwaltung(), new Ausweisablage(AppContext.BaseDirectory))
                .Richte(DeploymentInfoStore.Load(), PruefeOrdnerUndLadeGeraeteId, ordner, kontoSid);
        }
        catch (EinrichtungsException ex)
        {
            fehler = ex.Message;
        }
        catch (Exception ex)
        {
            fehler = $"Die Schlüssel dieses PCs konnten nicht eingerichtet werden ({ex.GetType().Name}: {ex.Message}). Bitte den Installer noch einmal ausführen.";
        }

        if (fehler is null)
        {
            return 0;
        }

        File.WriteAllText(Path.Combine(ordner, "ergebnis.txt"), fehler);
        return 1;
    }

    private static Guid PruefeOrdnerUndLadeGeraeteId()
    {
        if (Ordnerrechte.FindeSchwachstelle(AppContext.BaseDirectory) is { } schwachstelle)
        {
            throw new EinrichtungsException(
                $"Der Programmordner ist nicht ausreichend geschützt ({schwachstelle}). Bitte HälpMi deinstallieren und dabei die Daten behalten, " +
                "den Programmordner löschen und HälpMi neu installieren.");
        }

        try
        {
            // Nicht über SettingsStore: Der schreibt beim Laden fehlende Angaben zurück, hier mit Administratorrechten.
            if (JsonFileStore.Load<OwnSettings>(AppPaths.SettingsFilePath) is { } einstellungen && einstellungen.DeviceId != Guid.Empty)
            {
                return einstellungen.DeviceId;
            }
        }
        catch (JsonException)
        {
            // Gleicher Lösungsweg wie bei einer fehlenden Geräte-ID.
        }

        throw new EinrichtungsException(
            $"{AppPaths.SettingsFilePath} fehlt oder ist beschädigt. Bitte diese Datei löschen und den Installer per Doppelklick noch einmal ausführen. " +
            "Raum und Raumnummer fragt er dann neu ab. Der PC gilt danach als neues Gerät: Bitte im Dashboard wieder seinen Gruppen und Alarm-Profilen zuordnen.");
    }

    private static int EntferneSchluessel()
    {
        try
        {
            Ausweiseinrichtung.EntferneSchluessel(new WindowsSchluesselverwaltung());
            return 0;
        }
        catch (Exception)
        {
            // Der Deinstaller meldet den Fehler dem Nutzer und schreibt ihn ins Protokoll.
            return 1;
        }
    }

    private static string? Wert(string[] args, string name) =>
        args.FirstOrDefault(a => a.StartsWith(name, StringComparison.Ordinal))?[name.Length..];
}
