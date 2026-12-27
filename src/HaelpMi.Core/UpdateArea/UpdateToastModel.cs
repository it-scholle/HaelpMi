using System.Globalization;
using HaelpMi.Core.UpdateDistribution;

namespace HaelpMi.Core.UpdateArea;

public enum UpdateToastKind
{
    /// <summary>Kurz vor dem Beenden des Agents: „Neue Version wird eingespielt“.</summary>
    Starting,

    /// <summary>Nach dem Neustart mit der neuen Version.</summary>
    Done,

    /// <summary>Das Update hat nicht geklappt oder sich nicht zurückgemeldet. Die Meldung bleibt stehen, bis man sie schließt.</summary>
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

    /// <param name="version">Die Version, die eingespielt werden sollte.</param>
    /// <param name="code">Fehlercode des Update-Dienstes; <c>null</c>, wenn keine Rückmeldung kam.</param>
    public static string FailureDetails(string version, DateTimeOffset time, string? code, string? contact)
    {
        var reason = code is null ? UpdateTexts.Get("Toast.NoAnswer")
            : code.Contains("RueckwegGescheitert", StringComparison.Ordinal) ? UpdateTexts.Get("Toast.RollbackFailed")
            : UpdateFailureAdvice.For(code).Summary;
        return UpdateTexts.Get(
            "Toast.FailedDetails", version, time.ToLocalTime().ToString("dd.MM. HH:mm", CultureInfo.InvariantCulture), reason, UpdateTexts.NoOwnIt(contact));
    }
}
