using System.Security.Cryptography;
using HaelpMi.Core.Diagnostics;
using HaelpMi.Core.Models;
using HaelpMi.Core.Storage;
using HaelpMi.Core.Vertrauen;

namespace HaelpMi.Core.Konfiguration;

/// <summary>
/// Prüft, speichert und erzeugt signierte Konfigurationen und Abmeldungen dieses PCs. Geprüft wird beim Empfang und beim
/// Laden von der Platte, denn der Datenordner ist für normale Nutzer beschreibbar. Ohne Kundenwurzel (Test-Installer,
/// die direkt mit ISCC gebaut wurden) gibt es keine Instanz; diese Geräte verhalten sich wie 0.46.1.
/// </summary>
public sealed class KonfigurationsVertrauen
{
    private static readonly object Sperre = new();
    private static KonfigurationsVertrauen? _aktuell;
    private static bool _aktuellGeladen;

    private readonly ISchluesselablage _schluessel;
    private readonly Func<Schluesselzweck, Ausweis?> _ausweise;
    private (string Pfad, long Zeit, long Laenge, Pruefergebnis<AngenommeneKonfiguration> Ergebnis)? _zwischenspeicher;

    public KonfigurationsVertrauen(Vertrauensliste liste, ISchluesselablage schluessel, Func<Schluesselzweck, Ausweis?> ausweise)
    {
        Liste = liste;
        _schluessel = schluessel;
        _ausweise = ausweise;
    }

    public Vertrauensliste Liste { get; }

    /// <summary>
    /// Die Vertrauensdaten dieser Installation (Kundenwurzel aus <c>deployment.json</c>, Vertrauensliste und Ausweise im
    /// Programmordner), beim ersten Zugriff geladen. <c>null</c>, wenn die Installation keine Kundenwurzel hat oder die
    /// Vertrauensliste fehlt oder nicht gilt; dann gilt der Stand von 0.46.1.
    /// </summary>
    public static KonfigurationsVertrauen? Aktuell
    {
        get
        {
            lock (Sperre)
            {
                if (!_aktuellGeladen)
                {
                    _aktuell = LadeInstallation();
                    _aktuellGeladen = true;
                }

                return _aktuell;
            }
        }
    }

    /// <summary>Nur für Tests: ersetzt die Vertrauensdaten der Installation.</summary>
    public static IDisposable UseForTests(KonfigurationsVertrauen? vertrauen)
    {
        lock (Sperre)
        {
            var (vorher, geladen) = (_aktuell, _aktuellGeladen);
            (_aktuell, _aktuellGeladen) = (vertrauen, true);
            return new Zuruecksetzen(() =>
            {
                lock (Sperre)
                {
                    (_aktuell, _aktuellGeladen) = (vorher, geladen);
                }
            });
        }
    }

    /// <summary>Prüft eine empfangene Konfiguration einschließlich der Reihenfolge gegen die geltende.</summary>
    /// <param name="bekannt">Die geltende Konfiguration dieses PCs, falls schon eine signierte vorliegt.</param>
    public Pruefergebnis<AngenommeneKonfiguration> PruefeEmpfangene(ReadOnlyMemory<byte> umschlag, AngenommeneKonfiguration? bekannt)
    {
        var geprueft = UmschlagPruefer.Pruefe(umschlag, UmschlagArt.Konfiguration, Liste, bekannt?.Verzeichnis);
        if (!geprueft.Gueltig)
        {
            return geprueft.Grund.Value;
        }

        var angenommen = Auswerten(umschlag, geprueft.Wert, unterzeichnerGesperrt: false);
        if (!angenommen.Gueltig)
        {
            return angenommen;
        }

        return angenommen.Wert.Stand.PruefeUebernahme(bekannt?.Stand, Liste) is { } grund ? grund : angenommen;
    }

