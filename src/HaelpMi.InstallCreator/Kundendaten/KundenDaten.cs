using System.Text.Json;

namespace HaelpMi.InstallCreator.Kundendaten;

/// <summary>Ein fertig gebauter Admin-Installer. Test oder Produktiv ergibt sich aus dem <see cref="KundenBereich"/>.</summary>
/// <param name="LizenzId">Die beim Bauen neueste Lizenz des Kundenkreises; null, wenn noch keine ausgestellt war.</param>
internal sealed record InstallerBuild(Guid CustomerGroupId, string Version, DateTime Datum, Guid? LizenzId);

/// <summary>
/// Was ein Installer-Build vom Kunden braucht. Von den geheimen Schlüsseln sind nur die Beitrittsschlüssel dabei,
/// die in die Installer gehören; Lizenzschlüssel und Kundenwurzel bleiben im Tresor.
/// </summary>
internal sealed record Kundenkreis(
    Guid CustomerGroupId, string PublicKeyHex, string Kundenname, bool KundeNeu, bool SchluesselNeu, Beitrittsdaten Beitritt, bool VertrauenNeu);

/// <summary>Kunden einer Nummernreihe; Produktiv und Test sind vollständig getrennt.</summary>
internal sealed class KundenBereich
{
    /// <summary>Untergrenze für die nächste Nummer (übernommener Zähler); maßgeblich ist <see cref="NaechsteNummer"/>.</summary>
    public int NaechsteKundennummer { get; set; } = 1;
    public List<CustomerRegistryEntry> Kunden { get; set; } = [];
    public List<LicenseRegistryEntry> Lizenzen { get; set; } = [];
    public List<LicenseKeyPairEntry> Schluesselpaare { get; set; } = [];
    public List<InstallerBuild> Builds { get; set; } = [];

    /// <summary>Ab Schema 2. Fehlt für Kunden, die noch keinen Installer mit Kundenwurzel bekommen haben.</summary>
    public List<Kundenvertrauen> Vertrauen { get; set; } = [];

    public int NaechsteNummer() =>
        Math.Max(NaechsteKundennummer, Kunden.Count > 0 ? Kunden.Max(k => k.Kundennummer) + 1 : 0);

    /// <summary>Altbestände können mehrere Kundenkreise zu einer Nummer enthalten; der älteste steht vorn.</summary>
    public List<CustomerRegistryEntry> KundenMitNummer(int kundennummer) =>
        Kunden.Where(k => k.Kundennummer == kundennummer).OrderBy(k => k.ErstelltAm).ToList();

    public LicenseKeyPairEntry? Schluesselpaar(Guid customerGroupId) =>
        Schluesselpaare.FirstOrDefault(s => s.CustomerGroupId == customerGroupId);
}

/// <summary>Der gesamte Inhalt des Tresor-Eintrags.</summary>
internal sealed class KundenDaten
{
    public const int AktuelleVersion = 2;

    /// <summary>Schema 1 kannte keine Kundenwurzeln; sie entstehen beim nächsten Build des jeweiligen Kunden.</summary>
    private const int VersionOhneVertrauen = 1;

    public const int ErsteKundennummer = 10001;

    /// <summary>Schema-Version, für spätere Migrationen.</summary>
    public int Version { get; set; } = AktuelleVersion;
    public long Revision { get; set; }

    /// <summary>Bei jedem Speichern neu: erkennt auch zwei Rechner, die dieselbe Revision schreiben.</summary>
    public Guid SchreibId { get; set; }
    public KundenBereich Produktiv { get; set; } = new() { NaechsteKundennummer = ErsteKundennummer };
    public KundenBereich Test { get; set; } = new();

    public KundenBereich Bereich(bool istTest) => istTest ? Test : Produktiv;

    /// <summary>Testnummern werden als T0001 angezeigt, intern sind sie reine Zahlen.</summary>
    public static string NummerAnzeigen(int kundennummer, bool istTest) =>
        istTest ? $"T{kundennummer:D4}" : kundennummer.ToString();

