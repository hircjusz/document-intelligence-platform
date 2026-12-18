using DocumentIntelligence.Application.Documents.Upload;

namespace DocumentIntelligence.UnitTests.Application.Upload;

public sealed class UploadContentStreamTests
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Replays_the_header_then_the_rest_of_the_source()
    {
        var bytes = Enumerable.Range(0, 100).Select(i => (byte)i).ToArray();
        using var source = new MemoryStream(bytes);
        var header = new byte[8];
        var headerLength = await source.ReadAtLeastAsync(header, 8, cancellationToken: Cancellation);
        await using var stream = new UploadContentStream(header, headerLength, source, maxBytes: 100);

        using var copy = new MemoryStream();
        await stream.CopyToAsync(copy, bufferSize: 7, Cancellation);

        Assert.Equal(bytes, copy.ToArray());
        Assert.Equal(100, stream.BytesRead);
    }

    [Fact]
    public async Task Fails_as_soon_as_the_limit_is_passed()
    {
        using var source = new MemoryStream(new byte[101]);
        var header = new byte[8];
        var headerLength = await source.ReadAtLeastAsync(header, 8, cancellationToken: Cancellation);
        await using var stream = new UploadContentStream(header, headerLength, source, maxBytes: 100);

        await Assert.ThrowsAsync<FileTooLargeException>(() => stream.CopyToAsync(Stream.Null, Cancellation));
    }

    [Fact]
    public async Task A_file_of_exactly_the_limit_is_allowed()
    {
        using var source = new MemoryStream(new byte[100]);
        await using var stream = new UploadContentStream([], 0, source, maxBytes: 100);

        await stream.CopyToAsync(Stream.Null, Cancellation);

        Assert.Equal(100, stream.BytesRead);
    }
}
