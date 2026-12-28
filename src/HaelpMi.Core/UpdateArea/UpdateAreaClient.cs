using HaelpMi.Core.Ipc;

namespace HaelpMi.Core.UpdateArea;

/// <summary>Der Weg vom Dashboard (Config) zum Agent für den Bereich „Updates“; Config selbst fasst weder Schlüssel noch Netz an.</summary>
public sealed class UpdateAreaClient(IpcClient ipc)
{
    /// <summary>Längere Frist als bei anderen Befehlen: Prüfen und Einlesen großer Dateien und das Einspielen dauern.</summary>
    public static readonly TimeSpan Timeout = TimeSpan.FromMinutes(2);

    // Die Antwort kommt erst, wenn der Dienst übernommen hat (mit Prüfung und Sicherung); eine zu kurze Frist riete mitten im Update zum Neustart.
    public static readonly TimeSpan OwnUpdateTimeout = TimeSpan.FromMinutes(10);

    /// <returns><c>null</c>, wenn der Agent nicht erreichbar ist oder die Antwort unbrauchbar war.</returns>
    public async Task<UpdateAreaReply?> SendAsync(UpdateAreaRequest request, CancellationToken ct = default)
    {
        var response = await ipc.SendAsync(
            new IpcRequest(IpcCommandType.UpdateArea, UpdateAreaJson.Serialize(request)),
            request.Action == UpdateAreaAction.ApproveThisPc ? OwnUpdateTimeout : Timeout, ct).ConfigureAwait(false);
        if (!response.Success || response.Payload is null)
        {
            return null;
        }

        try
        {
            return UpdateAreaJson.Deserialize<UpdateAreaReply>(response.Payload);
        }
        catch (System.Text.Json.JsonException)
        {
            return null;
        }
    }
}
