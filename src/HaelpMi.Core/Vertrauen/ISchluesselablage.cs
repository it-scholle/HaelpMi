using System.Security.Cryptography;

namespace HaelpMi.Core.Vertrauen;

public enum Schluesselzweck
{
    /// <summary>Geräteschlüssel, nutzbar für jeden am PC angemeldeten Nutzer.</summary>
    Geraet,

    /// <summary>Admin-Schlüssel, nutzbar nur für den Windows-Nutzer mit Dashboard-Zugang.</summary>
    Admin,
}

/// <summary>Zugang zu den geheimen Schlüsseln dieses PCs. Trennt den Vertrauenskern vom Windows-Schlüsselspeicher.</summary>
public interface ISchluesselablage
{
    /// <summary>Öffnet den P-256-Schlüssel zum Signieren; der Aufrufer gibt ihn wieder frei.</summary>
    /// <exception cref="CryptographicException">Schlüssel fehlt oder ist für den aktuellen Nutzer gesperrt.</exception>
    ECDsa Oeffne(Schluesselzweck zweck);
}
