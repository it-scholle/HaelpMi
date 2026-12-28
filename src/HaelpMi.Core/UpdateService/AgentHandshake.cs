using System.Security.Cryptography;
using System.Text.Json;
using HaelpMi.Core.Storage;

namespace HaelpMi.Core.UpdateService;

/// <param name="TokenSha256">SHA-256 des Einmalwerts in Hex; der Wert selbst steht nie auf der Platte.</param>
public sealed record ExpectedAgent(int SessionId, string TokenSha256);

/// <summary>Was der Agent über seinen eigenen Selbsttest meldet. Alles muss stimmen.</summary>
public sealed record AgentSelfTestReport(string Version, bool ConfigReadable, bool SigningWorks, bool ListenerBound)
{
    public bool AllGood => ConfigReadable && SigningWorks && ListenerBound;
}

public sealed record ReadyAgent(int ProcessId, int SessionId, string Version);

/// <summary>
/// „Bereit“ zählt nur von dem Prozess, den der Helfer selbst gestartet hat, und nur mit seinem Einmalwert. Sonst könnte ein
/// beliebiges Programm den Rückweg verhindern. Helfer und Dienst sprechen über zwei Dateien im geschützten Ordner,
/// weil der Dienst während des Updates neu gestartet wird.
/// </summary>
public sealed class AgentHandshake(string expectedFile, string readyFile)
{
    private readonly object _lock = new();

    public static string NewToken() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    public static string HashOf(string token) => Convert.ToHexStringLower(SHA256.HashData(Convert.FromBase64String(token)));

    /// <summary>Beginnt eine neue Runde: Erwartete eintragen, bisherige Meldungen verwerfen.</summary>
    public void Expect(IReadOnlyList<ExpectedAgent> agents)
    {
        lock (_lock)
        {
            JsonFileStore.Save(expectedFile, new ExpectedFile { Agents = [.. agents] });
            JsonFileStore.Save(readyFile, new ReadyFile());
        }
    }

    /// <returns><c>true</c>, wenn der Einmalwert zu einem erwarteten Agent passt und der Selbsttest bestanden ist.</returns>
    public bool TryAccept(int clientProcessId, string? token, AgentSelfTestReport report)
    {
        if (token is null || !report.AllGood || !IsBase64(token))
        {
            return false;
        }

        lock (_lock)
        {
            // Der Helfer kennt die Prozess-ID erst nach dem Start; der Einmalwert muss aber schon vorher gelten. Die Prozess-ID
            // wird deshalb hier aus der Verbindung übernommen und vom Helfer gegen die selbst gestarteten Prozesse geprüft.
            var hash = System.Text.Encoding.ASCII.GetBytes(HashOf(token));
            var expected = Load<ExpectedFile>(expectedFile)?.Agents.FirstOrDefault(
                a => CryptographicOperations.FixedTimeEquals(System.Text.Encoding.ASCII.GetBytes(a.TokenSha256), hash));
            if (expected is null)
            {
                return false;
            }

            var ready = Load<ReadyFile>(readyFile) ?? new ReadyFile();
            if (!ready.Agents.Any(a => a.ProcessId == clientProcessId))
            {
                ready.Agents.Add(new ReadyAgent(clientProcessId, expected.SessionId, report.Version));
                JsonFileStore.Save(readyFile, ready);
            }

            return true;
        }
    }

    public IReadOnlyList<ExpectedAgent> Expected() => Load<ExpectedFile>(expectedFile)?.Agents ?? [];

    public IReadOnlyList<ReadyAgent> Ready() => Load<ReadyFile>(readyFile)?.Agents ?? [];

    private static bool IsBase64(string text) => Convert.TryFromBase64String(text, new byte[64], out var written) && written == 32;

    private static T? Load<T>(string path) where T : class
    {
        try
        {
            return JsonFileStore.Load<T>(path);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private sealed class ExpectedFile
    {
        public List<ExpectedAgent> Agents { get; init; } = [];
    }

    private sealed class ReadyFile
    {
        public List<ReadyAgent> Agents { get; init; } = [];
    }
}
