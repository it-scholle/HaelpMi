using System.Security.Cryptography;
using HaelpMi.Core.Models;

namespace HaelpMi.Core.Vertrauen;

/// <summary>
/// Schritt des Installers mit Administratorrechten: legt die Schlüssel dieses PCs an und stellt mit den Beitrittsschlüsseln
/// die Ausweise aus. Bei Reparatur und Update bleiben Schlüssel und gültige Ausweise erhalten.
/// </summary>
public sealed class Ausweiseinrichtung(ISchluesselverwaltung schluessel, Ausweisablage ablage)
{
    private const string ErneutInstallieren =
        "Bitte den Installer noch einmal ausführen. Bleibt der Fehler, das Setup-Protokoll an den HälpMi-Anbieter schicken.";

    /// <param name="beitrittsordner">Ordner mit den ausgepackten Dateien; die geheimen Schlüssel darin sind danach gelöscht.</param>
    /// <param name="kontoSid">Konto mit Dashboard-Zugang; Pflicht bei der Rolle Admin.</param>
    /// <exception cref="EinrichtungsException">Mit Meldung und Lösungsweg für den Nutzer.</exception>
    public void Richte(DeploymentInfo installation, Guid geraeteId, string beitrittsordner, string? kontoSid)
    {
        try
        {
            var istAdmin = installation.Role == Role.Admin;
            using var daten = Beitrittsdaten.LiesUndLoesche(beitrittsordner, istAdmin);
            var anker = installation.LadeVertrauensanker()
                ?? throw new EinrichtungsException($"In deployment.json fehlt die Kundenwurzel. {ErneutInstallieren}");
            var (liste, neueListe) = WaehleVertrauensliste(daten.Vertrauensliste, anker);

            var geraet = StelleAusweisBereit(Schluesselzweck.Geraet, daten.User, liste, geraeteId, null);
            Ausweis? admin = null;
            if (istAdmin)
            {
                admin = StelleAusweisBereit(Schluesselzweck.Admin, daten.Admin!, liste, geraeteId,
                    kontoSid ?? throw new EinrichtungsException($"Das Windows-Konto für das Dashboard fehlt. {ErneutInstallieren}"));
            }
            else
            {
                // Aus dem Admin-PC wird ein User-PC: Der Admin-Schlüssel darf nicht nutzbar liegen bleiben.
                schluessel.Entferne(Schluesselzweck.Admin);
            }

            ablage.Speichere(geraet, admin, neueListe);
        }
        catch (Exception ex) when (ex is CryptographicException or IOException or UnauthorizedAccessException or ArgumentException or FormatException)
        {
            throw new EinrichtungsException(
                $"Die Schlüssel dieses PCs konnten nicht eingerichtet werden ({ex.GetType().Name}, 0x{ex.HResult:X8}). {ErneutInstallieren}", ex);
        }
    }

    /// <summary>Für die Deinstallation mit „Daten entfernen“. Versucht immer beide Schlüssel.</summary>
    /// <exception cref="AggregateException">Mindestens ein Schlüssel ließ sich nicht entfernen.</exception>
    public static void EntferneSchluessel(ISchluesselverwaltung schluessel)
    {
        var fehler = new List<Exception>();
        foreach (var zweck in Enum.GetValues<Schluesselzweck>())
        {
            try
            {
                schluessel.Entferne(zweck);
            }
            catch (CryptographicException ex)
            {
                fehler.Add(ex);
            }
        }

        if (fehler.Count > 0)
        {
            throw new AggregateException(fehler);
        }
    }

    /// <summary>Ein älterer Installer darf eine neuere Liste mit Sperren nicht ersetzen.</summary>
    private (Vertrauensliste Liste, byte[]? Neu) WaehleVertrauensliste(byte[] ausInstaller, Vertrauensanker anker)
    {
        var vorhanden = ablage.LadeVertrauensliste() is { } bytes ? Vertrauensliste.Pruefe(bytes, anker, null).Wert : null;
        var ergebnis = Vertrauensliste.Pruefe(ausInstaller, anker, vorhanden);
        if (ergebnis.Gueltig)
        {
            return ReferenceEquals(ergebnis.Wert, vorhanden) ? (vorhanden, null) : (ergebnis.Wert, ausInstaller);
        }

        return vorhanden is not null && ergebnis.Grund == Ablehnungsgrund.Veraltet
            ? (vorhanden, null)
            : throw new EinrichtungsException(
                $"Die Vertrauensliste in diesem Installer ist ungültig ({ergebnis.Grund}). Bitte beim HälpMi-Anbieter einen neuen Installer anfordern.");
    }

    private Ausweis StelleAusweisBereit(
        Schluesselzweck zweck, Beitrittsschluessel beitritt, Vertrauensliste liste, Guid geraeteId, string? kontoSid)
    {
        schluessel.StelleBereit(zweck, kontoSid);
        using var eigener = schluessel.Oeffne(zweck);
        var vorhanden = ablage.Lade(zweck);
        if (vorhanden is not null && Eigenpruefung.PruefeAusweis(vorhanden, zweck, eigener, liste, geraeteId) is null)
        {
            return vorhanden;
        }

        var neu = AusweisAussteller.StelleAus(liste.Anker, beitritt.Zwischenstelle, beitritt.Schluessel, eigener, geraeteId);
        return Eigenpruefung.PruefeAusweis(neu, zweck, eigener, liste, geraeteId) switch
        {
            null => neu,
            Ablehnungsgrund.AusstellerGesperrt => throw new EinrichtungsException(
                "Dieser Installer ist gesperrt. Bitte beim HälpMi-Anbieter einen neuen Installer anfordern."),
            Ablehnungsgrund.AusweisGesperrt => throw new EinrichtungsException(
                "Der Ausweis dieses PCs ist gesperrt. Bitte beim HälpMi-Anbieter klären, ob der PC wieder teilnehmen darf."),
            var grund => throw new EinrichtungsException($"Der neue Ausweis dieses PCs ist ungültig ({grund}). {ErneutInstallieren}"),
        };
    }
}
