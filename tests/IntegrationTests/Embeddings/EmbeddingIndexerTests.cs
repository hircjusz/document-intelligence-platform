using System.Data;
using System.Diagnostics;
using DocumentIntelligence.Application.Search;
using DocumentIntelligence.Domain.Documents;
using DocumentIntelligence.Infrastructure.Embeddings;
using DocumentIntelligence.Infrastructure.Persistence;
using DocumentIntelligence.IntegrationTests.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.Data.SqlTypes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace DocumentIntelligence.IntegrationTests.Embeddings;

/// <summary>The embedding indexer against SQL Server, with a fake embedding service (docs/plans/rag.md, step 3).</summary>
[Collection(SqlServerTestGroup.Name)]
public sealed class EmbeddingIndexerTests(SqlServerDatabase database, ITestOutputHelper output) : IAsyncDisposable
{
    private const string Model = "test-model";

    private readonly List<ServiceProvider> _providers = [];

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public async ValueTask DisposeAsync()
    {
        foreach (var provider in _providers)
        {
            await provider.DisposeAsync();
        }
    }

    [Fact]
    public async Task Pages_of_completed_documents_are_embedded_once()
    {
        database.SkipIfUnavailable();
        var longText = string.Join(' ', Enumerable.Repeat("Umowa najmu lokalu.", 200));
        var document = await SaveAsync(TestDocuments.Completed("Faktura za prąd", longText, "  "));
        var embedder = new FakeEmbedder();
        var indexer = Indexer(embedder);

        await indexer.IndexPendingAsync(Cancellation);

        var pages = await LoadAsync(document.Id);
        Assert.All(pages, page => Assert.Equal(Model, page.EmbeddingModel));
        var only = Assert.Single(pages[0].Chunks);
        Assert.Equal((1, 0, 15), (only.Number, only.Start, only.Length));
        Assert.Equal(FakeEmbedder.VectorFor("Faktura za prąd"), only.Embedding.Memory.ToArray());
        Assert.Equal(PageChunker.Split(longText), pages[1].Chunks.Select(c => new TextChunk(c.Start, c.Length)));
        Assert.Empty(pages[2].Chunks); // blank page: nothing to embed, but done

        var calls = embedder.Calls;
        await indexer.IndexPendingAsync(Cancellation);
        Assert.Equal(calls, embedder.Calls);
    }

    [Fact]
    public async Task More_pages_than_one_batch_are_all_embedded()
    {
        database.SkipIfUnavailable();
        var texts = Enumerable.Range(1, EmbeddingIndexer.PagesPerBatch + 5).Select(i => $"Strona {i}").ToArray();
        var document = await SaveAsync(TestDocuments.Completed(texts));

        await Indexer(new FakeEmbedder()).IndexPendingAsync(Cancellation);

        var pages = await LoadAsync(document.Id);
        Assert.Equal(texts.Length, pages.Count);
        Assert.All(pages, page => Assert.Equal(
            FakeEmbedder.VectorFor(page.Text), Assert.Single(page.Chunks).Embedding.Memory.ToArray()));
    }

    [Fact]
    public async Task Unfinished_and_deleted_documents_are_skipped()
    {
        database.SkipIfUnavailable();
        var queuedAgain = TestDocuments.Completed("stary tekst");
        queuedAgain.Reprocess();
        var deleted = TestDocuments.Completed("usunięty tekst");
        deleted.Delete(TestDocuments.Now);
        await SaveAsync(queuedAgain);
        await SaveAsync(deleted);

        await Indexer(new FakeEmbedder()).IndexPendingAsync(Cancellation);

        Assert.Null(Assert.Single(await LoadAsync(queuedAgain.Id)).EmbeddingModel);
        Assert.Null(Assert.Single(await LoadAsync(deleted.Id)).EmbeddingModel);
    }

    [Fact]
    public async Task Reprocessing_replaces_the_embeddings()
    {
        database.SkipIfUnavailable();
        var document = await SaveAsync(TestDocuments.Completed("pierwsza wersja"));
        var indexer = Indexer(new FakeEmbedder());
        await indexer.IndexPendingAsync(Cancellation);
        var oldPageId = Assert.Single(await LoadAsync(document.Id)).Id;

        await ReprocessAsync(document.Id, "druga wersja");
        await indexer.IndexPendingAsync(Cancellation);

        var chunk = Assert.Single(Assert.Single(await LoadAsync(document.Id)).Chunks);
        Assert.Equal(FakeEmbedder.VectorFor("druga wersja"), chunk.Embedding.Memory.ToArray());
        await using var context = database.CreateContext();
        Assert.False(await context.DocumentChunks.AnyAsync(c => c.PageId == oldPageId, Cancellation));
    }

