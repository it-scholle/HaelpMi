namespace HaelpMi.Core.UpdateDistribution;

/// <summary>Hält die Verteilung an, sobald die Schwelle aus <see cref="WavePolicy.HaltThreshold"/> erreicht ist (3 Geräte oder 10 % der bestätigten PCs).</summary>
public static class WaveHaltEvaluator
{
    /// <returns><c>true</c>, wenn die Verteilung angehalten ist (jetzt oder schon vorher).</returns>
    public static bool Evaluate(ApprovalStore approvals, ReportBook reports, WaveHalt halt)
    {
        if (approvals.Current() is not { } current)
        {
            return false;
        }

        if (halt.IsHalted(current.Approval))
        {
            return true;
        }

        var newest = current.Approval.Packages.Select(p => p.Version).Order(VersionComparer.Instance).LastOrDefault();
        if (newest is null)
        {
            return false;
        }

        var failed = reports.Reports().Count(r => r.Confirmed && !r.Report.Success && r.Report.Version == newest
            && WavePolicy.CountsFor(r.Report, current.Approval.Epoch, current.Approval.Number));
        if (failed < WavePolicy.HaltThreshold(reports.ConfirmedDevices))
        {
            return false;
        }

        halt.Halt(current.Approval, newest, failed);
        return true;
    }
}

/// <summary>Sortiert <c>HAUPT.NEBEN.FIX</c> numerisch; Eingaben sind bereits als Version geprüft.</summary>
internal sealed class VersionComparer : IComparer<string>
{
    public static readonly VersionComparer Instance = new();

    public int Compare(string? x, string? y) => Parts(x).CompareTo(Parts(y));

    private static (int, int, int) Parts(string? version)
    {
        var p = (version ?? "0.0.0").Split('.').Select(s => int.TryParse(s, out var n) ? n : 0).ToArray();
        return (p.ElementAtOrDefault(0), p.ElementAtOrDefault(1), p.ElementAtOrDefault(2));
    }
}
