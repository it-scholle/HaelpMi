namespace HaelpMi.Core.Licensing;

/// <summary>
/// Ergebnis von <see cref="LicenseReader.Load(Guid)"/>. <see cref="License"/> ist nur bei
/// <see cref="LicenseStatus.Valid"/> oder <see cref="LicenseStatus.Expired"/> gesetzt - bei
/// <see cref="LicenseStatus.Invalid"/> ist den gelesenen Feldern nicht zu trauen (die
/// Signatur- bzw. Kundengruppenprüfung ist genau dafür da), bei
/// <see cref="LicenseStatus.Missing"/> gibt es keine Datei zum Lesen.
/// </summary>
public sealed record LicenseCheckResult(LicenseStatus Status, License? License)
{
    /// <summary>
    /// Gesetzt, solange die Datei da ist, sich aber nicht lesen lässt (z. B. gesperrt). <see cref="License"/> ist dann der
    /// zuletzt bekannte Stand oder, ohne ihn bzw. nach <see cref="LicenseRuntime.ReadFailureGracePeriod"/>, <c>null</c>
    /// mit <see cref="LicenseStatus.Missing"/>.
    /// </summary>
    public DateTime? ReadFailedSinceUtc { get; init; }

    /// <summary>Ob eine vorgemerkte Lizenz jetzt gilt, ließ sich wegen einer gesperrten Datei nicht feststellen; bald erneut prüfen.</summary>
    public bool PendingSwitchUndecided { get; init; }
}
