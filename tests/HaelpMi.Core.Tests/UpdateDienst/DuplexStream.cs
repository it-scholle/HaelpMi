using System.IO.Pipelines;

namespace HaelpMi.Core.Tests.UpdateDienst;

/// <summary>Zwei verbundene Enden einer Leitung im Speicher, ohne Betriebssystem. So laufen Gespräche mit dem Dienst auch ohne Windows.</summary>
internal sealed class DuplexStream(Stream read, Stream write) : Stream
{
    public static (DuplexStream Client, DuplexStream Server) Create()
    {
        var toServer = new Pipe();
        var toClient = new Pipe();
        return (
            new DuplexStream(toClient.Reader.AsStream(), toServer.Writer.AsStream()),
            new DuplexStream(toServer.Reader.AsStream(), toClient.Writer.AsStream()));
    }

    public override bool CanRead => true;

    public override bool CanSeek => false;

    public override bool CanWrite => true;

    public override long Length => throw new NotSupportedException();

    public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

    public override void Flush() => write.Flush();

    public override Task FlushAsync(CancellationToken cancellationToken) => write.FlushAsync(cancellationToken);

    public override int Read(byte[] buffer, int offset, int count) => read.Read(buffer, offset, count);

    public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) => read.ReadAsync(buffer, cancellationToken);

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) => write.Write(buffer, offset, count);

    public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default) => write.WriteAsync(buffer, cancellationToken);

    /// <summary>Schließt das Schreibende, damit die Gegenstelle das Ende der Verbindung sieht.</summary>
    public void CompleteWriting() => write.Dispose();
}
