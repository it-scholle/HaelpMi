using System.Security.Cryptography;
using System.Text;
using HaelpMi.Core.Models;
using HaelpMi.Core.Vertrauen;

namespace HaelpMi.Core.Konfiguration;

/// <summary>
/// Verkettung, Prüfung und Anzeige des Protokolls von Zulassen und Sperren (<see cref="DeviceApprovalLog"/>).
/// Der Schutz vor stillem Ändern besteht aus zwei Schichten: Die Admin-Signatur der Konfiguration verhindert Änderungen durch alle
/// anderen; die Hash-Kette zeigt, wenn ein signierender Admin-PC Einträge entfernt oder verändert hat.
/// </summary>
public static class GeraeteProtokoll
{
    /// <summary>Älteste Einträge fallen weg, ihr Hash bleibt als Anker der Kette. Hält die signierte Konfiguration klein.</summary>
    public const int MaxEintraege = 500;

    private const string Version = "geraeteprotokoll-v1";

    public static string BerechneHash(DeviceApprovalEntry e)
    {
        var text = new StringBuilder();
        foreach (var feld in new[]
        {
            Version, e.Sequence.ToString(System.Globalization.CultureInfo.InvariantCulture), e.AtUtc.UtcDateTime.ToString("O"),
            e.Action.ToString(), e.DeviceId.ToString("D"), e.DeviceName, e.Fingerprint, e.PreviousFingerprint ?? "-",
            e.NewDeviceConfirmed ? "1" : "0", e.ActorDeviceId.ToString("D"), e.ActorDeviceName, e.ActorUser, e.PreviousHash,
        })
        {
            // Mit Länge, damit sich Felder nicht gegeneinander verschieben lassen.
            text.Append(feld.Length).Append(':').Append(feld).Append('\n');
        }

        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString())));
    }

    /// <summary>Hängt einen Eintrag an die Kette an und kürzt auf <see cref="MaxEintraege"/>. Setzt Nummer, Vorgänger-Hash und Hash.</summary>
    public static void Haenge(DeviceApprovalLog protokoll, DeviceApprovalEntry eintrag)
    {
        var letzter = protokoll.Entries.LastOrDefault();
        eintrag.Sequence = (letzter?.Sequence ?? 0) + 1;
        eintrag.PreviousHash = letzter?.Hash ?? protokoll.AnchorHash;
        eintrag.Hash = BerechneHash(eintrag);
        protokoll.Entries.Add(eintrag);

        var ueberschuss = protokoll.Entries.Count - MaxEintraege;
        if (ueberschuss > 0)
        {
            protokoll.AnchorHash = protokoll.Entries[ueberschuss - 1].Hash;
            protokoll.Entries.RemoveRange(0, ueberschuss);
        }
    }

    /// <summary>Ob die Kette in sich stimmt: Nummern lückenlos, Vorgänger passen, jeder Hash gehört zu seinen Feldern.</summary>
    public static bool IstUnversehrt(DeviceApprovalLog protokoll)
    {
        // Gekürzt wird nur auf genau MaxEintraege; ein Anker ohne Kürzung oder eine Kürzung ohne Anker ist keine gültige Kette.
        if (protokoll.Entries.Count > MaxEintraege
            || (protokoll.Entries.Count > 0 && protokoll.Entries[0].Sequence > 1 && (protokoll.Entries.Count != MaxEintraege || protokoll.AnchorHash.Length == 0))
            || (protokoll.Entries.Count > 0 && protokoll.Entries[0].Sequence <= 1 && protokoll.AnchorHash.Length != 0))
        {
            return false;
        }

        var vorher = protokoll.AnchorHash;
        long? nummer = null;
        foreach (var e in protokoll.Entries)
        {
            if (e.PreviousHash != vorher || e.Hash != BerechneHash(e) || (nummer is not null && e.Sequence != nummer + 1))
            {
                return false;
            }

            vorher = e.Hash;
            nummer = e.Sequence;
        }

        return true;
    }

    /// <summary>
    /// Ob <paramref name="neu"/> das Protokoll <paramref name="alt"/> nur fortschreibt: Jeder Eintrag von <paramref name="alt"/>, der in
    /// <paramref name="neu"/> noch im Bereich liegt, ist unverändert vorhanden, und es ist nichts Neueres weggefallen.
    /// </summary>
    public static bool SchreibtFort(DeviceApprovalLog alt, DeviceApprovalLog neu)
    {
        var letzterAlt = alt.Entries.LastOrDefault();
        if (letzterAlt is null)
        {
            return true;
        }

        var letzterNeu = neu.Entries.LastOrDefault();
        if (letzterNeu is null || letzterNeu.Sequence < letzterAlt.Sequence)
        {
            return false;
        }

        var neuNachNummer = neu.Entries.ToDictionary(e => e.Sequence, e => e.Hash);
        var ersteNeu = neu.Entries[0].Sequence;
        return alt.Entries.All(e => e.Sequence < ersteNeu || (neuNachNummer.TryGetValue(e.Sequence, out var hash) && hash == e.Hash));
    }

    /// <summary>Zeilen für die Liste aller Änderungen, neueste zuerst. Fingerabdrücke stehen voll und in 4er-Gruppen.</summary>
    public static IReadOnlyList<GeraeteProtokollZeile> Anzeige(SharedConfig konfiguration) =>
        konfiguration.DeviceApprovalLog.Entries
            .OrderByDescending(e => e.Sequence)
            .Select(e => new GeraeteProtokollZeile(
                e.Sequence, e.AtUtc, e.Action, e.DeviceId, e.DeviceName, Gruppiere(e.Fingerprint),
                e.PreviousFingerprint is null ? null : Gruppiere(e.PreviousFingerprint),
                e.NewDeviceConfirmed, e.ActorDeviceName, e.ActorUser))
            .ToList();

    internal static string Gruppiere(string fingerabdruck) =>
        string.Join(' ', Enumerable.Range(0, (fingerabdruck.Length + 3) / 4).Select(i => fingerabdruck.Substring(i * 4, Math.Min(4, fingerabdruck.Length - i * 4))));
}

/// <summary>Eine Zeile der Anzeige; enthält nur, was <see cref="DeviceApprovalEntry"/> enthält, ohne Hashes.</summary>
public sealed record GeraeteProtokollZeile(
    long Nummer,
    DateTimeOffset ZeitpunktUtc,
    DeviceApprovalAction Aktion,
    Guid GeraeteId,
    string Geraetename,
    string Pruefnummer,
    string? VorherigePruefnummer,
    bool NeuesGeraetBestaetigt,
    string AdminPc,
    string Benutzer);
