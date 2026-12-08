using System.Text.Json;
using HaelpMi.Core.Storage;

namespace HaelpMi.Core.UpdateService;

/// <summary>
/// Stufen eines Updates. Das Journal hält die letzte erreichte Stufe fest, bevor der nächste Schritt beginnt. Nach einem Absturz oder
/// Stromausfall setzt der Helfer von hier aus fort (siehe <see cref="UpdateHelper"/>). Die Zahlen werden nie neu vergeben.
/// </summary>
public enum UpdatePhase
{
    /// <summary>Paket geprüft und abgelegt. Noch nichts am Programmordner verändert.</summary>
    Prepared = 1,

    /// <summary>Programmordner und Registry-Eintrag gesichert, Aufgabe „beim Hochfahren fortsetzen“ angelegt.</summary>
    BackedUp = 2,

    /// <summary>Der Installer läuft oder wurde unterbrochen: Der Programmordner kann halb ersetzt sein.</summary>
    Installing = 3,

    /// <summary>Installer fertig, neuer Dienst und Agents noch nicht gestartet.</summary>
    Installed = 4,

    /// <summary>Dienst und Agents gestartet, Selbsttest läuft.</summary>
    Started = 5,

    /// <summary>Selbsttest bestanden. Es bleibt nur das Aufräumen.</summary>
    Succeeded = 6,

    /// <summary>Der alte Stand wird zurückgespielt.</summary>
    RollingBack = 7,

    /// <summary>Alter Stand läuft wieder. Es bleibt nur das Aufräumen.</summary>
    RolledBack = 8,
}

public sealed class UpdateJournalData
{
    public UpdatePhase Phase { get; set; }

    public string Version { get; set; } = "";

    public string FromVersion { get; set; } = "";

    /// <summary>SHA-256 des Pakets in Hex, aus dem geprüften Manifest. Der Helfer prüft es vor dem Start des Installers noch einmal.</summary>
    public string PackageSha256 { get; set; } = "";

    /// <summary>Benutzersitzungen, in denen vor dem Update ein Agent lief, auch getrennte.</summary>
    public List<int> AgentSessions { get; set; } = [];

    public string? FailureCode { get; set; }

    /// <summary>Wie oft der Rückweg schon versucht wurde; begrenzt die Wiederholung nach einem Neustart.</summary>
    public int RollbackAttempts { get; set; }
}

/// <summary>Ausgang des letzten Updates; der Agent liest ihn über „Status“ und meldet ihn dem Admin.</summary>
public sealed record UpdateResult(string Version, bool Success, string Code, DateTimeOffset Time);

public sealed class UpdateJournalStore(string journalFile, string resultFile)
{
    /// <returns><c>null</c>, wenn kein Update läuft.</returns>
    /// <exception cref="InvalidDataException">Das Journal ist beschädigt. Der Dienst nimmt dann keine Updates an.</exception>
    public UpdateJournalData? Load()
    {
        try
        {
            return JsonFileStore.Load<UpdateJournalData>(journalFile);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Das Journal des Update-Dienstes ist beschädigt.", ex);
        }
    }

    public void Save(UpdateJournalData data) => JsonFileStore.Save(journalFile, data);

    public void Delete()
    {
        File.Delete(journalFile);
    }

    public UpdateResult? LoadResult()
    {
        try
        {
            return JsonFileStore.Load<UpdateResult>(resultFile);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public void SaveResult(UpdateResult result) => JsonFileStore.Save(resultFile, result);
}
