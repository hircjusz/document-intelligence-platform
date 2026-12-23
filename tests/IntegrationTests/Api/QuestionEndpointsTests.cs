using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using DocumentIntelligence.Api.Contracts;
using DocumentIntelligence.Application.Questions;
using DocumentIntelligence.IntegrationTests.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace DocumentIntelligence.IntegrationTests.Api;

/// <summary>Questions (SRCH-8) through the API and SQL Server, with fake embedding and answering services.</summary>
[Collection(SqlServerTestGroup.Name)]
public sealed class QuestionEndpointsTests : IAsyncLifetime
{
    private readonly SqlServerDatabase _database;
    private readonly FakeEmbedder _embedder = new();
    private readonly FakeWriter _writer = new();
    private readonly ApiTestHost _host;
    private HttpClient _client = null!;

    public QuestionEndpointsTests(SqlServerDatabase database)
    {
        _database = database;
        _host = new ApiTestHost(database) { Embedder = _embedder, AnswerWriter = _writer };
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public ValueTask InitializeAsync()
    {
        _database.SkipIfUnavailable();
        _client = _host.CreateClient();
        return ValueTask.CompletedTask;
    }

    public async ValueTask DisposeAsync()
    {
        _client?.Dispose();
        await _host.DisposeAsync();
    }

    [Fact]
    public async Task An_answer_comes_with_its_page_and_excerpt()
    {
        var category = await _host.NewCategoryAsync();
        var lease = await _host.SaveEmbeddedAsync(
            TestDocuments.Completed("Umowa najmu", category.Id, TestDocuments.Now, "Strona tytułowa.", "Kaucja wynosi 4000 zł."),
            _embedder.Model, 0.1f, 0.9f);
        var deleted = TestDocuments.Completed("Usunięta", category.Id, TestDocuments.Now, "Stara kaucja.");
        deleted.Delete(TestDocuments.Now);
        await _host.SaveEmbeddedAsync(deleted, _embedder.Model, 1f);
        await _host.SaveEmbeddedAsync(TestDocuments.Completed("Inna kategoria"), _embedder.Model, 1f);

        var answer = await AskAsync("Kto to?", category.Id);

        Assert.Equal("Odpowiedź", answer.Answer);
        var source = Assert.Single(answer.Sources);
        Assert.Equal((lease.Id, "Umowa najmu", 2, "Kaucja wynosi 4000 zł."), (source.DocumentId, source.Title, source.Page, source.Excerpt.Text));
        Assert.Equal(["Kaucja wynosi 4000 zł.", "Strona tytułowa."], _writer.Received);
    }

    [Fact]
    public async Task A_page_that_only_the_words_find_is_used_too()
    {
        var category = await _host.NewCategoryAsync();
        var number = "nr" + Guid.NewGuid().ToString("N")[..12];
        var target = $"Faktura {number}, do zapłaty 500 zł.";
        await _host.SaveEmbeddedAsync(
            TestDocuments.Completed("Faktury", category.Id, TestDocuments.Now, "Strona tytułowa.", target), _embedder.Model, 0.9f);

        // Full-text indexing is asynchronous; a change is usually searchable within seconds.
        var stopwatch = Stopwatch.StartNew();
        do
        {
            await AskAsync($"Ile kosztuje {number}?", category.Id);
        }
        while (!_writer.Received.Contains(target) && stopwatch.Elapsed < TimeSpan.FromSeconds(50) && await WaitAsync());

        Assert.Contains(target, _writer.Received);
    }

    [Fact]
    public async Task Questions_without_an_answer_in_the_documents_return_null()
    {
        var category = await _host.NewCategoryAsync();

        var answer = await AskAsync("Jaka kaucja?", category.Id);

        Assert.Null(answer.Answer);
        Assert.Empty(answer.Sources);
    }

    [Fact]
    public async Task Questions_are_off_without_an_answering_service()
    {
        await using var host = new ApiTestHost(_database) { Embedder = _embedder };
        using var client = host.CreateClient();

        Assert.Equal(new FeaturesResponse(true, false, false), await client.GetFromJsonAsync<FeaturesResponse>("/api/features", Cancellation));
        Assert.Equal(new FeaturesResponse(true, true, false), await _client.GetFromJsonAsync<FeaturesResponse>("/api/features", Cancellation));
        using var response = await PostAsync(client, "Jaka kaucja?");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    [Fact]
    public async Task The_question_limit_per_user_is_enforced()
    {
        for (var i = 0; i < 60; i++)
        {
            using var invalid = await PostAsync(_client, "");
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        }

        using var refused = await PostAsync(_client, "Jaka kaucja?");

        Assert.Equal(HttpStatusCode.TooManyRequests, refused.StatusCode);
        Assert.InRange(refused.Headers.RetryAfter!.Delta!.Value, TimeSpan.FromSeconds(1), TimeSpan.FromHours(1));
        Assert.Equal("Too many questions.", (await refused.Content.ReadFromJsonAsync<ProblemDetails>(Cancellation))?.Title);
        using var search = await _client.GetAsync(new Uri("/api/categories", UriKind.Relative), Cancellation);
        Assert.Equal(HttpStatusCode.OK, search.StatusCode);
    }

    private static async Task<bool> WaitAsync()
    {
        await Task.Delay(1000, Cancellation); // at most 50 questions, below the limit per user
        return true;
    }

    private static Task<HttpResponseMessage> PostAsync(HttpClient client, string question, Guid? categoryId = null) =>
        client.PostAsJsonAsync("/api/questions", new QuestionRequest(question, categoryId), Cancellation);

    private async Task<AnswerResponse> AskAsync(string question, Guid categoryId)
    {
        using var response = await PostAsync(_client, question, categoryId);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<AnswerResponse>(Cancellation))!;
    }

    private sealed class FakeWriter : IAnswerWriter
    {
        public IReadOnlyList<string> Received { get; private set; } = [];

        public Task<WrittenAnswer> WriteAsync(string question, IReadOnlyList<Passage> passages, CancellationToken cancellationToken)
        {
            Received = [.. passages.Select(p => p.Text)];
            return Task.FromResult(new WrittenAnswer("Odpowiedź", [1]));
        }
    }
}
