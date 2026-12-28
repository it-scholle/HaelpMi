using System.Buffers.Binary;

namespace HaelpMi.Core.UpdateService;

/// <summary>Die vier Befehle des Dienstes und seine Antworten. Die Zahlen sind Teil des Formats und werden nie neu vergeben.</summary>
public enum FrameType : ushort
{
    // Befehle des Agents
    Status = 1,
    Install = 2,
    TrustList = 3,
    AgentReady = 4,

    // Teile des Installationsgesprächs
    PackageChunk = 10,
    PackageEnd = 11,
    FreshnessResponse = 12,

    /// <summary>Antwort des Agents auf <see cref="AlarmQuery"/>: ein Byte, 0 = kein Alarm, 1 = Alarm oder Sperrzeit.</summary>
    AlarmAnswer = 13,

    // Antworten des Dienstes
    Ok = 100,
    Rejected = 101,
    Challenge = 102,
    StatusReply = 103,

    /// <summary>Frage des Dienstes unmittelbar vor dem Beenden des Agents: Läuft ein Alarm?</summary>
    AlarmQuery = 104,
}

/// <summary>Grobe Ablehnungsart. Der Grund im Einzelnen steht nur im Protokoll des Dienstes, nie in der Antwort.</summary>
public enum RejectionKind : byte
{
    Invalid = 1,
    Busy = 2,
    TooOften = 3,
    NotReady = 4,
    Failed = 5,

    /// <summary>Es läuft ein Alarm oder die Sperrzeit nach einem Alarm; der Agent versucht es später erneut.</summary>
    AlarmActive = 6,
}

public sealed class ProtocolException(string message) : IOException(message);

/// <summary>
/// Rahmenformat auf der Named Pipe: Art (2 Byte), Länge (4 Byte), Inhalt, jeweils Big Endian. Die Länge wird geprüft,
/// bevor Speicher reserviert wird. Der Dienst nimmt nie Pfade, Argumente oder Versionsnummern an, nur Daten.
/// </summary>
public static class Protocol
{
    public const int HeaderLength = 6;

    /// <summary>Größter Rahmen. Pakete reisen in Teilen dieser Größe, nicht als ein Rahmen.</summary>
    public const int MaxFrame = 128 * 1024;

    public const int ChunkSize = 64 * 1024;

    public static async Task WriteAsync(Stream stream, FrameType type, ReadOnlyMemory<byte> payload, CancellationToken ct)
    {
        if (payload.Length > MaxFrame)
        {
            throw new ArgumentException("Der Rahmen ist zu groß.", nameof(payload));
        }

        var header = new byte[HeaderLength];
        BinaryPrimitives.WriteUInt16BigEndian(header, (ushort)type);
        BinaryPrimitives.WriteUInt32BigEndian(header.AsSpan(2), (uint)payload.Length);
        await stream.WriteAsync(header, ct);
        await stream.WriteAsync(payload, ct);
        await stream.FlushAsync(ct);
    }

    /// <returns><c>null</c>, wenn die Gegenstelle die Verbindung vor dem ersten Byte geschlossen hat.</returns>
    /// <exception cref="ProtocolException">Unbekannte Art, zu große Länge oder abgeschnittener Rahmen.</exception>
    public static async Task<(FrameType Type, byte[] Payload)?> ReadAsync(Stream stream, int maxPayload, CancellationToken ct)
    {
        var header = new byte[HeaderLength];
        var read = await ReadFullAsync(stream, header, ct);
        if (read == 0)
        {
            return null;
        }

        if (read < HeaderLength)
        {
            throw new ProtocolException("Abgeschnittener Rahmenkopf.");
        }

        var type = (FrameType)BinaryPrimitives.ReadUInt16BigEndian(header);
        if (!Enum.IsDefined(type))
        {
            throw new ProtocolException("Unbekannte Rahmenart.");
        }

        var length = BinaryPrimitives.ReadUInt32BigEndian(header.AsSpan(2));
        if (length > (uint)Math.Min(maxPayload, MaxFrame))
        {
            throw new ProtocolException("Rahmen zu groß.");
        }

        var payload = new byte[length];
        if (await ReadFullAsync(stream, payload, ct) < payload.Length)
        {
            throw new ProtocolException("Abgeschnittener Rahmen.");
        }

        return (type, payload);
    }

    /// <summary>Hängt Felder mit je 4 Byte Länge aneinander.</summary>
    public static byte[] Join(params ReadOnlyMemory<byte>[] fields)
    {
        using var result = new MemoryStream();
        Span<byte> length = stackalloc byte[4];
        foreach (var field in fields)
        {
            BinaryPrimitives.WriteUInt32BigEndian(length, (uint)field.Length);
            result.Write(length);
            result.Write(field.Span);
        }

        return result.ToArray();
    }

    /// <returns><c>null</c>, wenn die Zahl der Felder nicht stimmt oder ein Feld über das Ende hinausreicht.</returns>
    public static byte[][]? Split(ReadOnlySpan<byte> bytes, int expectedFields)
    {
        var fields = new List<byte[]>();
        while (bytes.Length > 0)
        {
            if (bytes.Length < 4 || fields.Count >= expectedFields)
            {
                return null;
            }

            var length = BinaryPrimitives.ReadUInt32BigEndian(bytes);
            bytes = bytes[4..];
            if (length > (uint)bytes.Length)
            {
                return null;
            }

            fields.Add(bytes[..(int)length].ToArray());
            bytes = bytes[(int)length..];
        }

        return fields.Count == expectedFields ? [.. fields] : null;
    }

    private static async Task<int> ReadFullAsync(Stream stream, byte[] buffer, CancellationToken ct)
    {
        var total = 0;
        while (total < buffer.Length)
        {
            var read = await stream.ReadAsync(buffer.AsMemory(total), ct);
            if (read == 0)
            {
                break;
            }

            total += read;
        }

        return total;
    }
}
