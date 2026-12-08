using System.Security.Cryptography;
using System.Text;

namespace HaelpMi.Core.UpdateDistribution;

public enum WaveDecision
{
    /// <summary>Dieser PC ist dran.</summary>
    Go,

    /// <summary>Andere sind zuerst dran oder müssen erst Erfolg melden.</summary>
    Wait,

    /// <summary>Drei Geräte sind gescheitert: nichts wird mehr ausgeliefert.</summary>
    Halted,

    /// <summary>Dieser PC hat die Version schon oder ist an ihr gescheitert.</summary>
    Done,
}

/// <summary>
/// Entscheidet, wann dieser PC mit dem Update an der Reihe ist. Jeder PC rechnet das selbst und kommt bei gleichen Meldungen zum
/// gleichen Ergebnis:
/// <list type="bullet">
/// <item>Die erste Welle ist genau ein Gerät; die Breite danach entspricht der Zahl bestätigter, schon aktualisierter Geräte.</item>
/// <item>Es zählen nur im Geräteverzeichnis bestätigte Geräte und nur solche, die sich seit der Freigabe gemeldet haben
/// (ausgeschaltete PCs halten niemanden auf).</item>
/// <item>Die Reihenfolge ergibt sich aus einem Hash über Freigabe und Geräte-ID, nie aus Meldungen anderer.</item>
/// <item>Nach <see cref="MaxFailedDevices"/> gescheiterten Geräten wird angehalten.</item>
/// </list>
/// Ein nicht bestätigter PC aktualisiert sich erst nach dem ersten Erfolg und wenn die bestätigten PCs dran waren; er zählt nie mit.
/// </summary>
public static class WavePolicy
{
    public const int MaxFailedDevices = 3;

    /// <param name="self">Dieser PC.</param>
    /// <param name="selfConfirmed">Dieser PC steht im Geräteverzeichnis.</param>
    /// <param name="activeConfirmed">Bestätigte PCs, die sich seit der Freigabe gemeldet haben (ohne diesen PC).</param>
    /// <param name="reports">Alle bekannten Meldungen; ausgewertet werden die zur Zielversion.</param>
    /// <param name="approvalEpoch">Epoche und Nummer der geltenden Freigabe.</param>
    /// <param name="approvalSha256">Inhalts-Hash der Freigabe; mischt die Reihenfolge je Freigabe neu.</param>
    public static WaveDecision Decide(
        Guid self, bool selfConfirmed, IReadOnlyCollection<Guid> activeConfirmed, IReadOnlyList<CountedReport> reports, string version, string approvalSha256, long approvalEpoch = 0, long approvalNumber = 0)
    {
        var forVersion = reports.Where(r => r.Confirmed && r.Report.Version == version && CountsFor(r.Report, approvalEpoch, approvalNumber)).ToList();
        var failed = forVersion.Where(r => !r.Report.Success).Select(r => r.Report.DeviceId).ToHashSet();
        if (failed.Count >= MaxFailedDevices)
        {
            return WaveDecision.Halted;
        }

        var succeeded = forVersion.Where(r => r.Report.Success).Select(r => r.Report.DeviceId).ToHashSet();
        if (reports.Any(r => r.Report.DeviceId == self && r.Report.Version == version))
        {
            return WaveDecision.Done;
        }

        var pending = activeConfirmed
            .Where(id => id != self && !succeeded.Contains(id) && !failed.Contains(id))
            .Append(self)
            .Distinct()
            .OrderBy(id => Rank(approvalSha256, id), StringComparer.Ordinal)
            .ToList();

        if (!selfConfirmed && succeeded.Count == 0)
        {
            return WaveDecision.Wait;
        }

        var position = selfConfirmed
            ? pending.IndexOf(self)
            : pending.Count(id => id != self);
        var width = Math.Max(1, succeeded.Count);
        return position < width ? WaveDecision.Go : WaveDecision.Wait;
    }

    /// <summary>Fehlschläge unter einer älteren Freigabe zählen nicht für eine neuere; sonst hielte jede Neufreigabe sofort wieder an.</summary>
    internal static bool CountsFor(UpdateReport report, long approvalEpoch, long approvalNumber) =>
        report.Success || (report.ApprovalEpoch, report.ApprovalNumber).CompareTo((approvalEpoch, approvalNumber)) >= 0;

    private static string Rank(string approvalSha256, Guid device) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.ASCII.GetBytes($"{approvalSha256}:{device:D}")));
}
