using System.Text.Json;
using System.Text.Json.Serialization;
using HaelpMi.Core.Vertrauen;

namespace HaelpMi.Core.Konfiguration;

/// <summary>Inhalt der signierten Selbstabmeldung bei der Deinstallation (Art Abmeldung, Geräteschlüssel).</summary>
public sealed class AbmeldungInhalt
{
    private static readonly JsonSerializerOptions Optionen = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        AllowDuplicateProperties = false,
    };

    [JsonRequired]
    public Guid GeraeteId { get; init; }

    [JsonRequired]
    public DateTimeOffset Zeitpunkt { get; init; }

    public static byte[] Schreibe(AbmeldungInhalt inhalt) => JsonSerializer.SerializeToUtf8Bytes(inhalt, Optionen);

    public static Pruefergebnis<AbmeldungInhalt> Lese(ReadOnlySpan<byte> bytes)
    {
        try
        {
            return JsonSerializer.Deserialize<AbmeldungInhalt>(bytes, Optionen) is { GeraeteId: var id } inhalt && id != Guid.Empty
                ? inhalt
                : Ablehnungsgrund.InhaltUngueltig;
        }
        catch (JsonException)
        {
            return Ablehnungsgrund.InhaltUngueltig;
        }
    }
}
