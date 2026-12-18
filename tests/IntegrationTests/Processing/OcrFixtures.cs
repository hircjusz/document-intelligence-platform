using System.Buffers.Binary;
using System.Diagnostics;
using System.Globalization;
using System.IO.Compression;
using System.Text;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Writer;

namespace DocumentIntelligence.IntegrationTests.Processing;

/// <summary>
/// The four fixtures of Stage 1 task 5, generated at run time from made-up text (no real
/// documents): a PDF with a text layer, a scanned PDF (an image of the same page, no text
/// layer), a PNG scan and a blurred PNG scan.
/// </summary>
internal static class OcrFixtures
{
    /// <summary>Text of the made-up invoice, with every Polish diacritic.</summary>
    public static readonly string[] InvoiceLines =
    [
        "Faktura VAT nr 2026/12/001",
        "Sprzedawca: Przykładowa Spółka z o.o.",
        "NIP 123-456-78-90",
        "Termin płatności: 14 dni",
        "Zażółć gęślą jaźń",
    ];

    public static byte[] TextPdf(params string[][] pages)
    {
        var builder = new PdfDocumentBuilder();
        var font = builder.AddTrueTypeFont(File.ReadAllBytes(OcrTools.FontPath!));
        foreach (var lines in pages)
        {
            var page = builder.AddPage(PageSize.A4);
            var y = 760d;
            foreach (var line in lines)
            {
                page.AddText(line, 20, new PdfPoint(60, y), font);
                y -= 40;
            }
        }

        return builder.Build();
    }

    /// <summary>A PDF whose only page is a 300 DPI image of <paramref name="lines"/>: no text layer.</summary>
    public static byte[] ScannedPdf(string[] lines)
    {
        var png = Png(lines);
        var builder = new PdfDocumentBuilder();
        var page = builder.AddPage(PageSize.A4);
        var size = page.PageSize;
        page.AddPng(png, new PdfRectangle(0, 0, size.Width, size.Height));
        return builder.Build();
    }

    /// <summary>A 300 DPI grayscale PNG scan of <paramref name="lines"/>.</summary>
    public static byte[] Png(string[] lines) => RenderPng(TextPdf(lines), 300);

    /// <summary>The PNG scan, blurred so much that no text can be read (PRC-4).</summary>
    public static byte[] BlurredPng(string[] lines)
    {
        var (width, height, pixels) = RenderGray(TextPdf(lines), 300);
        for (var pass = 0; pass < 3; pass++)
        {
            BoxBlur(pixels, width, height, radius: 12);
        }

        return EncodeGrayPng(width, height, pixels);
    }

    private static byte[] RenderPng(byte[] pdf, int dpi) => RunPdfToPpm(pdf, dpi, "-png", ".png");

    private static (int Width, int Height, byte[] Pixels) RenderGray(byte[] pdf, int dpi)
    {
        var pgm = RunPdfToPpm(pdf, dpi, "-gray", ".pgm");
        return ParsePgm(pgm);
    }

    private static byte[] RunPdfToPpm(byte[] pdf, int dpi, string format, string extension)
    {
        var directory = Directory.CreateTempSubdirectory("ocr-fixture-");
        try
        {
            var input = Path.Combine(directory.FullName, "in.pdf");
            File.WriteAllBytes(input, pdf);
            var prefix = Path.Combine(directory.FullName, "out");
            var start = new ProcessStartInfo("pdftoppm") { RedirectStandardError = true, UseShellExecute = false };
            foreach (var argument in new[] { "-r", dpi.ToString(CultureInfo.InvariantCulture), format, "-singlefile", input, prefix })
            {
                start.ArgumentList.Add(argument);
            }

            using var process = Process.Start(start)!;
            var error = process.StandardError.ReadToEnd();
            process.WaitForExit();
            if (process.ExitCode != 0)
            {
                throw new InvalidOperationException($"pdftoppm failed: {error}");
            }

            return File.ReadAllBytes(prefix + extension);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    /// <summary>Reads a binary 8-bit PGM (P5), as pdftoppm -gray writes it.</summary>
    private static (int Width, int Height, byte[] Pixels) ParsePgm(byte[] pgm)
    {
        var position = 0;
        string Token()
        {
            while (char.IsWhiteSpace((char)pgm[position]))
            {
                position++;
            }

            var start = position;
            while (!char.IsWhiteSpace((char)pgm[position]))
            {
                position++;
            }

            return Encoding.ASCII.GetString(pgm, start, position - start);
        }

        if (Token() != "P5")
        {
            throw new InvalidOperationException("Not a binary PGM.");
        }

        var width = int.Parse(Token(), CultureInfo.InvariantCulture);
        var height = int.Parse(Token(), CultureInfo.InvariantCulture);
        _ = Token(); // max value, 255
        position++; // single whitespace before the pixels
        return (width, height, pgm.AsSpan(position, width * height).ToArray());
    }

    /// <summary>Horizontal then vertical moving-average blur; three passes approximate a Gaussian.</summary>
    private static void BoxBlur(byte[] pixels, int width, int height, int radius)
    {
        var buffer = new byte[pixels.Length];
        Blur1D(pixels, buffer, width, height, radius, horizontal: true);
        Blur1D(buffer, pixels, width, height, radius, horizontal: false);
    }

    private static void Blur1D(byte[] source, byte[] target, int width, int height, int radius, bool horizontal)
    {
        var lines = horizontal ? height : width;
        var length = horizontal ? width : height;
        for (var line = 0; line < lines; line++)
        {
            int Index(int i) => horizontal ? (line * width) + i : (i * width) + line;
            var sum = 0;
            for (var i = -radius; i <= radius; i++)
            {
                sum += source[Index(Math.Clamp(i, 0, length - 1))];
            }

            for (var i = 0; i < length; i++)
            {
                target[Index(i)] = (byte)(sum / ((2 * radius) + 1));
                sum += source[Index(Math.Min(i + radius + 1, length - 1))] - source[Index(Math.Max(i - radius, 0))];
            }
        }
    }

    /// <summary>Minimal PNG encoder: 8-bit grayscale, no filtering, one zlib-compressed IDAT chunk.</summary>
    private static byte[] EncodeGrayPng(int width, int height, byte[] pixels)
    {
        using var output = new MemoryStream();
        output.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);

        var header = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header, width);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), height);
        header[8] = 8; // bit depth
        header[9] = 0; // grayscale
        WriteChunk(output, "IHDR", header);

        using var raw = new MemoryStream();
        using (var zlib = new ZLibStream(raw, CompressionLevel.Fastest, leaveOpen: true))
        {
            for (var y = 0; y < height; y++)
            {
                zlib.WriteByte(0); // filter: none
                zlib.Write(pixels, y * width, width);
            }
        }

        WriteChunk(output, "IDAT", raw.ToArray());
        WriteChunk(output, "IEND", []);
        return output.ToArray();
    }

    private static void WriteChunk(Stream output, string type, byte[] data)
    {
        Span<byte> length = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(length, data.Length);
        output.Write(length);
        var typeBytes = Encoding.ASCII.GetBytes(type);
        output.Write(typeBytes);
        output.Write(data);
        Span<byte> crc = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(crc, Crc32([.. typeBytes, .. data]));
        output.Write(crc);
    }

    private static uint Crc32(byte[] bytes)
    {
        var crc = 0xFFFFFFFFu;
        foreach (var b in bytes)
        {
            crc ^= b;
            for (var bit = 0; bit < 8; bit++)
            {
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
            }
        }

        return ~crc;
    }
}
