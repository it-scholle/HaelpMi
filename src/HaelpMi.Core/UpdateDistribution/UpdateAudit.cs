namespace HaelpMi.Core.UpdateDistribution;

/// <summary>
/// Audit-Ereignisse der Update-Verteilung (Freigabe, Stopp, Sperre, Verteilung angehalten, Installation). Nie Paketinhalt oder
/// Schlüsselmaterial, nur Aktion, Ziel (Version oder Geräte-ID) und Ergebnis.
/// </summary>
public interface IUpdateAudit
{
    void Record(string action, string target, string result);
}

public sealed class NullUpdateAudit : IUpdateAudit
{
    public static readonly NullUpdateAudit Instance = new();

    public void Record(string action, string target, string result)
    {
    }
}

public sealed class DelegateUpdateAudit(Action<string> write) : IUpdateAudit
{
    public void Record(string action, string target, string result) => write($"{action} target={target} result={result}");
}
