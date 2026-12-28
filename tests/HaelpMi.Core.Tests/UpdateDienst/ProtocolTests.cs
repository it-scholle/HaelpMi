using System.Buffers.Binary;
using HaelpMi.Core.UpdateService;
using Xunit;

namespace HaelpMi.Core.Tests.UpdateDienst;

/// <summary>Rahmenformat der Pipe: Längen werden geprüft, bevor Speicher reserviert wird.</summary>
public sealed class ProtocolTests
{
    [Fact]
    public async Task Rahmen_LaesstSichSchreibenUndLesen()
    {
        var stream = new MemoryStream();
        await Protocol.WriteAsync(stream, FrameType.Install, new byte[] { 1, 2, 3 }, CancellationToken.None);
        stream.Position = 0;

        var frame = await Protocol.ReadAsync(stream, Protocol.MaxFrame, CancellationToken.None);

        Assert.Equal(FrameType.Install, frame!.Value.Type);
        Assert.Equal(new byte[] { 1, 2, 3 }, frame.Value.Payload);
    }

    [Fact]
    public async Task LeererStrom_GibtNullZurueck() =>
        Assert.Null(await Protocol.ReadAsync(new MemoryStream(), Protocol.MaxFrame, CancellationToken.None));

    [Fact]
    public async Task RiesigeLaenge_WirdAbgelehnt_OhneSpeicherZuReservieren()
    {
        var header = new byte[Protocol.HeaderLength];
        BinaryPrimitives.WriteUInt16BigEndian(header, (ushort)FrameType.Install);
        BinaryPrimitives.WriteUInt32BigEndian(header.AsSpan(2), uint.MaxValue);

        await Assert.ThrowsAsync<ProtocolException>(() => Protocol.ReadAsync(new MemoryStream(header), Protocol.MaxFrame, CancellationToken.None));
    }

    [Fact]
    public async Task LaengeUeberDerGrenzeDesBefehls_WirdAbgelehnt()
    {
        var stream = new MemoryStream();
        await Protocol.WriteAsync(stream, FrameType.TrustList, new byte[2000], CancellationToken.None);
        stream.Position = 0;

        await Assert.ThrowsAsync<ProtocolException>(() => Protocol.ReadAsync(stream, 1000, CancellationToken.None));
    }

    [Fact]
    public async Task UnbekannteArt_UndAbgeschnittenerRahmen_WerdenAbgelehnt()
    {
        var unknown = new byte[Protocol.HeaderLength];
        BinaryPrimitives.WriteUInt16BigEndian(unknown, 999);
        await Assert.ThrowsAsync<ProtocolException>(() => Protocol.ReadAsync(new MemoryStream(unknown), Protocol.MaxFrame, CancellationToken.None));

        var stream = new MemoryStream();
        await Protocol.WriteAsync(stream, FrameType.Install, new byte[10], CancellationToken.None);
        var cut = stream.ToArray()[..^3];
        await Assert.ThrowsAsync<ProtocolException>(() => Protocol.ReadAsync(new MemoryStream(cut), Protocol.MaxFrame, CancellationToken.None));
        await Assert.ThrowsAsync<ProtocolException>(() => Protocol.ReadAsync(new MemoryStream(cut[..3]), Protocol.MaxFrame, CancellationToken.None));
    }

    [Fact]
    public async Task ZuGrosserRahmen_LaesstSichNichtSchreiben() =>
        await Assert.ThrowsAsync<ArgumentException>(() => Protocol.WriteAsync(new MemoryStream(), FrameType.Install, new byte[Protocol.MaxFrame + 1], CancellationToken.None));

    [Fact]
    public void Felder_JoinUndSplit_ErgebenDieselbenBytes()
    {
        var joined = Protocol.Join(new byte[] { 1, 2 }, ReadOnlyMemory<byte>.Empty, new byte[] { 3 });

        var fields = Protocol.Split(joined, 3);

        Assert.Equal([[1, 2], [], [3]], fields);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    public void Split_FalscheAnzahl_GibtNullZurueck(int expected) =>
        Assert.Null(Protocol.Split(Protocol.Join(new byte[] { 1 }, new byte[] { 2 }, new byte[] { 3 }), expected));

    [Fact]
    public void Split_FeldLaengerAlsDieDaten_UndAbgeschnittenerKopf_GebenNullZurueck()
    {
        Assert.Null(Protocol.Split(new byte[] { 0, 0, 0, 9, 1 }, 1));
        Assert.Null(Protocol.Split(new byte[] { 0, 0 }, 1));
    }
}