    [Fact]
    public async Task A_document_reprocessed_while_it_is_being_embedded_gets_the_new_text()
    {
        database.SkipIfUnavailable();
        var document = await SaveAsync(TestDocuments.Completed("pierwsza wersja"));
        var embedder = new FakeEmbedder { OnFirstCall = () => ReprocessAsync(document.Id, "druga wersja") };
        var indexer = Indexer(embedder);

        await Assert.ThrowsAnyAsync<DbUpdateException>(() => indexer.IndexPendingAsync(Cancellation));
        await indexer.IndexPendingAsync(Cancellation);

        var chunk = Assert.Single(Assert.Single(await LoadAsync(document.Id)).Chunks);
        Assert.Equal(FakeEmbedder.VectorFor("druga wersja"), chunk.Embedding.Memory.ToArray());
    }

    [Fact]
    public async Task Another_model_replaces_the_embeddings()
    {
        database.SkipIfUnavailable();
        var document = await SaveAsync(TestDocuments.Completed("Faktura"));
        await Indexer(new FakeEmbedder()).IndexPendingAsync(Cancellation);

        await Indexer(new FakeEmbedder { Model = "other-model" }).IndexPendingAsync(Cancellation);

        var page = Assert.Single(await LoadAsync(document.Id));
        Assert.Equal("other-model", page.EmbeddingModel);
        Assert.Single(page.Chunks);
    }

    [Fact]
    public async Task An_outage_leaves_the_document_completed_and_the_next_pass_recovers()
    {
        database.SkipIfUnavailable();
        var document = await SaveAsync(TestDocuments.Completed("Faktura"));
        var embedder = new FakeEmbedder { OnFirstCall = () => throw new HttpRequestException("down") };
        var indexer = Indexer(embedder);

        await Assert.ThrowsAsync<HttpRequestException>(() => indexer.IndexPendingAsync(Cancellation));

        var page = Assert.Single(await LoadAsync(document.Id));
        Assert.Null(page.EmbeddingModel);
        Assert.Empty(page.Chunks);
        await using (var context = database.CreateContext())
        {
            Assert.Equal(DocumentStatus.Completed, (await context.Documents.SingleAsync(d => d.Id == document.Id, Cancellation)).Status);
        }

        await indexer.IndexPendingAsync(Cancellation);
        Assert.Single(Assert.Single(await LoadAsync(document.Id)).Chunks);
    }

    [Fact]
    public async Task Two_overlapping_runs_store_one_set_of_embeddings()
    {
        database.SkipIfUnavailable();
        var document = await SaveAsync(TestDocuments.Completed("Faktura", "Umowa"));
        var bothHaveRead = new Barrier();
        var first = Indexer(new FakeEmbedder { OnFirstCall = bothHaveRead.ArriveAsync });
        var second = Indexer(new FakeEmbedder { OnFirstCall = bothHaveRead.ArriveAsync });

        var runs = new[] { first.IndexPendingAsync(Cancellation), second.IndexPendingAsync(Cancellation) };
        await Task.WhenAll(runs).ContinueWith(_ => { }, Cancellation, TaskContinuationOptions.None, TaskScheduler.Default);

        // The unique index lets one run win; the other fails and would retry on its next pass.
        Assert.Equal(1, runs.Count(run => run.IsCompletedSuccessfully));
        Assert.IsAssignableFrom<DbUpdateException>(Assert.Single(runs, run => run.IsFaulted).Exception!.InnerException);
        var pages = await LoadAsync(document.Id);
        Assert.Equal(2, pages.Count);
        Assert.All(pages, page => Assert.Single(page.Chunks));
    }

    [Fact]
    public async Task Exact_search_over_30000_vectors_takes_less_than_a_second()
    {
        database.SkipIfUnavailable();
        const int count = 30_000;
        var document = await SaveAsync(TestDocuments.Completed("Dużo wektorów"));
        var pageId = Assert.Single(await LoadAsync(document.Id)).Id;
        await InsertRandomChunksAsync(pageId, count);

        var random = new Random(1);
        var times = new List<double>();
        await using (var context = database.CreateContext())
        {
            for (var run = 0; run < 6; run++)
            {
                var query = new SqlVector<float>(RandomVector(random));
                var stopwatch = Stopwatch.StartNew();
                var nearest = await context.DocumentChunks
                    .Where(c => c.PageId == pageId)
                    .OrderBy(c => EF.Functions.VectorDistance("cosine", c.Embedding, query))
                    .Select(c => new { c.PageId, c.Number, c.Start, c.Length })
                    .Take(20)
                    .ToListAsync(Cancellation);
                times.Add(stopwatch.Elapsed.TotalMilliseconds);
                Assert.Equal(20, nearest.Count);
            }

            await context.Documents.Where(d => d.Id == document.Id).ExecuteDeleteAsync(Cancellation);
        }

        output.WriteLine($"{count} vectors, ms per query: {string.Join(", ", times.Select(t => t.ToString("F0", null)))}");
        Assert.True(times.Order().ElementAt(times.Count / 2) < 1000, "Too slow (NFR-PERF-3); see the test output.");
    }

