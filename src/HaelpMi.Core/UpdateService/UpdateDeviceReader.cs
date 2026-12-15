using HaelpMi.Core.Diagnostics;
using HaelpMi.Core.Models;
using HaelpMi.Core.Storage;
using HaelpMi.Core.Updates;
using HaelpMi.Core.Vertrauen;

namespace HaelpMi.Core.UpdateService;

/// <summary>
/// Dieser PC aus Sicht des Dienstes: Geräte-ID aus dem eigenen, gegen die Kundenwurzel geprüften Geräteausweis, Kanal und
/// Installation aus dem Programmordner. Der Dienst fragt nie nach <c>%ProgramData%\HaelpMi</c> und glaubt keinem Aufrufer.
/// </summary>
public static class UpdateDeviceReader
{
    /// <exception cref="InvalidOperationException">Ausweis oder <c>deployment.json</c> fehlen oder sind ungültig.</exception>
    public static UpdateDevice Read(UpdateServicePaths paths, Vertrauensanker anchor, string installedVersion)
    {
        var passport = new Ausweisablage(paths.ProgramFolder).Lade(Schluesselzweck.Geraet)
            ?? throw new InvalidOperationException("Kein Geräteausweis.");
        var verified = AusweisPruefer.Pruefe(passport, anchor) ?? throw new InvalidOperationException("Der Geräteausweis ist ungültig.");
        var deployment = JsonFileStore.Load<DeploymentInfo>(Path.Combine(paths.ProgramFolder, "deployment.json"))
            ?? throw new InvalidOperationException("deployment.json fehlt.");
        return new UpdateDevice(
            verified.GeraeteId,
            new UpdateGeraet(UpdateGeraet.AktuelleArchitektur(), deployment.IsTestInstaller, installedVersion));
    }

    /// <summary>Anbieterschlüssel dieser Installation; ohne lesbare <c>deployment.json</c> nur die eingebauten.</summary>
    public static Anbieterschluesselsatz ReadProviderKeys(UpdateServicePaths paths)
    {
        var deployment = JsonFileStore.Load<DeploymentInfo>(Path.Combine(paths.ProgramFolder, "deployment.json"));
        if (deployment is null)
        {
            return Anbieterschluesselsatz.Eingebaut;
        }
        try
        {
            return Anbieterschluesselsatz.Fuer(deployment.IsTestInstaller, deployment.TestAnbieterSchluessel);
        }
        catch (FormatException ex)
        {
            // Defekter Eintrag: nur die eingebauten Schlüssel gelten (sicher), der Dienst startet trotzdem.
            BetriebsLog.Fehler("Update", "Ein Test-Anbieterschlüssel in deployment.json ist ungültig und wird ignoriert; es gelten nur die eingebauten Schlüssel.", ex);
            return Anbieterschluesselsatz.Eingebaut;
        }
    }
}
