using System.Globalization;
using System.Text;

namespace DocumentIntelligence.Infrastructure.TextExtraction;

/// <summary>Text and average word confidence (0 to 1, weighted by characters) of one recognized page.</summary>
internal sealed record RecognizedPage(string Text, double Confidence);

/// <summary>
/// Reads Tesseract's TSV output: one row per page, block, paragraph, line and word, with a
/// confidence (0 to 100) for each word. Lines become text lines; paragraphs are separated by
/// a blank line.
/// </summary>
internal static class TesseractTsv
{
    private const int PageLevel = 1;
    private const int WordLevel = 5;

    public static IReadOnlyList<RecognizedPage> Parse(string tsv)
    {
        ArgumentNullException.ThrowIfNull(tsv);

        var pages = new List<RecognizedPage>();
        PageBuilder? page = null;

        foreach (var line in tsv.Split('\n'))
        {
            var columns = line.TrimEnd('\r').Split('\t');
            if (columns.Length < 12 || !int.TryParse(columns[0], NumberStyles.None, CultureInfo.InvariantCulture, out var level))
            {
                continue; // Header or blank line.
            }

            if (level == PageLevel)
            {
                if (page is not null)
                {
                    pages.Add(page.Build());
                }

                page = new PageBuilder();
            }
            else if (level == WordLevel && page is not null)
            {
                var text = columns[11].Trim();
                if (text.Length == 0
                    || !double.TryParse(columns[10], NumberStyles.Float, CultureInfo.InvariantCulture, out var confidence)
                    || confidence < 0)
                {
                    continue;
                }

                page.AddWord(Key(columns, 2), Key(columns, 3), Key(columns, 4), text, confidence / 100d);
            }
        }

        if (page is not null)
        {
            pages.Add(page.Build());
        }

        return pages;
    }

    private static int Key(string[] columns, int index) =>
        int.TryParse(columns[index], NumberStyles.None, CultureInfo.InvariantCulture, out var value) ? value : 0;

    private sealed class PageBuilder
    {
        private readonly StringBuilder _text = new();
        private (int Block, int Paragraph, int Line)? _last;
        private double _weightedConfidence;
        private int _characters;

        public void AddWord(int block, int paragraph, int line, string word, double confidence)
        {
            if (_last is { } last)
            {
                if (last.Block != block || last.Paragraph != paragraph)
                {
                    _text.Append("\n\n");
                }
                else if (last.Line != line)
                {
                    _text.Append('\n');
                }
                else
                {
                    _text.Append(' ');
                }
            }

            _text.Append(word);
            _last = (block, paragraph, line);
            _weightedConfidence += confidence * word.Length;
            _characters += word.Length;
        }

        public RecognizedPage Build() =>
            new(_text.ToString(), _characters == 0 ? 0 : Math.Clamp(_weightedConfidence / _characters, 0, 1));
    }
}
