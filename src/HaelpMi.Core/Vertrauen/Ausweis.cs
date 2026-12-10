using HaelpMi.Core.Models;

namespace HaelpMi.Core.Vertrauen;

/// <summary>Ungeprüfter Ausweis: Gerätezertifikat und ausstellende Zwischenstelle, beide DER. Die Wurzel reist nie mit.</summary>
public sealed record Ausweis(ReadOnlyMemory<byte> Geraet, ReadOnlyMemory<byte> Zwischenstelle)
{
    /// <summary>Höchstgröße je Zertifikat in Byte; echte Ausweise liegen bei etwa 500.</summary>
    public const int MaxZertifikat = 4 * 1024;
}

/// <summary>Ausweis mit gültiger Kette zur Kundenwurzel. Sagt nichts über Sperren, siehe <see cref="Vertrauensliste"/>.</summary>
public sealed record GepruefterAusweis
{
    internal GepruefterAusweis(Vertrauensanker anker, Guid geraeteId, Role rolle, OeffentlicherSchluessel schluessel, Fingerabdruck aussteller)
    {
        Anker = anker;
        GeraeteId = geraeteId;
        Rolle = rolle;
        Schluessel = schluessel;
        Aussteller = aussteller;
    }

    public Guid GeraeteId { get; }

    /// <summary>Rolle der ausstellenden Zwischenstelle, nie eine Angabe des Geräts.</summary>
    public Role Rolle { get; }

    public Fingerabdruck Fingerabdruck => Schluessel.Fingerabdruck;

    public Fingerabdruck Aussteller { get; }

    internal Vertrauensanker Anker { get; }

    internal OeffentlicherSchluessel Schluessel { get; }
}

/// <summary>Öffentliche Auskunft über einen Ausweis, ohne die Prüfklasse selbst freizugeben.</summary>
public static class AusweisAuskunft
{
    /// <returns>Fingerabdruck des Schlüssels, wenn der Ausweis eine gültige Kette zur Kundenwurzel hat, sonst <c>null</c>.</returns>
    public static Fingerabdruck? Fingerabdruck(Ausweis ausweis, Vertrauensanker anker) => AusweisPruefer.Pruefe(ausweis, anker)?.Fingerabdruck;
}
