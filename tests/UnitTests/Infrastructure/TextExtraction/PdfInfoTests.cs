using DocumentIntelligence.Domain.Documents;
using DocumentIntelligence.Infrastructure.TextExtraction;

namespace DocumentIntelligence.UnitTests.Infrastructure.TextExtraction;

public sealed class PdfInfoTests
{
    [Fact]
    public void Reads_the_page_count() =>
        Assert.Equal(new PdfInfo(12, null), PdfInfo.From(new ProcessResult(0, "Producer: x\nPages:          12\nEncrypted:      no\n", string.Empty)));

    [Fact]
    public void Output_without_pages_is_unsupported() =>
        Assert.Equal(FailureReason.UnsupportedFormat, PdfInfo.From(new ProcessResult(0, "Producer: x\n", string.Empty)).Failure);
}
