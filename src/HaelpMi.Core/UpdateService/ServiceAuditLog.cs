using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace HaelpMi.Core.UpdateService;

/// <summary>
/// Audit-Protokoll des Update-Dienstes (Installation, Rückweg, abgelehnte Signatur). Nur anhängend, jede Zeile trägt den
/// Hash der vorigen; wer eine Zeile ändert oder entfernt, bricht die Kette. Geschrieben wird nie ein Paketinhalt oder
/// Schlüsselmaterial, nur Versionen, Gründe und Kennungen.
/// </summary>
public sealed class ServiceAuditLog(string path, TimeProvider? clock = null)
{
    private const string GenesisHash = "0000000000000000000000000000000000000000000000000000000000000000";
    private readonly object _lock = new();
    private readonly TimeProvider _clock = clock ?? TimeProvider.System;

    public void Append(string module, string action, string target, string before, string after, string result)
    {
        lock (_lock)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var entry = new Entry(_clock.GetUtcNow(), "System", action, target, before, after, result, module, LastHash());
            File.AppendAllText(path, JsonSerializer.Serialize(new Line(entry, HashOf(entry))) + Environment.NewLine, Encoding.UTF8);
        }
    }

    /// <returns>Die Nummer der ersten fehlerhaften Zeile (ab 1), <c>null</c>, wenn die Kette stimmt.</returns>
    public int? FindFirstBrokenLine()
    {
        if (!File.Exists(path))
        {
            return null;
        }

        var previous = GenesisHash;
        var number = 0;
        foreach (var text in File.ReadLines(path, Encoding.UTF8))
        {
            number++;
            Line? line;
            try
            {
                line = JsonSerializer.Deserialize<Line>(text);
            }
            catch (JsonException)
            {
                return number;
            }

            if (line is null || line.Entry.PreviousHash != previous || line.Hash != HashOf(line.Entry))
            {
                return number;
            }

            previous = line.Hash;
        }

        return null;
    }

    private string LastHash()
    {
        if (!File.Exists(path))
        {
            return GenesisHash;
        }

        var last = File.ReadLines(path, Encoding.UTF8).LastOrDefault(l => l.Length > 0);
        return last is null ? GenesisHash : JsonSerializer.Deserialize<Line>(last)?.Hash ?? GenesisHash;
    }

    private static string HashOf(Entry entry) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(entry))));

    private sealed record Entry(
        DateTimeOffset Time, string Who, string Action, string Target, string Before, string After, string Result, string Module, string PreviousHash);

    private sealed record Line(Entry Entry, string Hash);
}
