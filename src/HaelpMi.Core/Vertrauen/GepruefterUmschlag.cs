namespace HaelpMi.Core.Vertrauen;

/// <summary>Inhalt mit gültiger Signatur. Entsteht nur in <see cref="UmschlagPruefer"/>.</summary>
public sealed class GepruefterUmschlag
{
    internal GepruefterUmschlag(UmschlagArt art, ReadOnlyMemory<byte> inhalt, GepruefterAusweis unterzeichner, bool bestaetigt, bool unterzeichnerGesperrt)
    {
        Art = art;
        Inhalt = inhalt;
        Unterzeichner = unterzeichner;
        Bestaetigt = bestaetigt;
        UnterzeichnerGesperrt = unterzeichnerGesperrt;
    }

    public UmschlagArt Art { get; }

    /// <summary>Original-Bytes, wie sie signiert wurden.</summary>
    public ReadOnlyMemory<byte> Inhalt { get; }

    public GepruefterAusweis Unterzeichner { get; }

    /// <summary>
    /// Ein Admin hat Geräte-ID und Schlüssel im Geräteverzeichnis bestätigt. Bei Admin-Ausweisen immer <c>false</c>,
    /// weil das Verzeichnis nie über Admins entscheidet.
    /// </summary>
    public bool Bestaetigt { get; }

    /// <summary>
    /// Nur bei <see cref="UmschlagPruefer.PruefeGespeicherteKonfiguration"/> möglich: Die Konfiguration bleibt in Betrieb,
    /// damit Alarme weiterlaufen, darf aber nicht weitergegeben werden und braucht eine neue Admin-Signatur.
    /// </summary>
    public bool UnterzeichnerGesperrt { get; }
}
