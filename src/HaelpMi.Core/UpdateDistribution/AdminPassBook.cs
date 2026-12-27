using System.Text.Json;
using HaelpMi.Core.Konfiguration;
using HaelpMi.Core.Models;
using HaelpMi.Core.Storage;
using HaelpMi.Core.Vertrauen;

namespace HaelpMi.Core.UpdateDistribution;

/// <summary>
/// Admin-Ausweise anderer PCs. Sie belegen, welche Geräte-ID ein Admin-PC ist, nie die Angabe des Geräts. Die Datei liegt im
/// beschreibbaren Datenordner; jeder Ausweis wird deshalb bei jeder Nutzung erneut gegen die Vertrauensliste geprüft.
/// </summary>
public sealed class AdminPassBook(string file, Func<Vertrauensliste?> trustList)
{
    private const int MaxDistributors = 32;
    private readonly object _lock = new();

    public bool Accept(Ausweis pass)
    {
        if (AdminDevice(pass) is not { } device)
        {
            return false;
        }

        lock (_lock)
        {
            var passes = Load();
            passes[device] = new Entry { Zertifikat = pass.Geraet.ToArray(), Zwischenstelle = pass.Zwischenstelle.ToArray() };
            JsonFileStore.Save(file, passes);
        }

        return true;
    }

    /// <summary>Geräte-IDs mit einem Admin-Ausweis, der nach der geltenden Vertrauensliste noch gilt.</summary>
    public IReadOnlyList<Guid> AdminDevices()
    {
        lock (_lock)
        {
            return
            [
                .. Load().Where(e => e.Value is { Zertifikat: { } certificate, Zwischenstelle: { } issuer }
                    && AdminDevice(new Ausweis(certificate, issuer)) == e.Key).Select(e => e.Key).Order(),
            ];
        }
    }

    /// <summary>
    /// Die Verteiler einer neuen Freigabe: dieser PC und jeder andere Admin-PC, dessen Geräteschlüssel ein Admin bestätigt hat
    /// (signiertes Geräteverzeichnis). Nur so kann ein anderer Admin-PC einspringen, wenn der freigebende aus ist.
    /// </summary>
    public static IReadOnlyList<Fingerabdruck> Distributors(
        Fingerabdruck own, Guid self, IReadOnlyList<Guid> adminDevices, AngenommeneKonfiguration? configuration)
    {
        var result = new List<Fingerabdruck> { own };
        if (configuration is not { UnterzeichnerGesperrt: false } accepted)
        {
            return result;
        }

        var config = accepted.Konfiguration;
        foreach (var device in adminDevices.Where(d => d != self))
        {
            if (result.Count < MaxDistributors
                && config.DeviceDirectory.TryGetValue(device, out var text) && Fingerabdruck.TryParse(text, out var print)
                && (!config.DeviceStatus.TryGetValue(device, out var status) || (!status.Blocked && !status.Removed && status.DeletedAtUtc is null))
                && !result.Contains(print))
            {
                result.Add(print);
            }
        }

        return result;
    }

    private Guid? AdminDevice(Ausweis pass) =>
        trustList() is { } list && AusweisPruefer.Pruefe(pass, list.Anker) is { Rolle: Role.Admin } checkedPass
        && list.PruefeSperre(checkedPass, verzeichnis: null) is null
            ? checkedPass.GeraeteId
            : null;

    private Dictionary<Guid, Entry> Load()
    {
        try
        {
            return JsonFileStore.Load<Dictionary<Guid, Entry>>(file) ?? [];
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    private sealed class Entry
    {
        public byte[]? Zertifikat { get; init; }

        public byte[]? Zwischenstelle { get; init; }
    }
}