    /// <summary>
    /// Lädt die eigene Konfiguration von der Platte und prüft sie erneut.
    /// </summary>
    /// <returns><c>null</c>, wenn es noch keine signierte Konfiguration gibt; sonst die Konfiguration oder der Grund der Ablehnung.</returns>
    public Pruefergebnis<AngenommeneKonfiguration>? LadeGespeicherte()
    {
        var pfad = AppPaths.SignedConfigFilePath;
        if (!File.Exists(pfad))
        {
            return null;
        }

        var datei = new FileInfo(pfad);
        if (_zwischenspeicher is { } z && z.Pfad == pfad && z.Zeit == datei.LastWriteTimeUtc.Ticks && z.Laenge == datei.Length)
        {
            return z.Ergebnis;
        }

        var bytes = LeseMitWiederholung(pfad);
        var geprueft = UmschlagPruefer.PruefeGespeicherteKonfiguration(bytes, Liste);
        var ergebnis = geprueft.Gueltig
            ? Auswerten(bytes, geprueft.Wert, geprueft.Wert.UnterzeichnerGesperrt)
            : (Pruefergebnis<AngenommeneKonfiguration>)geprueft.Grund.Value;
        _zwischenspeicher = (pfad, datei.LastWriteTimeUtc.Ticks, datei.Length, ergebnis);
        if (!ergebnis.Gueltig)
        {
            BetriebsLog.Warnung(
                "Konfiguration",
                $"Die gespeicherte signierte Konfiguration gilt nicht ({ergebnis.Grund}). Dieser PC arbeitet ohne Konfiguration weiter, bis ein Admin-PC sie neu verteilt; bleibt es dabei, den Admin-PC prüfen.");
        }
        else if (ergebnis.Wert.UnterzeichnerGesperrt)
        {
            BetriebsLog.Warnung("Konfiguration", "Der Admin, der die Konfiguration signiert hat, ist gesperrt. Ein gültiger Admin muss sie neu signieren.");
        }

        return ergebnis;
    }

    /// <summary>Speichert eine geprüfte Konfiguration; nur der Umschlag, nie eine abgeleitete Form.</summary>
    public void Speichere(AngenommeneKonfiguration konfiguration)
    {
        var pfad = AppPaths.SignedConfigFilePath;
        Directory.CreateDirectory(Path.GetDirectoryName(pfad)!);
        var temp = pfad + ".tmp-" + Guid.NewGuid().ToString("N");
        File.WriteAllBytes(temp, konfiguration.Umschlag);
        for (var versuch = 0; ; versuch++)
        {
            try
            {
                File.Move(temp, pfad, overwrite: true);
                return;
            }
            catch (IOException) when (versuch < 30)
            {
                Thread.Sleep(100);
            }
        }
    }

    /// <summary>Signiert eine Konfiguration mit dem Admin-Schlüssel dieses PCs und prüft sie dabei wie beim Empfang.</summary>
    /// <exception cref="CryptographicException">Kein nutzbarer Admin-Schlüssel oder Admin-Ausweis; der Text nennt den Lösungsweg.</exception>
    public AngenommeneKonfiguration Signiere(SharedConfig konfiguration, DateTimeOffset zeitpunkt, AngenommeneKonfiguration? bekannt)
    {
        var ausweis = _ausweise(Schluesselzweck.Admin)
            ?? throw new CryptographicException(
                "Dieser PC hat keinen Admin-Ausweis und kann keine Konfiguration signieren. Den Admin-Installer erneut ausführen (Reparatur).");
        var inhalt = new KonfigurationsInhalt
        {
            Formatversion = KonfigurationsInhalt.AktuelleFormatversion,
            Zeitpunkt = zeitpunkt,
            Epoche = Liste.Epoche,
            Konfiguration = konfiguration,
        };
        var umschlag = new UmschlagErsteller(Liste.Anker, _schluessel).Erstelle(UmschlagArt.Konfiguration, KonfigurationsInhalt.Schreibe(inhalt), ausweis);
        var ergebnis = PruefeEmpfangene(umschlag, bekannt);
        return ergebnis.Gueltig
            ? ergebnis.Wert
            : throw new CryptographicException($"Die neue Konfiguration gilt nicht ({ergebnis.Grund}). Den Admin-Installer erneut ausführen (Reparatur).");
    }

