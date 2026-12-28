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
    private static long _gesperrtSeit;
    private static readonly TimeSpan GesperrtWiederholung = TimeSpan.FromSeconds(15);

    private readonly ISchluesselablage _schluessel;
    private readonly Func<Schluesselzweck, Ausweis?> _ausweise;
    private readonly object _zwischenspeicherSperre = new();
    private Zwischenspeicher? _zwischenspeicher;

    private sealed record Zwischenspeicher(string Pfad, byte[] Bytes, Pruefergebnis<AngenommeneKonfiguration> Ergebnis);

    public KonfigurationsVertrauen(Vertrauensliste liste, ISchluesselablage schluessel, Func<Schluesselzweck, Ausweis?> ausweise)
    {
        _liste = liste;
        _schluessel = schluessel;
        _ausweise = ausweise;
    }

    internal KonfigurationsVertrauen()
    {
        _schluessel = null!;
        _ausweise = _ => null;
        _liste = null;
    }

    private readonly Vertrauensliste? _liste;

    public Vertrauensliste Liste => _liste ?? throw new InvalidOperationException("Die Vertrauensdaten dieser Installation sind nicht ladbar.");

    /// <summary>
    /// <c>true</c>, wenn die Installation eine Kundenwurzel hat, ihre Vertrauensliste aber fehlt oder nicht gilt. Das Gerät lehnt
    /// dann alles ab, statt auf den unsignierten Stand von 0.46.1 zurückzufallen.
    /// </summary>
    public bool Gesperrt => _liste is null;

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
                if (!_aktuellGeladen || (_aktuell is { Gesperrt: true } && Environment.TickCount64 - _gesperrtSeit > GesperrtWiederholung.TotalMilliseconds))
                {
                    _aktuell = LadeInstallation();
                    _aktuellGeladen = true;
                    _gesperrtSeit = Environment.TickCount64;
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
            _gesperrtSeit = Environment.TickCount64;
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
        if (Gesperrt)
        {
            return Ablehnungsgrund.Gestoppt;
        }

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
        if (Gesperrt)
        {
            return Ablehnungsgrund.Gestoppt;
        }

        var pfad = AppPaths.SignedConfigFilePath;
        if (!File.Exists(pfad))
        {
            return null;
        }

        // Der Zwischenspeicher gilt nur für genau diese Bytes. Ein Vergleich über Zeitstempel und Länge lieferte nach zwei
        // schnellen Speicherungen mit gleicher Länge den alten Stand aus (Dateizeiten sind grob, die Signaturlänge schwankt kaum).
        var bytes = LeseMitWiederholung(pfad);
        Zwischenspeicher? z;
        lock (_zwischenspeicherSperre)
        {
            z = _zwischenspeicher;
        }

        if (z is not null && z.Pfad == pfad && z.Bytes.AsSpan().SequenceEqual(bytes))
        {
            return z.Ergebnis;
        }

        var geprueft = UmschlagPruefer.PruefeGespeicherteKonfiguration(bytes, Liste);
        var ergebnis = geprueft.Gueltig
            ? Auswerten(bytes, geprueft.Wert, geprueft.Wert.UnterzeichnerGesperrt)
            : (Pruefergebnis<AngenommeneKonfiguration>)geprueft.Grund.Value;
        lock (_zwischenspeicherSperre)
        {
            _zwischenspeicher = new Zwischenspeicher(pfad, bytes, ergebnis);
        }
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
        if (Gesperrt)
        {
            throw new CryptographicException("Die Vertrauensliste dieser Installation fehlt oder gilt nicht. Den Installer erneut ausführen (Reparatur).");
        }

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
        if (Gesperrt)
        {
            return Ablehnungsgrund.Gestoppt;
        }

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
        if (Gesperrt)
        {
            throw new CryptographicException("Die Vertrauensliste dieser Installation fehlt oder gilt nicht. Den Installer erneut ausführen (Reparatur).");
        }

        var ausweis = _ausweise(Schluesselzweck.Geraet)
            ?? throw new CryptographicException("Dieser PC hat keinen Geräteausweis und kann sich nicht signiert abmelden.");
        var inhalt = AbmeldungInhalt.Schreibe(new AbmeldungInhalt { GeraeteId = geraeteId, Zeitpunkt = zeitpunkt });
        return new UmschlagErsteller(Liste.Anker, _schluessel).Erstelle(UmschlagArt.Abmeldung, inhalt, ausweis);
    }

    /// <summary>
    /// Prüfnummer des Ausweises dieses PCs für die Anzeige (Prüfwörter im Info-Fenster und im Dashboard). <c>null</c>, wenn der PC keinen
    /// gültigen Ausweis dieser Art hat.
    /// </summary>
    public Fingerabdruck? EigenerFingerabdruck(Schluesselzweck zweck) =>
        Gesperrt || _ausweise(zweck) is not { } ausweis || AusweisPruefer.Pruefe(ausweis, Liste.Anker) is not { } geprueft
            ? null
            : geprueft.Fingerabdruck;

    /// <summary>Gerätezertifikat dieses PCs zur Anzeige und Bestätigung im Dashboard.</summary>
    public Ausweis? EigenerAusweis() => _ausweise(Schluesselzweck.Geraet);

    /// <summary>
    /// Prüft einen von einem anderen Gerät gemeldeten Ausweis und liefert Geräte-ID und Fingerabdruck. Sagt nichts darüber,
    /// ob das Gerät bestätigt ist.
    /// </summary>
    public (Guid GeraeteId, Fingerabdruck Fingerabdruck)? PruefeFremdenAusweis(Ausweis ausweis) =>
        Gesperrt ? null :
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
        // Ohne deployment.json (Entwicklungs- und Testumgebungen) gibt es keine Kundenwurzel; eine vorhandene, aber unlesbare
        // Datei sperrt das Gerät dagegen.
        if (!File.Exists(AppPaths.DeploymentInfoFilePath))
        {
            return null;
        }

        Vertrauensanker? anker;
        try
        {
            anker = DeploymentInfoStore.Load().LadeVertrauensanker();
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException or FormatException or CryptographicException)
        {
            // Ob eine Kundenwurzel eingebettet ist, ist unklar: im Zweifel gesperrt, nie zurück auf 0.46.1.
            BetriebsLog.Warnung("Konfiguration", $"deployment.json ist nicht lesbar ({ex.GetType().Name}). Dieser PC lehnt signierte Angaben ab, bis die Installation repariert ist (Installer erneut ausführen).");
            return new KonfigurationsVertrauen();
        }

        if (anker is null)
        {
            return null;
        }

        try
        {
            var ablage = new Ausweisablage(AppContext.BaseDirectory);
            if (ablage.LadeVertrauensliste() is { } bytes)
            {
                var liste = Vertrauensliste.Pruefe(bytes, anker, null);
                if (liste.Gueltig)
                {
                    return new KonfigurationsVertrauen(liste.Wert, new WindowsSchluesselverwaltung(), ablage.Lade);
                }
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException or FormatException or CryptographicException)
        {
            BetriebsLog.Warnung("Konfiguration", $"Die Vertrauensliste ist nicht ladbar ({ex.GetType().Name}).");
        }

        BetriebsLog.Warnung("Konfiguration", "Die Vertrauensliste fehlt oder gilt nicht. Dieser PC lehnt signierte Angaben ab, bis die Installation repariert ist (Installer erneut ausführen).");
        return new KonfigurationsVertrauen();
    }

    private sealed class Zuruecksetzen(Action aktion) : IDisposable
    {
        public void Dispose() => aktion();
    }
}
