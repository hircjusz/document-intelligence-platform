using System.Net.Http.Headers;
using System.Text;

namespace DocumentIntelligence.IntegrationTests.Documents;

/// <summary>Generated test files and multipart bodies; no real documents.</summary>
internal static class TestFiles
{
    public static byte[] Pdf(int minimumLength = 0)
    {
        var builder = new StringBuilder("%PDF-1.7\n1 0 obj\n<< /Type /Catalog >>\nendobj\n");
        while (builder.Length < minimumLength)
        {
            builder.Append("% padding to reach the requested size\n");
        }

        builder.Append("%%EOF\n");
        return Encoding.ASCII.GetBytes(builder.ToString());
    }

    /// <summary>A Windows executable header ("MZ") followed by filler.</summary>
    public static byte[] Executable() => [0x4D, 0x5A, 0x90, 0x00, 0x03, 0x00, 0x00, 0x00, 0x04, 0x00, 0x00, 0x00];

    /// <summary>The text fields first, then the file, as the endpoint requires.</summary>
    public static MultipartFormDataContent Form(
        byte[]? file,
        string fileName = "invoice.pdf",
        string? title = "Invoice 12/2026",
        string? language = null,
        string? categoryId = null,
        params string[] tags)
    {
        var form = new MultipartFormDataContent();
        if (title is not null)
        {
            form.Add(new StringContent(title), "title");
        }

        if (language is not null)
        {
            form.Add(new StringContent(language), "language");
        }

        if (categoryId is not null)
        {
            form.Add(new StringContent(categoryId), "categoryId");
        }

        foreach (var tag in tags)
        {
            form.Add(new StringContent(tag), "tags");
        }

        if (file is not null)
        {
            var content = new ByteArrayContent(file);
            // Deliberately claims PDF whatever the bytes are: the API must check the content itself.
            content.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
            form.Add(content, "file", fileName);
        }

        return form;
    }
}
