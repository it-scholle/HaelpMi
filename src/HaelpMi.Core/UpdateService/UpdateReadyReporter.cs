namespace HaelpMi.Core.UpdateService;

/// <summary>
/// Meldet dem Update-Dienst nach einem Update, dass dieser Agent läuft und seine eigenen Prüfungen bestanden hat. Der Einmalwert
/// kommt vom Helfer, der den Agent gestartet hat, als Umgebungsvariable; ohne ihn (normaler Start) geschieht nichts.
/// </summary>
public static class UpdateReadyReporter
{
    /// <summary>Der Dienst kann beim Start des Agents noch hochfahren; deshalb ein paar Wiederholungen.</summary>
    private const int Attempts = 10;

    private static readonly TimeSpan Delay = TimeSpan.FromSeconds(3);

    /// <param name="selfTest">Läuft erst, wenn ein Einmalwert da ist, und liefert den Befund dieses Agents.</param>
    /// <returns><c>true</c>, wenn der Dienst die Meldung angenommen hat; <c>null</c>, wenn es nichts zu melden gab.</returns>
    public static async Task<bool?> RunAsync(Func<AgentSelfTestReport> selfTest, UpdateServiceClient client, CancellationToken ct = default)
    {
        var token = Environment.GetEnvironmentVariable(Windows.UpdateEnvironmentVariables.ReadyToken);
        if (string.IsNullOrEmpty(token))
        {
            return null;
        }

        // Der Wert soll nicht an Kindprozesse (Dashboard, Hinweisprogramm) vererbt werden.
        Environment.SetEnvironmentVariable(Windows.UpdateEnvironmentVariables.ReadyToken, null);

        var report = selfTest();
        for (var attempt = 1; attempt <= Attempts; attempt++)
        {
            try
            {
                var reply = await client.ReportReadyAsync(token, report, ct);
                if (reply.Ok)
                {
                    return true;
                }

                if (reply.Rejection != RejectionKind.NotReady)
                {
                    return false;
                }
            }
            catch (Exception ex) when (ex is IOException or TimeoutException or UnauthorizedAccessException)
            {
                // Der Dienst läuft noch nicht oder ist beschäftigt.
            }

            await Task.Delay(Delay, ct);
        }

        return false;
    }
}
