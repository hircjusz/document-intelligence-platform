namespace DocumentIntelligence.Application.Documents.Upload;

/// <summary>
/// Read-only, forward-only view of an upload: replays the header bytes already read for signature
/// detection, then the rest of the source, counting bytes and failing with
/// <see cref="FileTooLargeException"/> as soon as the limit is passed. Nothing is buffered beyond
/// the header, so a 50 MB file never sits in memory (NFR-PERF-1).
/// </summary>
public sealed class UploadContentStream(byte[] header, int headerLength, Stream source, long maxBytes) : Stream
{
    private int _headerPosition;

    /// <summary>Bytes handed to the reader so far.</summary>
    public long BytesRead { get; private set; }

    /// <summary>True once the source turned out larger than the limit, whoever caught the exception.</summary>
    public bool LimitExceeded => BytesRead > maxBytes;

    public override bool CanRead => true;

    public override bool CanSeek => false;

    public override bool CanWrite => false;

    public override long Length => throw new NotSupportedException();

    public override long Position
    {
        get => BytesRead;
        set => throw new NotSupportedException();
    }

    public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

    public override int Read(Span<byte> buffer)
    {
        var read = ReadHeader(buffer);
        if (read == 0)
        {
            read = source.Read(buffer);
        }

        return Count(read);
    }

    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
        ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        var read = ReadHeader(buffer.Span);
        if (read == 0)
        {
            read = await source.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
        }

        return Count(read);
    }

    public override void Flush()
    {
    }

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    private int ReadHeader(Span<byte> buffer)
    {
        var remaining = headerLength - _headerPosition;
        if (remaining <= 0 || buffer.IsEmpty)
        {
            return 0;
        }

        var length = Math.Min(remaining, buffer.Length);
        header.AsSpan(_headerPosition, length).CopyTo(buffer);
        _headerPosition += length;
        return length;
    }

    private int Count(int read)
    {
        BytesRead += read;
        if (BytesRead > maxBytes)
        {
            throw new FileTooLargeException($"The file is larger than {maxBytes} bytes.");
        }

        return read;
    }
}
