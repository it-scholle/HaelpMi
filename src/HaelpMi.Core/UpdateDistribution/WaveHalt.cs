using System.Text.Json;
using HaelpMi.Core.Storage;
using HaelpMi.Core.UpdateService;

namespace HaelpMi.Core.UpdateDistribution;

/// <summary>
/// Merkt, dass der Admin-PC wegen gescheiterter Geräte nichts mehr ausliefert und keine Aktualität mehr bestätigt. Das geht ohne
/// Admin-Schlüssel, gilt für diese Freigabe und jede ältere und endet erst mit einer neuen, höheren Freigabe des Admins.
/// Die Datei liegt im Datenordner; wer sie löscht, nimmt sich nur selbst die Bremse, denn der Dienst prüft unabhängig davon.
/// </summary>
public sealed class WaveHalt(string file, IUpdateAudit audit)
{
    private readonly object _lock = new();

    public bool IsHalted(UpdateApproval approval)
    {
        lock (_lock)
        {
            return Load() is { } state && state.Epoch == approval.Epoch && approval.Number <= state.Number;
        }
    }

    public void Halt(UpdateApproval approval, string version, int failedDevices)
    {
        lock (_lock)
        {
            if (Load() is { } state && state.Epoch == approval.Epoch && state.Number >= approval.Number)
            {
                return;
            }

            JsonFileStore.Save(file, new State { Epoch = approval.Epoch, Number = approval.Number, Version = version });
            audit.Record("update.distribution.halted", version, $"{failedDevices}GeraeteGescheitert");
        }
    }

    /// <summary>Nur für die Anzeige im Dashboard: die Version, bei der angehalten wurde.</summary>
    public string? HaltedVersion(UpdateApproval approval) => IsHalted(approval) ? Load()?.Version : null;

    private State? Load()
    {
        try
        {
            return JsonFileStore.Load<State>(file);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private sealed class State
    {
        public long Epoch { get; init; }

        public long Number { get; init; }

        public string Version { get; init; } = "";
    }
}
