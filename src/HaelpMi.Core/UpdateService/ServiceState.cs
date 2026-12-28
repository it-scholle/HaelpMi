using System.Text.Json;
using HaelpMi.Core.Storage;
using HaelpMi.Core.Vertrauen;

namespace HaelpMi.Core.UpdateService;

/// <summary>Was der Dienst dauerhaft merkt, damit weder ein Rückweg noch ein Neustart Replay oder Wiederholung erlauben.</summary>
public sealed class ServiceStateData
{
    public long ApprovalEpoch { get; set; }

    public long ApprovalNumber { get; set; }

    public bool ApprovalStopped { get; set; }

    /// <summary>Versionen, die auf diesem PC gescheitert sind. Sie werden nicht noch einmal versucht.</summary>
    public List<string> FailedVersions { get; set; } = [];

    public FreigabeStand? HighestApproval => ApprovalEpoch > 0
        ? new FreigabeStand(ApprovalEpoch, ApprovalNumber, ApprovalStopped)
        : null;
}

/// <summary>
/// Speicher für <see cref="ServiceStateData"/> in einem nur für SYSTEM beschreibbaren Ordner. Liegt bewusst außerhalb des
/// Programmordners: Ein Rückweg spielt den Programmordner zurück und darf den Zähler nicht mit zurückdrehen.
/// Eine unlesbare Datei führt zu einem Fehler, nie zu einem leeren Zustand; sonst ließe sich der Zähler durch Beschädigen löschen.
/// </summary>
public sealed class ServiceStateStore(string path)
{
    private readonly object _lock = new();

    /// <exception cref="InvalidDataException">Die Datei ist beschädigt.</exception>
    public ServiceStateData Load()
    {
        lock (_lock)
        {
            return LoadUnlocked();
        }
    }

    /// <summary>Merkt einen Freigabestand, falls er höher ist als der bekannte. Ein niedrigerer ändert nichts.</summary>
    public void RecordApproval(FreigabeStand stand)
    {
        lock (_lock)
        {
            var data = LoadUnlocked();
            if (data.HighestApproval is { } known && stand.CompareTo(known) <= 0)
            {
                return;
            }

            data.ApprovalEpoch = stand.Epoche;
            data.ApprovalNumber = stand.Nummer;
            data.ApprovalStopped = stand.Gestoppt;
            JsonFileStore.Save(path, data);
        }
    }

    public void RecordFailedVersion(string version)
    {
        lock (_lock)
        {
            var data = LoadUnlocked();
            if (!data.FailedVersions.Contains(version))
            {
                data.FailedVersions.Add(version);
                JsonFileStore.Save(path, data);
            }
        }
    }

    private ServiceStateData LoadUnlocked()
    {
        try
        {
            return JsonFileStore.Load<ServiceStateData>(path) ?? new ServiceStateData();
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Der Zustand des Update-Dienstes ist beschädigt.", ex);
        }
    }
}
