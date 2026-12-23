using DocumentIntelligence.Application.Common;
using DocumentIntelligence.Application.Questions;
using DocumentIntelligence.Application.Search;

namespace DocumentIntelligence.UnitTests.Application;

public sealed class QuestionServiceTests
{
    private readonly StubPassages _passages = new();
    private readonly StubWriter _writer = new();

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task An_answer_names_each_page_it_used_once()
    {
        var longPage = Page(1, string.Join(' ', Enumerable.Repeat("czynsz", 400)));
        var chunks = PageChunker.Split(longPage.Text);
        _passages.ByMeaning = [new(longPage, chunks[0]), new(longPage, chunks[1]), Whole(Page(2, "Kaucja wynosi 4000 zł."))];
        _writer.Reply = new WrittenAnswer(" 4000 zł ", [3, 1, 2]);

        var answer = await Service().AskAsync(" Jaka kaucja? ", null, Cancellation);

        Assert.Equal(("Jaka kaucja?", "4000 zł"), (answer.Question, answer.Text));
        Assert.Equal([2, 1], answer.Sources.Select(s => s.Page));
        Assert.Equal("Kaucja wynosi 4000 zł.", answer.Sources[0].Excerpt.Text);
    }

    [Fact]
    public async Task Invented_sources_are_dropped()
    {
        _passages.ByMeaning = [Whole(Page(1, "Kaucja wynosi 4000 zł."))];
        _writer.Reply = new WrittenAnswer("4000 zł", [0, 1, 2, -5]);

        var answer = await Service().AskAsync("Jaka kaucja?", null, Cancellation);

        Assert.Equal(1, Assert.Single(answer.Sources).Page);
    }

    [Theory]
    [InlineData("4000 zł", 7)] // only an invented source
    [InlineData(null, 1)]
    [InlineData("  ", 1)]
    public async Task An_answer_without_text_or_a_real_source_counts_as_not_found(string? text, int source)
    {
        _passages.ByMeaning = [Whole(Page(1, "Kaucja wynosi 4000 zł."))];
        _writer.Reply = new WrittenAnswer(text, [source]);

        var answer = await Service().AskAsync("Jaka kaucja?", null, Cancellation);

        Assert.Null(answer.Text);
        Assert.Empty(answer.Sources);
    }

    [Fact]
    public async Task Without_passages_no_answer_is_written()
    {
        var answer = await Service().AskAsync("Jaka kaucja?", null, Cancellation);

        Assert.Null(answer.Text);
        Assert.Null(_writer.Received);
    }

    [Fact]
    public async Task A_passage_found_both_ways_comes_first_and_at_most_eight_are_sent()
    {
        var both = Page(20, "Faktura FV 118");
        _passages.ByMeaning = [.. Enumerable.Range(1, 7).Select(id => Whole(Page(id, $"Strona {id}"))), Whole(both)];
        _passages.ByWords = [Page(30, "Faktura korygująca"), both];

        await Service().AskAsync("Faktura FV 118", null, Cancellation);

        Assert.Equal(QuestionService.MaxPassages, _writer.Received!.Count);
        Assert.Equal(20, _writer.Received[0].Page.PageId);
        Assert.Contains(_writer.Received, p => p.Page.PageId == 30);
    }

