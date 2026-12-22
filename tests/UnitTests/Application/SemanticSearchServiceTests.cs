using DocumentIntelligence.Application.Common;
using DocumentIntelligence.Application.Search;

namespace DocumentIntelligence.UnitTests.Application;

public sealed class SemanticSearchServiceTests
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    [InlineData("?!")]
    public async Task A_query_without_words_is_rejected_before_it_is_embedded(string? query)
    {
        var embedder = new StubEmbedder();

        var error = await Assert.ThrowsAsync<RequestValidationException>(
            () => new SemanticSearchService(new StubIndex(), embedder).SearchAsync(query, null, Cancellation));

        Assert.Contains("q", error.Errors.Keys);
        Assert.Equal(0, embedder.Calls);
    }

    [Fact]
    public async Task A_query_over_the_length_limit_is_rejected()
    {
        var query = new string('a', SearchQuery.MaxLength + 1);

        await Assert.ThrowsAsync<RequestValidationException>(
            () => new SemanticSearchService(new StubIndex(), new StubEmbedder()).SearchAsync(query, null, Cancellation));
    }

    [Fact]
    public async Task Without_an_embedder_the_feature_is_off()
    {
        var service = new SemanticSearchService(new StubIndex());

        Assert.False(service.IsAvailable);
        await Assert.ThrowsAsync<ServiceUnavailableException>(() => service.SearchAsync("czynsz", null, Cancellation));
    }

    [Fact]
    public async Task A_caller_that_gives_up_is_not_reported_as_an_outage()
    {
        using var caller = new CancellationTokenSource();
        await caller.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => new SemanticSearchService(new StubIndex(), new StubEmbedder()).SearchAsync("czynsz", null, caller.Token));
    }

    private sealed class StubEmbedder : ITextEmbedder
    {
        public string Model => "test-model";

        public int Calls { get; private set; }

        public Task<IReadOnlyList<ReadOnlyMemory<float>>> EmbedAsync(IReadOnlyList<string> texts, CancellationToken cancellationToken)
        {
            Calls++;
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult<IReadOnlyList<ReadOnlyMemory<float>>>([new float[] { 1 }]);
        }
    }

    private sealed class StubIndex : ISemanticSearchIndex
    {
        public Task<SemanticIndexResult> SearchAsync(
            ReadOnlyMemory<float> query, string model, Guid? categoryId, int take, CancellationToken cancellationToken) =>
            Task.FromResult(new SemanticIndexResult([], []));
    }
}
