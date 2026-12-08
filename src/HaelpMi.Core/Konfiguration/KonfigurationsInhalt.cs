using System.Text.Json;
using System.Text.Json.Serialization;
using HaelpMi.Core.Models;
using HaelpMi.Core.Vertrauen;

namespace HaelpMi.Core.Konfiguration;

/// <summary>
/// Inhalt des signierten Umschlags der Art Konfiguration. Der Zähler ist <see cref="SharedConfig.ConfigVersion"/>,
/// die Epoche die der Vertrauensliste, mit der signiert wurde (Plan, Abschnitt A).
/// </summary>
public sealed class KonfigurationsInhalt
{
    public const int AktuelleFormatversion = 1;

    private static readonly JsonSerializerOptions Optionen = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        AllowDuplicateProperties = false,
    };

    [JsonRequired]
    public int Formatversion { get; init; }

    /// <summary>Zeitpunkt laut Admin-Gerät; nur für die Konfliktregel bei gleichem Zähler, nie gegen die eigene Uhr.</summary>
    [JsonRequired]
    public DateTimeOffset Zeitpunkt { get; init; }

    [JsonRequired]
    public long Epoche { get; init; }

    [JsonRequired]
    public SharedConfig Konfiguration { get; init; } = new();

    /// <summary>
    /// Namen späterer Angaben, ohne die der Inhalt falsch verstanden würde. Diese Version kennt keine und lehnt jede ab;
    /// andere unbekannte Angaben werden ignoriert.
    /// </summary>
    public List<string> Pflicht { get; init; } = [];

    public long Zaehler => Konfiguration.ConfigVersion;

    public static byte[] Schreibe(KonfigurationsInhalt inhalt) => JsonSerializer.SerializeToUtf8Bytes(inhalt, Optionen);

    public static Pruefergebnis<KonfigurationsInhalt> Lese(ReadOnlySpan<byte> bytes)
    {
        KonfigurationsInhalt? inhalt;
        try
        {
            inhalt = JsonSerializer.Deserialize<KonfigurationsInhalt>(bytes, Optionen);
        }
        catch (JsonException)
        {
            return Ablehnungsgrund.InhaltUngueltig;
        }

        // Ein JSON-null überschreibt die Vorgabe der Eigenschaft, daher hier prüfen statt später abzustürzen.
        if (inhalt is null || inhalt.Pflicht is null || inhalt.Konfiguration is null
            || inhalt.Konfiguration.DeviceDirectory is null || inhalt.Konfiguration.DeviceStatus is null
            || inhalt.Konfiguration.DeviceGroups is null || inhalt.Konfiguration.AlarmProfiles is null
            || inhalt.Konfiguration.DeviceApprovalLog?.Entries is null || inhalt.Konfiguration.DeviceAssignments is null || inhalt.Konfiguration.UpdateRollout is null)
        {
            return Ablehnungsgrund.InhaltUngueltig;
        }

        if (inhalt.Formatversion != AktuelleFormatversion)
        {
            return Ablehnungsgrund.UnbekannteFormatversion;
        }

        if (inhalt.Pflicht.Count > 0)
        {
            return Ablehnungsgrund.UnbekanntePflichtangabe;
        }

        return inhalt.Epoche < 1 || inhalt.Zaehler < 1 || !VerzeichnisGueltig(inhalt.Konfiguration)
            ? Ablehnungsgrund.InhaltUngueltig
            : inhalt;
    }

    private static bool VerzeichnisGueltig(SharedConfig konfiguration) =>
        konfiguration.DeviceDirectory.All(e => e.Key != Guid.Empty && Fingerabdruck.TryParse(e.Value, out _))
        && !konfiguration.DeviceStatus.ContainsKey(Guid.Empty);

    /// <summary>Verzeichnis für die Prüfung von Geräte-Umschlägen; <paramref name="umschlag"/> ist der Umschlag, aus dem es stammt.</summary>
    internal Geraeteverzeichnis Verzeichnis(GepruefterUmschlag umschlag) =>
        new(umschlag, Konfiguration.DeviceDirectory.ToDictionary(e => e.Key, e =>
        {
            Fingerabdruck.TryParse(e.Value, out var fingerabdruck);
            return fingerabdruck;
        }));
}
