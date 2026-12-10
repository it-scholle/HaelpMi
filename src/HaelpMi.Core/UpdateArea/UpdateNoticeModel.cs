namespace HaelpMi.Core.UpdateArea;

/// <summary>
/// Der Hinweis am PC der Nutzer („HälpMi wird aktualisiert“, Entwurf Abschnitt 8): Er erscheint, wenn der PC an der Reihe ist und nie
/// während eines Alarms. „In 1 Stunde erinnern“ gibt es so oft, wie das Tor des Updates erlaubt (<c>UpdateGateOptions.MaxPostponements</c>);
/// beim letzten Mal steht keine Zahl mehr, sondern der Hinweis, dass das Update danach ohne weitere Frage beginnt.
/// </summary>
/// <param name="CountdownLine">„Sie können noch 3 Mal …“ bzw. der Satz zum letzten Mal.</param>
/// <param name="Remind">Der linke Knopf (Fokus), der nichts ändert.</param>
/// <param name="UpdateNow">Der rechte Knopf: sofort aktualisieren.</param>
public sealed record UpdateNoticeModel(string Title, string Lead, string CountdownLine, DialogButton Remind, DialogButton UpdateNow, bool IsLast)
{
    public const string RemindId = "remind";
    public const string UpdateNowId = "now";

    /// <param name="postponementsLeft">Wie oft der Nutzer noch auf später stellen darf, dieses Mal mitgezählt (3, 2, 1).</param>
    public static UpdateNoticeModel Build(int postponementsLeft)
    {
        var last = postponementsLeft <= 1;
        return new UpdateNoticeModel(
            UpdateTexts.Get("Notice.Title"),
            UpdateTexts.Get("Notice.Lead"),
            last ? UpdateTexts.Get("Notice.Last") : UpdateTexts.Get("Notice.Left", postponementsLeft),
            new DialogButton(RemindId, UpdateTexts.Get(last ? "Btn.UpdateIn1h" : "Btn.Remind"), IsAction: false, IsDefault: true),
            new DialogButton(UpdateNowId, UpdateTexts.Get("Btn.UpdateNow"), IsAction: true, IsDefault: false),
            last);
    }

    /// <summary>„Erinnerung um 14:05“ bzw. beim letzten Mal „Das Update beginnt um 14:05.“</summary>
    public string ConfirmationLine(DateTimeOffset at) => IsLast
        ? UpdateTexts.Get("Notice.UpdateAt", UpdateAreaDialogs.Time(at))
        : UpdateTexts.Get("Notice.RemindAt", UpdateAreaDialogs.Time(at));

    /// <summary>Die unaufdringliche Meldung nach dem Update (unten rechts).</summary>
    public static string DoneText(string? version) =>
        string.IsNullOrWhiteSpace(version) ? UpdateTexts.Get("Notice.DoneNoVersion") : UpdateTexts.Get("Notice.Done", version);

    public static string FailedText() => UpdateTexts.Get("Notice.Failed");
}
