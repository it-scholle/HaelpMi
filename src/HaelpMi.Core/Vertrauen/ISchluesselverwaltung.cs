using System.Security.Cryptography;

namespace HaelpMi.Core.Vertrauen;

/// <summary>Legt Schlüssel an und entfernt sie. Nur für Installation und Deinstallation mit Administratorrechten, nie für den Agent.</summary>
public interface ISchluesselverwaltung : ISchluesselablage
{
    /// <summary>Behält einen brauchbaren Schlüssel und setzt nur seine Zugriffsrechte neu; sonst entsteht ein neuer.</summary>
    /// <param name="kontoSid">Berechtigtes Windows-Konto, nur bei <see cref="Schluesselzweck.Admin"/>.</param>
    /// <exception cref="CryptographicException">Der Schlüssel ließ sich nicht anlegen.</exception>
    void StelleBereit(Schluesselzweck zweck, string? kontoSid);

    /// <summary>Ohne Wirkung, wenn es den Schlüssel nicht gibt.</summary>
    /// <exception cref="CryptographicException">Der Schlüssel ließ sich nicht entfernen.</exception>
    void Entferne(Schluesselzweck zweck);
}
