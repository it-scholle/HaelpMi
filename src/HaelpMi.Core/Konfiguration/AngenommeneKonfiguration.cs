using HaelpMi.Core.Models;
using HaelpMi.Core.Vertrauen;

namespace HaelpMi.Core.Konfiguration;

/// <summary>Eine Konfiguration mit gültiger Signatur. Entsteht nur in <see cref="KonfigurationsVertrauen"/>.</summary>
public sealed class AngenommeneKonfiguration
{
    internal AngenommeneKonfiguration(
        byte[] umschlag, KonfigurationsInhalt inhalt, KonfigurationsStand stand, Geraeteverzeichnis verzeichnis, bool unterzeichnerGesperrt)
    {
        Umschlag = umschlag;
        Inhalt = inhalt;
        Stand = stand;
        Verzeichnis = verzeichnis;
        UnterzeichnerGesperrt = unterzeichnerGesperrt;
    }

    /// <summary>Die Original-Bytes, so wie sie signiert wurden; nur diese werden gespeichert und weitergegeben.</summary>
    public byte[] Umschlag { get; }

    public KonfigurationsInhalt Inhalt { get; }

    public SharedConfig Konfiguration => Inhalt.Konfiguration;

    public KonfigurationsStand Stand { get; }

    internal Geraeteverzeichnis Verzeichnis { get; }

    /// <summary>Der Admin ist inzwischen gesperrt: Die Konfiguration bleibt in Betrieb, wird aber nicht weitergegeben.</summary>
    public bool UnterzeichnerGesperrt { get; }
}
