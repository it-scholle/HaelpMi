using HaelpMi.Core.Models;

namespace HaelpMi.Core.Vertrauen;

/// <summary>Wer welche Art unterschreiben darf.</summary>
internal static class Unterzeichnerregeln
{
    /// <returns>
    /// Verlangte Rolle des Ausweises. Auch ein Admin-PC antwortet und meldet mit seinem Geräteausweis (Rolle User);
    /// sein Admin-Schlüssel unterschreibt nur, was der Admin ausdrücklich bestätigt. <c>null</c>: nur die Kundenwurzel.
    /// </returns>
    public static Role? Rolle(UmschlagArt art) => art switch
    {
        UmschlagArt.Konfiguration or UmschlagArt.Freigabe => Role.Admin,
        UmschlagArt.Aktualitaetsantwort or UmschlagArt.Updatemeldung or UmschlagArt.Abmeldung => Role.User,
        UmschlagArt.Vertrauensliste => null,
        _ => throw new ArgumentOutOfRangeException(nameof(art), art, "Unbekannte Umschlagart."),
    };

    public static Schluesselzweck Zweck(Role rolle) => rolle == Role.Admin ? Schluesselzweck.Admin : Schluesselzweck.Geraet;
}
