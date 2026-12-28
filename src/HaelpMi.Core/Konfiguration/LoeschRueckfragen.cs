using HaelpMi.Core.UpdateArea;

namespace HaelpMi.Core.Konfiguration;

/// <summary>Rückfragen vor dem Löschen: nennen die Folge, „Abbrechen“ ist der Standard.</summary>
public static class LoeschRueckfragen
{
    public const string LoeschenId = "delete";

    public static UpdateDialog Geraet(string pcName) => Rueckfrage(
        $"PC „{pcName}“ endgültig löschen?",
        "Der PC kann dann weder alarmieren noch Alarme empfangen. Das lässt sich nicht rückgängig machen.",
        "Soll er wieder mitmachen, deinstallieren Sie HälpMi an diesem PC, entfernen dabei auch die gespeicherten Einstellungen und installieren neu.",
        "Endgültig löschen");

    public static UpdateDialog Gruppe(string name) => Rueckfrage(
        $"Gruppe „{name}“ löschen?",
        "In Alarm-Profilen, in denen die Gruppe Sender oder Empfänger ist, fällt sie weg. Das lässt sich nicht rückgängig machen.",
        "Prüfen Sie diese Alarm-Profile danach.",
        "Gruppe löschen");

    public static UpdateDialog Profil(string name) => Rueckfrage(
        $"Alarm-Profil „{name}“ löschen?",
        "Dieser Alarm und sein Tastenkürzel werden auf allen PCs entfernt. Das lässt sich nicht rückgängig machen.",
        null,
        "Alarm-Profil löschen");

    private static UpdateDialog Rueckfrage(string titel, string folge, string? hinweis, string loeschen) => new(
        "delete",
        titel,
        hinweis is null ? [] : [hinweis],
        [
            new DialogButton("cancel", "Abbrechen", IsAction: false, IsDefault: true),
            new DialogButton(LoeschenId, loeschen, IsAction: true, IsDefault: false, IsDestructive: true),
        ],
        Warning: folge);
}
