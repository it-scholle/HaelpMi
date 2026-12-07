using System.IO;
using System.Text.Json;

namespace HaelpMi.InstallCreator.Kundendaten;

/// <summary>Gemerkt wird nur die Server-Adresse; E-Mail, Passwort und Codes nie.</summary>
internal sealed record Einstellungen(string ServerAdresse)
{
    public static string StandardOrdner => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HaelpMi-InstallCreator");

    private static string Datei(string ordner) => Path.Combine(ordner, "einstellungen.json");

    public static Einstellungen Laden(string ordner)
    {
        try
        {
            return JsonSerializer.Deserialize<Einstellungen>(File.ReadAllText(Datei(ordner))) is { ServerAdresse: not null } gelesen
                ? gelesen
                : new Einstellungen(string.Empty);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            // Fehlt beim ersten Start; sonst wird die Adresse einfach neu eingegeben.
            return new Einstellungen(string.Empty);
        }
    }

    public void Speichern(string ordner)
    {
        Directory.CreateDirectory(ordner);
        File.WriteAllText(Datei(ordner), JsonSerializer.Serialize(this));
    }
}
