namespace HaelpMi.Core.UpdateArea;

public enum UpdateToastKind
{
    /// <summary>Kurz vor dem Beenden des Agents: „Neue Version wird eingespielt“.</summary>
    Starting,

    /// <summary>Nach dem Neustart mit der neuen Version.</summary>
    Done,

    /// <summary>Nur, wenn der Nutzer die Startmeldung gesehen hat und das Update nicht geklappt hat.</summary>
    Failed,
}

/// <summary>Die Texte der kleinen Meldungen unten rechts. Es gibt keinen Dialog und keine Auswahl am PC; der Admin hat das Update ausgelöst.</summary>
public static class UpdateToastModel
{
    public static string TextFor(UpdateToastKind kind) => UpdateTexts.Get(kind switch
    {
        UpdateToastKind.Starting => "Toast.Starting",
        UpdateToastKind.Done => "Toast.Done",
        _ => "Toast.Failed",
    });
}
