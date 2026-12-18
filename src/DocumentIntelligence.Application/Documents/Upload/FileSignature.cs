namespace DocumentIntelligence.Application.Documents.Upload;

/// <summary>
/// Detects the file type from its first bytes (magic numbers), not from the file name or the
/// client's Content-Type (UPL-5, NFR-SEC-4). Supported: PDF, PNG, JPEG and TIFF (UPL-4).
/// </summary>
public static class FileSignature
{
    /// <summary>How many leading bytes <see cref="Detect"/> needs to recognise every supported type.</summary>
    public const int HeaderLength = 8;

    private static ReadOnlySpan<byte> Pdf => "%PDF-"u8;

    private static ReadOnlySpan<byte> Png => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    private static ReadOnlySpan<byte> Jpeg => [0xFF, 0xD8, 0xFF];

    private static ReadOnlySpan<byte> TiffLittleEndian => [0x49, 0x49, 0x2A, 0x00];

    private static ReadOnlySpan<byte> TiffBigEndian => [0x4D, 0x4D, 0x00, 0x2A];

    /// <summary>Returns the media type of a supported file, or null when the header matches none.</summary>
    public static string? Detect(ReadOnlySpan<byte> header)
    {
        if (header.StartsWith(Pdf))
        {
            return "application/pdf";
        }

        if (header.StartsWith(Png))
        {
            return "image/png";
        }

        if (header.StartsWith(Jpeg))
        {
            return "image/jpeg";
        }

        if (header.StartsWith(TiffLittleEndian) || header.StartsWith(TiffBigEndian))
        {
            return "image/tiff";
        }

        return null;
    }
}