    [Fact]
    public async Task Word_search_uses_long_words_and_numbers_and_picks_the_chunk_that_holds_them()
    {
        var filler = string.Join(' ', Enumerable.Repeat("tekst", 400));
        _passages.ByWords = [Page(1, $"{filler} Zapłata za FV/08/231: 500 zł.")];

        await Service().AskAsync("Ile za \"FV/08/231\" OR zapłata?", null, Cancellation);

        Assert.Equal("\"08\" OR \"231\" OR \"zapłata\"", _passages.Condition);
        Assert.Contains("FV/08/231", Assert.Single(_writer.Received!).Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_question_of_short_words_skips_the_word_search()
    {
        await Service().AskAsync("Kto to?", null, Cancellation);

        Assert.Null(_passages.Condition);
    }

    [Fact]
    public async Task A_failing_service_is_reported_as_unavailable()
    {
        _passages.ByMeaning = [Whole(Page(1, "Kaucja"))];
        _writer.Error = new HttpRequestException("secret-engine is down");

        var error = await Assert.ThrowsAsync<ServiceUnavailableException>(() => Service().AskAsync("Jaka kaucja?", null, Cancellation));

        Assert.DoesNotContain("secret-engine", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_blocked_question_is_not_reported_as_an_outage()
    {
        _passages.ByMeaning = [Whole(Page(1, "Kaucja"))];
        _writer.Error = RequestValidationException.For("question", "Blocked.");

        await Assert.ThrowsAsync<RequestValidationException>(() => Service().AskAsync("Jaka kaucja?", null, Cancellation));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(" ?! ")]
    public async Task A_question_without_words_is_rejected(string? question)
    {
        var error = await Assert.ThrowsAsync<RequestValidationException>(() => Service().AskAsync(question, null, Cancellation));

        Assert.Contains("question", error.Errors.Keys);
    }

    [Fact]
    public async Task A_question_over_the_length_limit_is_rejected() =>
        await Assert.ThrowsAsync<RequestValidationException>(
            () => Service().AskAsync(new string('a', QuestionService.MaxLength + 1), null, Cancellation));

    [Fact]
    public async Task Without_an_embedder_or_a_writer_the_feature_is_off()
    {
        Assert.True(Service().IsAvailable);
        Assert.False(new QuestionService(_passages, new StubEmbedder()).IsAvailable);
        var withoutEmbedder = new QuestionService(_passages, writer: _writer);
        Assert.False(withoutEmbedder.IsAvailable);
        await Assert.ThrowsAsync<ServiceUnavailableException>(() => withoutEmbedder.AskAsync("Jaka kaucja?", null, Cancellation));
    }

    private QuestionService Service() => new(_passages, new StubEmbedder(), _writer);

    private static PassagePage Page(int id, string text) => new(id, Guid.NewGuid(), $"Dokument {id}", id, text);

    private static Passage Whole(PassagePage page) => new(page, new TextChunk(0, page.Text.Length));

    private sealed class StubEmbedder : ITextEmbedder
    {
        public string Model => "test-model";

        public Task<IReadOnlyList<ReadOnlyMemory<float>>> EmbedAsync(IReadOnlyList<string> texts, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<ReadOnlyMemory<float>>>([new float[] { 1 }]);
    }

    private sealed class StubPassages : IPassageSearch
    {
        public IReadOnlyList<Passage> ByMeaning { get; set; } = [];

        public IReadOnlyList<PassagePage> ByWords { get; set; } = [];

        public string? Condition { get; private set; }

        public Task<IReadOnlyList<Passage>> FindByMeaningAsync(
            ReadOnlyMemory<float> question, string model, Guid? categoryId, Guid? documentId, int take, CancellationToken cancellationToken) =>
            Task.FromResult(ByMeaning);

        public Task<IReadOnlyList<PassagePage>> FindByWordsAsync(
            string fullTextCondition, Guid? categoryId, Guid? documentId, int take, CancellationToken cancellationToken)
        {
            Condition = fullTextCondition;
            return Task.FromResult(ByWords);
        }
    }

    private sealed class StubWriter : IAnswerWriter
    {
        public WrittenAnswer Reply { get; set; } = new("tak", [1]);

        public Exception? Error { get; set; }

        public IReadOnlyList<Passage>? Received { get; private set; }

        public Task<WrittenAnswer> WriteAsync(string question, IReadOnlyList<Passage> passages, CancellationToken cancellationToken)
        {
            Received = passages;
            return Error is null ? Task.FromResult(Reply) : Task.FromException<WrittenAnswer>(Error);
        }
    }
}
