using System.Security.Cryptography;
using HaelpMi.Core.Models;

namespace HaelpMi.Core.Vertrauen;

/// <summary>Prüft, ob dieser PC signieren kann: Schlüssel nutzbar und passender, gültiger Ausweis vorhanden. Ändert nie etwas.</summary>
public sealed class Eigenpruefung(ISchluesselablage schluessel, Ausweisablage ablage)
{
    /// <returns><c>null</c>, wenn alles stimmt; sonst der Grund für das Betriebs-Log.</returns>
    public string? Pruefe(Schluesselzweck zweck, DeploymentInfo installation, Guid geraeteId)
    {
        try
        {
            if (installation.LadeVertrauensanker() is not { } anker)
            {
                return "keine Kundenwurzel in deployment.json";
            }

            if (ablage.LadeVertrauensliste() is not { } bytes)
            {
                return "Vertrauensliste fehlt";
            }

            var liste = Vertrauensliste.Pruefe(bytes, anker, null);
            if (!liste.Gueltig)
            {
                return $"Vertrauensliste ungültig ({liste.Grund})";
            }

            if (ablage.Lade(zweck) is not { } ausweis)
            {
                return "Ausweis fehlt";
            }

            using var eigener = schluessel.Oeffne(zweck);
            return PruefeAusweis(ausweis, zweck, eigener, liste.Wert, geraeteId) is { } grund ? $"Ausweis gilt nicht ({grund})" : null;
        }
        catch (Exception ex) when (ex is CryptographicException or IOException or UnauthorizedAccessException or FormatException or ArgumentException)
        {
            return $"Schlüssel oder Ausweis nicht nutzbar ({ex.GetType().Name}, 0x{ex.HResult:X8})";
        }
    }

    internal static Ablehnungsgrund? PruefeAusweis(
        Ausweis ausweis, Schluesselzweck zweck, ECDsa eigener, Vertrauensliste liste, Guid geraeteId)
    {
        if (AusweisPruefer.Pruefe(ausweis, liste.Anker) is not { } geprueft || geprueft.GeraeteId != geraeteId)
        {
            return Ablehnungsgrund.AusweisUngueltig;
        }

        if (geprueft.Rolle != (zweck == Schluesselzweck.Admin ? Role.Admin : Role.User))
        {
            return Ablehnungsgrund.FalscheRolle;
        }

        // Probesignatur statt Schlüsselvergleich: belegt auch das Recht zum Signieren.
        var probe = RandomNumberGenerator.GetBytes(32);
        return geprueft.Schluessel.Prueft(probe, eigener.SignData(probe, HashAlgorithmName.SHA256))
            ? liste.PruefeSperre(geprueft, null)
            : Ablehnungsgrund.SignaturUngueltig;
    }
}
