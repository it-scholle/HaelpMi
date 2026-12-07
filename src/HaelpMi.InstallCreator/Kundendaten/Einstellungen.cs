using System.IO;
using System.Text.Json;

namespace HaelpMi.InstallCreator.Kundendaten;

/// <summary>Das Einzige, was der InstallCreator lokal speichert: nie E-Mail, Passwort, Codes oder Kundendaten.</summary>
/// <param name="GeraeteId">Zufällige Kennung dieses Rechners für Vaultwarden.</param>
internal sealed record Einstellungen(string ServerAdresse, Guid GeraeteId)
{
    private static Einstellungen Neu() => new(string.Empty, Guid.NewGuid());

    public static string StandardOrdner => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HaelpMi-InstallCreator");

    private static string Datei(string ordner) => Path.Combine(ordner, "einstellungen.json");

    public static Einstellungen Laden(string ordner)
    {
        try
        {
            return JsonSerializer.Deserialize<Einstellungen>(File.ReadAllText(Datei(ordner))) is { ServerAdresse: not null } gelesen && gelesen.GeraeteId != Guid.Empty
                ? gelesen
                : Neu();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            // Fehlt beim ersten Start; sonst wird die Adresse einfach neu eingegeben.
            return Neu();
        }
    }

    public void Speichern(string ordner)
    {
        Directory.CreateDirectory(ordner);
        File.WriteAllText(Datei(ordner), JsonSerializer.Serialize(this));
    }
}