    /// <summary>
    /// Prüft die Selbstabmeldung eines Geräts. Sie wirkt nur, wenn ein Admin das Gerät im Verzeichnis bestätigt hat; sonst könnte
    /// jeder mit dem User-Installer eine fremde Geräte-ID abmelden.
    /// </summary>
    public Pruefergebnis<AbmeldungInhalt> PruefeAbmeldung(ReadOnlyMemory<byte> umschlag, Geraeteverzeichnis? verzeichnis)
    {
        var geprueft = UmschlagPruefer.Pruefe(umschlag, UmschlagArt.Abmeldung, Liste, verzeichnis);
        if (!geprueft.Gueltig)
        {
            return geprueft.Grund.Value;
        }

        if (!geprueft.Wert.Bestaetigt)
        {
            return Ablehnungsgrund.AusweisUngueltig;
        }

        var inhalt = AbmeldungInhalt.Lese(geprueft.Wert.Inhalt.Span);
        return inhalt.Gueltig && inhalt.Wert.GeraeteId != geprueft.Wert.Unterzeichner.GeraeteId
            ? Ablehnungsgrund.InhaltUngueltig
            : inhalt;
    }

    /// <summary>Signiert die Abmeldung dieses PCs mit dem Geräteschlüssel.</summary>
    /// <exception cref="CryptographicException">Kein nutzbarer Geräteschlüssel oder -ausweis.</exception>
    public byte[] SigniereAbmeldung(Guid geraeteId, DateTimeOffset zeitpunkt)
    {
        var ausweis = _ausweise(Schluesselzweck.Geraet)
            ?? throw new CryptographicException("Dieser PC hat keinen Geräteausweis und kann sich nicht signiert abmelden.");
        var inhalt = AbmeldungInhalt.Schreibe(new AbmeldungInhalt { GeraeteId = geraeteId, Zeitpunkt = zeitpunkt });
        return new UmschlagErsteller(Liste.Anker, _schluessel).Erstelle(UmschlagArt.Abmeldung, inhalt, ausweis);
    }

    /// <summary>Gerätezertifikat dieses PCs zur Anzeige und Bestätigung im Dashboard.</summary>
    public Ausweis? EigenerAusweis() => _ausweise(Schluesselzweck.Geraet);

    /// <summary>
    /// Prüft einen von einem anderen Gerät gemeldeten Ausweis und liefert Geräte-ID und Fingerabdruck. Sagt nichts darüber,
    /// ob das Gerät bestätigt ist.
    /// </summary>
    public (Guid GeraeteId, Fingerabdruck Fingerabdruck)? PruefeFremdenAusweis(Ausweis ausweis) =>
        AusweisPruefer.Pruefe(ausweis, Liste.Anker) is { Rolle: Role.User } geprueft
        && Liste.PruefeSperre(geprueft, verzeichnis: null) is null
            ? (geprueft.GeraeteId, geprueft.Fingerabdruck)
            : null;

    private static Pruefergebnis<AngenommeneKonfiguration> Auswerten(ReadOnlyMemory<byte> umschlag, GepruefterUmschlag geprueft, bool unterzeichnerGesperrt)
    {
        var inhalt = KonfigurationsInhalt.Lese(geprueft.Inhalt.Span);
        if (!inhalt.Gueltig)
        {
            return inhalt.Grund.Value;
        }

        var stand = new KonfigurationsStand(
            inhalt.Wert.Epoche, inhalt.Wert.Zaehler, inhalt.Wert.Zeitpunkt, geprueft.Unterzeichner.GeraeteId);
        return new AngenommeneKonfiguration(umschlag.ToArray(), inhalt.Wert, stand, inhalt.Wert.Verzeichnis(geprueft), unterzeichnerGesperrt);
    }

    private static byte[] LeseMitWiederholung(string pfad)
    {
        for (var versuch = 0; ; versuch++)
        {
            try
            {
                return File.ReadAllBytes(pfad);
            }
            catch (IOException) when (versuch < 30)
            {
                Thread.Sleep(100);
            }
        }
    }

    private static KonfigurationsVertrauen? LadeInstallation()
    {
        try
        {
            var installation = DeploymentInfoStore.Load();
            var anker = installation.LadeVertrauensanker();
            var ablage = new Ausweisablage(AppContext.BaseDirectory);
            if (anker is null || ablage.LadeVertrauensliste() is not { } bytes)
            {
                return null;
            }

            var liste = Vertrauensliste.Pruefe(bytes, anker, null);
            return liste.Gueltig ? new KonfigurationsVertrauen(liste.Wert, new WindowsSchluesselverwaltung(), ablage.Lade) : null;
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException or FormatException or CryptographicException)
        {
            return null;
        }
    }

    private sealed class Zuruecksetzen(Action aktion) : IDisposable
    {
        public void Dispose() => aktion();
    }
}
