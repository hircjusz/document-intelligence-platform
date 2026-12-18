using DocumentIntelligence.Application.Documents.Upload;

namespace DocumentIntelligence.UnitTests.Application.Upload;

public sealed class FileSignatureTests
{
    public static TheoryData<byte[], string> SupportedHeaders => new()
    {
        { "%PDF-1.7\n"u8.ToArray(), "application/pdf" },
        { new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }, "image/png" },
        { new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46 }, "image/jpeg" },
        { new byte[] { 0x49, 0x49, 0x2A, 0x00, 0x08, 0x00, 0x00, 0x00 }, "image/tiff" },
        { new byte[] { 0x4D, 0x4D, 0x00, 0x2A, 0x00, 0x00, 0x00, 0x08 }, "image/tiff" },
    };

    public static TheoryData<byte[]> UnsupportedHeaders => new(
        [0x4D, 0x5A, 0x90, 0x00, 0x03, 0x00, 0x00, 0x00], // Windows executable ("MZ") renamed to .pdf (UPL-5)
        [0x50, 0x4B, 0x03, 0x04, 0x14, 0x00, 0x00, 0x00], // ZIP
        "%PD"u8.ToArray(), // truncated PDF header
        "GIF89a"u8.ToArray(),
        []);

    [Theory]
    [MemberData(nameof(SupportedHeaders))]
    public void Detects_supported_types_from_content(byte[] header, string expected) =>
        Assert.Equal(expected, FileSignature.Detect(header));

    [Theory]
    [MemberData(nameof(UnsupportedHeaders))]
    public void Rejects_other_content(byte[] header) =>
        Assert.Null(FileSignature.Detect(header));
}
