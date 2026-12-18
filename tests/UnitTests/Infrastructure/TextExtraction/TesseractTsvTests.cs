using DocumentIntelligence.Infrastructure.TextExtraction;

namespace DocumentIntelligence.UnitTests.Infrastructure.TextExtraction;

public sealed class TesseractTsvTests
{
    private const string Header = "level\tpage_num\tblock_num\tpar_num\tline_num\tword_num\tleft\ttop\twidth\theight\tconf\ttext";

    [Fact]
    public void Words_become_lines_and_paragraphs_with_a_weighted_confidence()
    {
        var tsv = string.Join('\n',
            Header,
            "1\t1\t0\t0\t0\t0\t0\t0\t2480\t3508\t-1\t",
            "2\t1\t1\t0\t0\t0\t100\t100\t900\t200\t-1\t",
            "5\t1\t1\t1\t1\t1\t105\t113\t170\t38\t90.000000\tFaktura",
            "5\t1\t1\t1\t1\t2\t295\t115\t87\t35\t60.000000\tVAT",
            "5\t1\t1\t1\t2\t1\t105\t180\t170\t38\t100.000000\tpłatności",
            "5\t1\t2\t1\t1\t1\t105\t400\t170\t38\t95.5\tŻółw",
            "5\t1\t2\t1\t1\t2\t300\t400\t20\t38\t-1\t ");

        var page = Assert.Single(TesseractTsv.Parse(tsv));

        Assert.Equal("Faktura VAT\npłatności\n\nŻółw", page.Text);
        // (7 × 0.9 + 3 × 0.6 + 9 × 1.0 + 4 × 0.955) / 23
        Assert.Equal((7 * 0.9 + 3 * 0.6 + 9 * 1.0 + 4 * 0.955) / 23, page.Confidence, 6);
    }

    [Fact]
    public void Every_page_row_starts_a_page_including_blank_pages()
    {
        var tsv = string.Join('\n',
            Header,
            "1\t1\t0\t0\t0\t0\t0\t0\t2480\t3508\t-1\t",
            "5\t1\t1\t1\t1\t1\t1\t1\t1\t1\t91\tone",
            "1\t2\t0\t0\t0\t0\t0\t0\t2480\t3508\t-1\t",
            "1\t3\t0\t0\t0\t0\t0\t0\t2480\t3508\t-1\t",
            "5\t3\t1\t1\t1\t1\t1\t1\t1\t1\t88\tthree",
            string.Empty);

        var pages = TesseractTsv.Parse(tsv);

        Assert.Equal(["one", string.Empty, "three"], pages.Select(p => p.Text));
        Assert.Equal(0, pages[1].Confidence);
    }

    [Fact]
    public void Empty_output_has_no_pages() => Assert.Empty(TesseractTsv.Parse(Header + "\n"));
}
