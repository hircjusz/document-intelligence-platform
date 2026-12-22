using DocumentIntelligence.Application.Search;

namespace DocumentIntelligence.UnitTests.Application;

public sealed class PageChunkerTests
{
    [Theory]
    [InlineData("")]
    [InlineData(" \r\n\t ")]
    public void A_blank_page_has_no_chunks(string text) => Assert.Empty(PageChunker.Split(text));

    [Fact]
    public void A_short_page_is_one_chunk_without_the_surrounding_white_space() =>
        Assert.Equal(new TextChunk(2, 11), Assert.Single(PageChunker.Split("\n Umowa najmu \n")));

    [Fact]
    public void A_page_of_exactly_the_maximum_length_is_one_chunk() =>
        Assert.Equal(new TextChunk(0, 1500), Assert.Single(PageChunker.Split(new string('a', 1500))));

    [Theory]
    [InlineData("\n\n")]
    [InlineData("\r\n \r\n")]
    public void Prefers_a_paragraph_end_to_a_later_sentence_end(string paragraphBreak)
    {
        var first = Sentences(1000);
        var chunks = PageChunker.Split(first + paragraphBreak + Sentences(1000));

        Assert.Equal(first.Length, chunks[0].End);
    }

    [Fact]
    public void Prefers_a_sentence_end_to_a_later_word_end()
    {
        var first = Sentences(1000);
        var text = first + " " + string.Join(' ', Enumerable.Repeat("słowo", 300));

        Assert.Equal(first.Length, PageChunker.Split(text)[0].End);
    }

    [Fact]
    public void Chunks_cover_every_word_overlap_and_start_and_end_at_words()
    {
        var text = string.Join(' ', Enumerable.Range(0, 2000).Select(i => $"słowo{i}"));
        var chunks = PageChunker.Split(text);

        Assert.True(chunks.Count > 2);
        Assert.Equal(0, chunks[0].Start);
        Assert.Equal(text.Length, chunks[^1].End);
        Assert.All(chunks, chunk =>
        {
            Assert.InRange(chunk.Length, 1, PageChunker.MaxLength);
            Assert.True(chunk.Start == 0 || text[chunk.Start - 1] == ' ');
            Assert.True(chunk.End == text.Length || text[chunk.End] == ' ');
        });
        Assert.All(chunks.Zip(chunks.Skip(1)), pair =>
            Assert.InRange(pair.First.End - pair.Second.Start, 1, PageChunker.Overlap));
    }

    [Fact]
    public void Text_without_white_space_is_cut_at_the_maximum_length_but_not_inside_a_character()
    {
        var text = "a" + string.Concat(Enumerable.Repeat("😀", 1000));
        var chunks = PageChunker.Split(text);

        Assert.Equal([new TextChunk(0, 1499), new TextChunk(1499, 502)], chunks);
    }

    private static string Sentences(int length) =>
        string.Concat(Enumerable.Repeat("To jest zdanie. ", length / 16)).TrimEnd();
}