    private EmbeddingIndexer Indexer(FakeEmbedder embedder)
    {
        var provider = new ServiceCollection()
            .AddDbContext<DocumentIntelligenceDbContext>(options => options.UseSqlServer(database.ConnectionString))
            .BuildServiceProvider();
        _providers.Add(provider);
        return new EmbeddingIndexer(
            provider.GetRequiredService<IServiceScopeFactory>(), embedder, TimeProvider.System, NullLogger<EmbeddingIndexer>.Instance);
    }

    private async Task<Document> SaveAsync(Document document)
    {
        await using var context = database.CreateContext();
        context.Documents.Add(document);
        await context.SaveChangesAsync(Cancellation);
        return document;
    }

    private async Task ReprocessAsync(Guid id, string text)
    {
        await using var context = database.CreateContext();
        var document = await context.Documents.Include(d => d.Pages).SingleAsync(d => d.Id == id, Cancellation);
        document.Reprocess();
        document.StartProcessing(Guid.NewGuid(), TestDocuments.Now);
        document.Complete([text], TestDocuments.Now);
        await context.SaveChangesAsync(Cancellation);
    }

    private async Task<List<StoredPage>> LoadAsync(Guid documentId)
    {
        await using var context = database.CreateContext();
        return await context.DocumentPages
            .Where(p => p.DocumentId == documentId)
            .OrderBy(p => p.PageNumber)
            .Select(p => new StoredPage(
                p.Id,
                p.Text,
                EF.Property<string?>(p, "EmbeddingModel"),
                context.DocumentChunks.Where(c => c.PageId == p.Id).OrderBy(c => c.Number).ToList()))
            .ToListAsync(Cancellation);
    }

    private async Task InsertRandomChunksAsync(long pageId, int count)
    {
        var random = new Random(0);
        using var schema = new DataTable();
        schema.Columns.Add("PageId", typeof(long));
        schema.Columns.Add("Number", typeof(int));
        schema.Columns.Add("Start", typeof(int));
        schema.Columns.Add("Length", typeof(int));
        schema.Columns.Add("Embedding", typeof(SqlVector<float>));

        using var copy = new SqlBulkCopy(database.ConnectionString) { DestinationTableName = "DocumentChunks", BulkCopyTimeout = 120 };
        foreach (DataColumn column in schema.Columns)
        {
            copy.ColumnMappings.Add(column.ColumnName, column.ColumnName);
        }

        foreach (var numbers in Enumerable.Range(1, count).Chunk(5000))
        {
            // A new table each time: DataTable.Clear does not work with a SqlVector column.
            using var rows = schema.Clone();
            foreach (var number in numbers)
            {
                rows.Rows.Add(pageId, number, 0, 1, new SqlVector<float>(RandomVector(random)));
            }

            await copy.WriteToServerAsync(rows, Cancellation);
        }
    }

    private static float[] RandomVector(Random random)
    {
        var vector = new float[1536];
        for (var i = 0; i < vector.Length; i++)
        {
            vector[i] = (random.NextSingle() * 2) - 1;
        }

        return vector;
    }

    private sealed record StoredPage(long Id, string Text, string? EmbeddingModel, List<DocumentChunk> Chunks);

    /// <summary>Lets two callers continue only once both have arrived.</summary>
    private sealed class Barrier
    {
        private readonly TaskCompletionSource _bothArrived = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _arrived;

        public Task ArriveAsync()
        {
            if (Interlocked.Increment(ref _arrived) == 2)
            {
                _bothArrived.SetResult();
            }

            return _bothArrived.Task.WaitAsync(TimeSpan.FromSeconds(30), Cancellation);
        }
    }

    private sealed class FakeEmbedder : ITextEmbedder
    {
        public string Model { get; init; } = EmbeddingIndexerTests.Model;

        public int Calls { get; private set; }

        public Func<Task>? OnFirstCall { get; init; }

        public async Task<IReadOnlyList<ReadOnlyMemory<float>>> EmbedAsync(IReadOnlyList<string> texts, CancellationToken cancellationToken)
        {
            if (Calls++ == 0 && OnFirstCall is not null)
            {
                await OnFirstCall();
            }

            return [.. texts.Select(text => new ReadOnlyMemory<float>(VectorFor(text)))];
        }

        /// <summary>A vector that depends on the text, so a mixed-up order is noticed.</summary>
        public static float[] VectorFor(string text)
        {
            var vector = new float[1536];
            for (var i = 0; i < text.Length; i++)
            {
                vector[i] = text[i];
            }

            return vector;
        }
    }
}
