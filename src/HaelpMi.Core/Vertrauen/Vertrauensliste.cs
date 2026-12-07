using System.Collections.Frozen;
using System.Text.Json;
using System.Text.Json.Serialization;
using HaelpMi.Core.Models;

namespace HaelpMi.Core.Vertrauen;

/// <summary>
/// Von der Kundenwurzel signierte Liste der Sperren mit Epoche und eigener, nur steigender Nummer.
/// Entsteht nur über <see cref="Pruefe"/>, also nie aus ungeprüften Daten.
/// </summary>
public sealed class Vertrauensliste
{
    private static readonly JsonSerializerOptions Lesart = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        AllowDuplicateProperties = false,
        RespectNullableAnnotations = true,
    };

    private readonly byte[] _inhalt;
    private readonly FrozenSet<Fingerabdruck> _gesperrteAusweise;
    private readonly FrozenSet<Fingerabdruck> _gesperrteBeitrittsschluessel;
    private readonly FrozenSet<Fingerabdruck> _gueltigeAdminAusweise;

    private Vertrauensliste(
        Vertrauensanker anker,
        byte[] inhalt,
        Daten daten,
        FrozenSet<Fingerabdruck> gesperrteAusweise,
        FrozenSet<Fingerabdruck> gesperrteBeitrittsschluessel,
        FrozenSet<Fingerabdruck> gueltigeAdminAusweise)
    {
        Anker = anker;
        Nummer = daten.Nummer;
        Epoche = daten.Epoche;
        _inhalt = inhalt;
        _gesperrteAusweise = gesperrteAusweise;
        _gesperrteBeitrittsschluessel = gesperrteBeitrittsschluessel;
        _gueltigeAdminAusweise = gueltigeAdminAusweise;
    }

    public Vertrauensanker Anker { get; }

    public long Nummer { get; }

    public long Epoche { get; }

    /// <summary>Prüft eine empfangene oder gespeicherte Liste.</summary>
    /// <param name="bekannt">
    /// Höchste bisher angenommene Liste. <c>null</c> nur, wenn dieses Gerät noch keine kennt; sonst ließe sich eine alte
    /// Liste ohne die neuesten Sperren einspielen.
    /// </param>
    /// <returns>Die geltende Liste; bei erneutem Empfang derselben Liste <paramref name="bekannt"/> selbst.</returns>
    public static Pruefergebnis<Vertrauensliste> Pruefe(ReadOnlyMemory<byte> bytes, Vertrauensanker anker, Vertrauensliste? bekannt)
    {
        if (bekannt is not null && !bekannt.Anker.IstGleich(anker))
        {
            throw new ArgumentException("Die bekannte Liste gehört zu einem anderen Vertrauensanker.", nameof(bekannt));
        }

        var (umschlag, grund) = UmschlagPruefer.LeseRahmen(bytes, UmschlagArt.Vertrauensliste, anker.Kundengruppe);
        if (umschlag is null)
        {
            return grund;
        }

        if (umschlag.Ausweis is not null)
        {
            return Ablehnungsgrund.FalscheRolle;
        }

        if (!anker.Schluessel.Prueft(umschlag.SignierteBytes.Span, umschlag.Signatur.Span))
        {
            return Ablehnungsgrund.SignaturUngueltig;
        }

        var gelesen = LeseInhalt(umschlag.Inhalt.ToArray(), anker);
        return gelesen.Gueltig && bekannt is not null ? Vergleiche(gelesen.Wert, bekannt) : gelesen;
    }

    /// <returns><c>null</c>, wenn der Ausweis gilt.</returns>
    internal Ablehnungsgrund? PruefeSperre(GepruefterAusweis ausweis, Geraeteverzeichnis? verzeichnis)
    {
        if (!ausweis.Anker.IstGleich(Anker))
        {
            throw new ArgumentException("Ausweis und Liste gehören zu verschiedenen Vertrauensankern.", nameof(ausweis));
        }

        if (_gesperrteAusweise.Contains(ausweis.Fingerabdruck))
        {
            return Ablehnungsgrund.AusweisGesperrt;
        }

        var ausstellerGesperrt = _gesperrteBeitrittsschluessel.Contains(ausweis.Aussteller);
        if (ausweis.Rolle == Role.Admin)
        {
            // Nur die Kundenwurzel entscheidet, wer Admin bleibt; ein Verzeichnis könnte der Gesperrte selbst signieren.
            return ausstellerGesperrt && !_gueltigeAdminAusweise.Contains(ausweis.Fingerabdruck)
                ? Ablehnungsgrund.AusstellerGesperrt
                : null;
        }

        if (verzeichnis?.Suche(ausweis.GeraeteId) is { } bekannt && bekannt != ausweis.Fingerabdruck)
        {
            return Ablehnungsgrund.AndererSchluesselImVerzeichnis;
        }

        return ausstellerGesperrt && !IstBestaetigt(ausweis, verzeichnis) ? Ablehnungsgrund.AusstellerGesperrt : null;
    }

    internal bool IstBestaetigt(GepruefterAusweis ausweis, Geraeteverzeichnis? verzeichnis) =>
        ausweis.Rolle == Role.User
        && verzeichnis is not null
        && verzeichnis.Suche(ausweis.GeraeteId) == ausweis.Fingerabdruck
        && verzeichnis.DarfBestaetigen(this);

    private static Pruefergebnis<Vertrauensliste> Vergleiche(Vertrauensliste neu, Vertrauensliste bekannt)
    {
        if (neu.Nummer < bekannt.Nummer)
        {
            return Ablehnungsgrund.Veraltet;
        }

        if (neu.Nummer == bekannt.Nummer)
        {
            return neu._inhalt.AsSpan().SequenceEqual(bekannt._inhalt) ? bekannt : Ablehnungsgrund.Widerspruch;
        }

        return neu.Epoche < bekannt.Epoche ? Ablehnungsgrund.EpocheVeraltet : neu;
    }

    private static Pruefergebnis<Vertrauensliste> LeseInhalt(byte[] inhalt, Vertrauensanker anker)
    {
        Daten? daten;
        try
        {
            daten = JsonSerializer.Deserialize<Daten>(inhalt, Lesart);
        }
        catch (JsonException)
        {
            return Ablehnungsgrund.InhaltUngueltig;
        }

        if (daten is null || daten.Nummer < 1 || daten.Epoche < 1
            || LeseFingerabdruecke(daten.GesperrteAusweise) is not { } ausweise
            || LeseFingerabdruecke(daten.GesperrteBeitrittsschluessel) is not { } beitritt
            || LeseFingerabdruecke(daten.GueltigeAdminAusweise) is not { } admins)
        {
            return Ablehnungsgrund.InhaltUngueltig;
        }

        return daten.Pflicht.Count > 0
            ? Ablehnungsgrund.UnbekanntePflichtangabe
            : new Vertrauensliste(anker, inhalt, daten, ausweise, beitritt, admins);
    }

    private static FrozenSet<Fingerabdruck>? LeseFingerabdruecke(List<string> texte)
    {
        var ergebnis = new HashSet<Fingerabdruck>();
        foreach (var text in texte)
        {
            if (!Fingerabdruck.TryParse(text, out var fingerabdruck))
            {
                return null;
            }

            ergebnis.Add(fingerabdruck);
        }

        return ergebnis.ToFrozenSet();
    }

    private sealed class Daten
    {
        [JsonRequired]
        public long Nummer { get; init; }

        [JsonRequired]
        public long Epoche { get; init; }

        [JsonRequired]
        public List<string> GesperrteAusweise { get; init; } = [];

        [JsonRequired]
        public List<string> GesperrteBeitrittsschluessel { get; init; } = [];

        [JsonRequired]
        public List<string> GueltigeAdminAusweise { get; init; } = [];

        /// <summary>
        /// Namen späterer Angaben, ohne die die Liste nicht richtig zu verstehen ist. Diese Version kennt keine und lehnt
        /// deshalb jede ab; andere unbekannte Angaben werden ignoriert, damit die Liste erweiterbar bleibt.
        /// </summary>
        public List<string> Pflicht { get; init; } = [];
    }
}
