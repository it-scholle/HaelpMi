using System.Buffers.Binary;

namespace HaelpMi.Core.UpdateDistribution;

/// <summary>Anfragen und Antworten auf Port 51506 zwischen PCs. Die Zahlen sind Teil des Formats und werden nie neu vergeben.</summary>
public enum PeerFrame : ushort
{
    GetApproval = 1,
    GetManifest = 2,
    GetPackage = 3,
    Freshness = 4,
    GetTrustList = 5,
    GetReports = 6,
    PostReport = 7,

    /// <summary>Der Admin-Ausweis des befragten PCs; ältere Versionen kennen die Anfrage nicht und schließen die Verbindung.</summary>
    GetAdminPass = 8,

    Ok = 100,
    Rejected = 101,
    Chunk = 110,
    End = 111,
}

/// <summary>Grobe Ablehnungsart; den Grund im Einzelnen kennt nur das Protokoll des Admin-PCs.</summary>
public enum PeerRejection : byte
{
    Invalid = 1,
    Busy = 2,
    NotFound = 3,
    NotServing = 4,
    Refused = 5,
}

/// <summary>
/// Rahmen wie auf der Pipe zum Dienst: Art (2 Byte), Länge (4 Byte), Inhalt, Big Endian. Die Länge wird geprüft, bevor Speicher
/// reserviert wird. Jede Anfrage beginnt mit Kundengruppe und Geräte-ID des Anfragenden (je 16 Byte); jede andere Kundengruppe
/// bleibt ohne Antwort.
/// </summary>
public static class PeerWire
{
    public const int HeaderLength = 6;
    public const int MaxFrame = 1024 * 1024;
    public const int ChunkSize = 64 * 1024;

    public static async Task WriteAsync(Stream stream, PeerFrame type, ReadOnlyMemory<byte> payload, CancellationToken ct)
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

    /// <returns><c>null</c>, wenn die Gegenstelle vor dem ersten Byte geschlossen hat.</returns>
    /// <exception cref="InvalidDataException">Unbekannte Art, zu große Länge oder abgeschnittener Rahmen.</exception>
    public static async Task<(PeerFrame Type, byte[] Payload)?> ReadAsync(Stream stream, int maxPayload, CancellationToken ct)
    {
        var header = new byte[HeaderLength];
        var read = await ReadFullAsync(stream, header, ct);
        if (read == 0)
        {
            return null;
        }

        if (read < HeaderLength)
        {
            throw new InvalidDataException("Abgeschnittener Rahmenkopf.");
        }

        var type = (PeerFrame)BinaryPrimitives.ReadUInt16BigEndian(header);
        if (!Enum.IsDefined(type))
        {
            throw new InvalidDataException("Unbekannte Rahmenart.");
        }

        var length = BinaryPrimitives.ReadUInt32BigEndian(header.AsSpan(2));
        if (length > (uint)Math.Min(maxPayload, MaxFrame))
        {
            throw new InvalidDataException("Rahmen zu groß.");
        }

        var payload = new byte[length];
        if (await ReadFullAsync(stream, payload, ct) < payload.Length)
        {
            throw new InvalidDataException("Abgeschnittener Rahmen.");
        }

        return (type, payload);
    }

    public static byte[] Request(Guid group, Guid requester, params ReadOnlyMemory<byte>[] args) =>
        UpdateService.Protocol.Join([group.ToByteArray(bigEndian: true), requester.ToByteArray(bigEndian: true), .. args]);

    /// <returns><c>null</c>, wenn die Zahl der Felder nicht stimmt.</returns>
    public static (Guid Group, Guid Requester, byte[][] Args)? ParseRequest(byte[] payload, int argCount)
    {
        var fields = UpdateService.Protocol.Split(payload, 2 + argCount);
        return fields is not null && fields[0].Length == 16 && fields[1].Length == 16
            ? (new Guid(fields[0], bigEndian: true), new Guid(fields[1], bigEndian: true), fields[2..])
            : null;
    }

    /// <summary>Hängt Stücke mit je 4 Byte Länge aneinander (Liste ohne feste Zahl).</summary>
    public static byte[] PackList(IEnumerable<byte[]> items)
    {
        using var result = new MemoryStream();
        Span<byte> length = stackalloc byte[4];
        foreach (var item in items)
        {
            BinaryPrimitives.WriteUInt32BigEndian(length, (uint)item.Length);
            result.Write(length);
            result.Write(item);
        }

        return result.ToArray();
    }

    /// <returns><c>null</c>, wenn die Liste abgeschnitten ist.</returns>
    public static List<byte[]>? UnpackList(ReadOnlySpan<byte> bytes)
    {
        var items = new List<byte[]>();
        while (bytes.Length > 0)
        {
            if (bytes.Length < 4)
            {
                return null;
            }

            var length = BinaryPrimitives.ReadUInt32BigEndian(bytes);
            bytes = bytes[4..];
            if (length > (uint)bytes.Length)
            {
                return null;
            }

            items.Add(bytes[..(int)length].ToArray());
            bytes = bytes[(int)length..];
        }

        return items;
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