    /// <summary>
    /// Liefert zu einem bekannten Kunden immer denselben Kundenkreis und dieselben Schlüssel: Ein neuer Kreis oder
    /// Lizenzschlüssel würde ausgegebene Lizenzen entwerten, eine neue Kundenwurzel alle installierten Geräte aussperren.
    /// </summary>
    /// <param name="bekannterKreis">Der Kundenkreis, den die Person ausgewählt hat; null bei einem neuen Kunden.</param>
    public Kundenkreis KundenkreisSichern(bool istTest, int kundennummer, string kundenname, Guid? bekannterKreis, DateTime jetzt)
    {
        var bereich = Bereich(istTest);
        var kandidaten = bereich.KundenMitNummer(kundennummer);
        var kunde = kandidaten.FirstOrDefault(k => bekannterKreis is null || k.CustomerGroupId == bekannterKreis);
        if (bekannterKreis is not null && kunde is null)
        {
            throw new TresorException("Der ausgewählte Kunde ist nicht mehr im Tresor. Bitte „Neu laden“ und noch einmal versuchen.");
        }
        // Ein anderer Rechner war mit derselben Nummer schneller; dessen Kundenkreis darf nicht in diesen Installer.
        if (bekannterKreis is null && kunde is not null && kunde.Kundenname != kundenname)
        {
            throw new TresorException(
                $"Die Kundennummer {NummerAnzeigen(kundennummer, istTest)} wurde inzwischen an „{kunde.Kundenname}“ vergeben. Bitte eine andere Nummer wählen.");
        }

        var kundeNeu = kunde is null;
        if (kunde is null)
        {
            kunde = new CustomerRegistryEntry(kundennummer, Guid.NewGuid(), kundenname, jetzt, Kontakt: null);
            bereich.Kunden.Add(kunde);
        }

        var paar = bereich.Schluesselpaar(kunde.CustomerGroupId);
        var schluesselNeu = paar is null;
        if (paar is null)
        {
            var (privat, oeffentlichHex) = Licensing.LicenseFileSigner.GenerateKeyPair();
            paar = new LicenseKeyPairEntry(kunde.CustomerGroupId, Convert.ToBase64String(privat), oeffentlichHex, jetzt);
            bereich.Schluesselpaare.Add(paar);
        }

        var vertrauen = bereich.Vertrauen.FirstOrDefault(v => v.CustomerGroupId == kunde.CustomerGroupId);
        var vertrauenNeu = vertrauen is null;
        if (vertrauen is null)
        {
            vertrauen = Kundenvertrauen.Erzeugen(kunde.CustomerGroupId, jetzt);
            bereich.Vertrauen.Add(vertrauen);
        }

        return new Kundenkreis(
            kunde.CustomerGroupId, paar.PublicKeyHex, kunde.Kundenname, kundeNeu, schluesselNeu, vertrauen.FuerInstaller(), vertrauenNeu);
    }

    /// <summary>Darf nach einem Speicherkonflikt erneut laufen, ohne doppelte Einträge zu erzeugen.</summary>
    public void LizenzEintragen(bool istTest, LicenseRegistryEntry lizenz)
    {
        var lizenzen = Bereich(istTest).Lizenzen;
        if (lizenzen.All(l => l.LizenzId != lizenz.LizenzId))
        {
            lizenzen.Add(lizenz);
        }
    }

    /// <inheritdoc cref="LizenzEintragen"/>
    /// <exception cref="TresorException">Die eingebauten Schlüssel stehen nicht mehr im Tresor, z. B. nach einer Rücksicherung.</exception>
    public void BuildEintragen(bool istTest, Kundenkreis kreis, string version, DateTime datum)
    {
        var bereich = Bereich(istTest);
        var customerGroupId = kreis.CustomerGroupId;
        var wurzel = Convert.ToBase64String(kreis.Beitritt.Kundenwurzel);
        if (bereich.Schluesselpaar(customerGroupId)?.PublicKeyHex != kreis.PublicKeyHex
            || !bereich.Vertrauen.Any(v => v.CustomerGroupId == customerGroupId && v.Wurzel.Zertifikat == wurzel))
        {
            throw new TresorException(
                "Die Schlüssel dieses Kunden im Tresor wurden während des Bauens geändert. Bitte die Kundendaten neu laden und den Installer noch einmal erstellen.");
        }
        if (bereich.Builds.Any(b => b.CustomerGroupId == customerGroupId && b.Datum == datum))
        {
            return;
        }
        // ANNAHME: „Lizenz-ID“ meint die beim Bauen neueste Lizenz; der Installer selbst enthält keine.
        var lizenz = bereich.Lizenzen.Where(l => l.CustomerGroupId == customerGroupId).MaxBy(l => l.ErstelltAm);
        bereich.Builds.Add(new InstallerBuild(customerGroupId, version, datum, lizenz?.LizenzId));
    }

    public string AlsJson() => JsonSerializer.Serialize(this);

    public KundenDaten Kopie() => AusJson(AlsJson());

    /// <exception cref="TresorException">Beschädigt oder von einer neueren InstallCreator-Version geschrieben.</exception>
    public static KundenDaten AusJson(string json)
    {
        KundenDaten? daten;
        try
        {
            daten = JsonSerializer.Deserialize<KundenDaten>(json);
        }
        catch (JsonException)
        {
            // Ohne InnerException: Nichts aus dem Tresorinhalt darf über einen Stacktrace ins Crash-Log gelangen.
            daten = null;
        }

        if (daten is { Version: > AktuelleVersion })
        {
            throw new TresorException(
                $"Die Kundendaten im Tresor haben das neuere Format {daten.Version}. Bitte den InstallCreator auf diesem Rechner aktualisieren.");
        }
        if (daten is { Version: VersionOhneVertrauen })
        {
            daten.Version = AktuelleVersion;
        }
        if (daten is not { Version: AktuelleVersion, Produktiv: { } p, Test: { } t } || !Vollstaendig(p) || !Vollstaendig(t))
        {
            throw Beschaedigt();
        }
        return daten;
    }

    public static TresorException Beschaedigt() => new(
        "Der Eintrag mit den Kundendaten oder sein Anhang ist unvollständig oder beschädigt. Es wurde nichts verändert. Bitte Vaultwarden (Datenbank und Anhänge) aus einer Sicherung wiederherstellen.");

    private static bool Vollstaendig(KundenBereich b) =>
        b is { Kunden: not null, Lizenzen: not null, Schluesselpaare: not null, Builds: not null, Vertrauen: not null }
        && b.Vertrauen.All(v => v is { Wurzel: not null, BeitrittUser: not null, BeitrittAdmin: not null });
}
