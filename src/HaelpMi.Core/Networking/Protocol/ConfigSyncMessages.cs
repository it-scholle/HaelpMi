namespace HaelpMi.Core.Networking.Protocol;

/// <summary>
/// UDP broadcast announce for a config change (Teil 2, Abschnitt 10 - "analog zum
/// Boot-Call"). Carries only the new version number, not the payload itself - a
/// receiver whose own <see cref="OriginDeviceId"/>... whose own applied version is
/// lower connects directly back to <see cref="OriginDeviceId"/> to pull the full
/// <see cref="Models.SharedConfig"/> over TCP (<see cref="ConfigSyncPullRequestMessage"/>),
/// keeping the broadcast itself small regardless of how large the shared config grows.
/// <paramref name="Epoche"/> ist die Epoche der Vertrauensliste, mit der die Konfiguration signiert wurde; der Stand ist
/// (Epoche, Version). Fehlt das Feld (0.46.1) oder ist es 0, gilt die Konfiguration als unsigniert.
/// </summary>
public sealed record ConfigSyncAnnounceMessage(
    Guid CustomerGroupId,
    Guid OriginDeviceId,
    int ConfigVersion,
    DateTimeOffset SentAtUtc,
    long Epoche = 0);

/// <summary>
/// TCP pull request sent to <see cref="ConfigSyncAnnounceMessage.OriginDeviceId"/> after seeing a newer announce.
/// <paramref name="Signiert"/> kennzeichnet Geräte, die nur eine signierte Konfiguration annehmen; sie bekommen nie die alte
/// Form. 0.46.1 kennt das Feld nicht und bekommt deshalb ausschließlich die alte Form (Plan, Abschnitt D).
/// </summary>
public sealed record ConfigSyncPullRequestMessage(Guid CustomerGroupId, Guid RequesterDeviceId, bool Signiert = false, bool NurAusweis = false);

/// <summary>
/// Response to a pull request. Eine Antwort enthält entweder die alte Form (<paramref name="Config"/>, ohne Verzeichnis und
/// Status, für 0.46.1) oder den signierten Umschlag (<paramref name="SignierteKonfiguration"/>, Base64), nie beides: Altgeräte
/// lesen höchstens 8 KiB je Nachricht. Beide leer heißt: nichts zu liefern.
/// Auf eine Anfrage mit <c>NurAusweis</c> antwortet das Gerät nur mit seinem Geräteausweis (Base64), damit ein Admin ihn
/// prüfen und das Gerät bestätigen kann.
/// </summary>
public sealed record ConfigSyncPullResponseMessage(
    Guid CustomerGroupId,
    Models.SharedConfig? Config = null,
    string? SignierteKonfiguration = null,
    string? Geraeteausweis = null,
    string? Zwischenstelle = null);
