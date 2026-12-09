using HaelpMi.Core.Konfiguration;
using HaelpMi.Core.Models;

namespace HaelpMi.Core.Storage;

/// <summary>
/// Loads/saves the locally cached copy of the centrally admin-owned <see cref="SharedConfig"/> (Teil 2, Abschnitt 10).
/// Auf Installationen mit Kundenwurzel gilt nur die signierte Datei (<see cref="AppPaths.SignedConfigFilePath"/>), die bei
/// jedem Laden geprüft wird; <c>shared-config.json</c> ist dort nur noch eine Anzeigekopie, die nie gelesen wird.
/// </summary>
public sealed class SharedConfigStore
{
    public SharedConfig LoadOrCreate()
    {
        var config = LadeAusDerGueltigenQuelle() ?? new SharedConfig();
        EnsureBuiltInAllDevicesGroup(config);
        return config;
    }

    /// <summary>
    /// Die geltende signierte Konfiguration mit Stand und Verzeichnis.
    /// </summary>
    /// <returns><c>null</c>, wenn diese Installation keine Signaturen kennt, noch keine signierte Konfiguration vorliegt oder die gespeicherte nicht gilt.</returns>
    public AngenommeneKonfiguration? LadeSigniert() =>
        KonfigurationsVertrauen.Aktuell?.LadeGespeicherte() is { Gueltig: true } ergebnis ? ergebnis.Wert : null;

    /// <summary>Ob es schon eine signierte Datei gibt, gültig oder nicht. Ab dann gilt nie wieder eine unsignierte Konfiguration.</summary>
    public static bool HatSignierte => File.Exists(AppPaths.SignedConfigFilePath);

    /// <summary>Speichern ohne Signatur gibt es nur auf Installationen ohne Kundenwurzel.</summary>
    /// <exception cref="InvalidOperationException">Die Installation verlangt eine signierte Konfiguration; <see cref="Speichere"/> verwenden.</exception>
    public void Save(SharedConfig config)
    {
        if (KonfigurationsVertrauen.Aktuell is not null)
        {
            throw new InvalidOperationException("Diese Installation nimmt nur signierte Konfigurationen an.");
        }

        JsonFileStore.Save(AppPaths.SharedConfigFilePath, config);
    }

    /// <summary>Speichert eine geprüfte signierte Konfiguration und die Anzeigekopie.</summary>
    public void Speichere(AngenommeneKonfiguration konfiguration)
    {
        KonfigurationsVertrauen.Aktuell!.Speichere(konfiguration);
        JsonFileStore.Save(AppPaths.SharedConfigFilePath, konfiguration.Konfiguration);
    }

    private static SharedConfig? LadeAusDerGueltigenQuelle()
    {
        if (KonfigurationsVertrauen.Aktuell is not { } vertrauen)
        {
            return JsonFileStore.Load<SharedConfig>(AppPaths.SharedConfigFilePath);
        }

        // Bis die erste signierte Konfiguration eintrifft, gilt die vorhandene weiter (Plan, Abschnitt D). Danach nie wieder.
        return vertrauen.LadeGespeicherte() is { } gespeichert
            ? gespeichert.Gueltig ? Kopie(gespeichert.Wert.Konfiguration) : null
            : JsonFileStore.Load<SharedConfig>(AppPaths.SharedConfigFilePath);
    }

    // Die geprüfte Konfiguration ist zwischengespeichert; Aufrufer verändern ihre Kopie (Veröffentlichen, „Alle“-Gruppe).
    private static SharedConfig Kopie(SharedConfig konfiguration) =>
        System.Text.Json.JsonSerializer.Deserialize<SharedConfig>(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(konfiguration))!;

    // "Alle"-Gruppe (Nutzerwunsch 09.08.2026): statt über Config-Sync verteilt zu werden,
    // ergänzt jedes Gerät den fest verdrahteten Eintrag (AppConstants.AllDevicesGroupId) hier
    // lokal bei jedem Laden - so kommt auch ein ganz frisches, noch nie synchronisiertes Gerät
    // unabhängig und ohne Admin-Mitwirkung auf dieselbe Gruppe. Rein in-memory (kein Save()
    // hier): löst ConfigSyncService.PublishAsync trotzdem eine echte Speicherung/Verteilung
    // aus (es lädt über LoadOrCreate), zementiert den Eintrag dann auch im synchronisierten
    // Stand für alle. Mitgliedschaft kommt ohnehin nie aus DeviceIds (siehe RecipientResolver),
    // daher reicht das bloße Vorhandensein.
    private static void EnsureBuiltInAllDevicesGroup(SharedConfig config)
    {
        if (config.DeviceGroups.Any(g => g.Id == AppConstants.AllDevicesGroupId))
        {
            return;
        }

        config.DeviceGroups.Insert(0, new DeviceGroup { Id = AppConstants.AllDevicesGroupId, Name = "Alle" });
    }
}
