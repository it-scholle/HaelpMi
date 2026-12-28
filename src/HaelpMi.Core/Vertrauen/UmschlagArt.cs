namespace HaelpMi.Core.Vertrauen;

/// <summary>Art eines signierten Umschlags. Die Zahlen stehen im dauerhaft lesbaren Format und werden nie neu vergeben.</summary>
public enum UmschlagArt : ushort
{
    Konfiguration = 1,
    Freigabe = 2,
    Aktualitaetsantwort = 3,
    Updatemeldung = 4,
    Vertrauensliste = 5,
    Abmeldung = 6,
}
