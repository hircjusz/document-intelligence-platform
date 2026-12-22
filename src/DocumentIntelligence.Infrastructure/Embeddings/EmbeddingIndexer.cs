using DocumentIntelligence.Application.Search;
using DocumentIntelligence.Domain.Documents;
using DocumentIntelligence.Infrastructure.Persistence;
using DocumentIntelligence.Infrastructure.Persistence.Configurations;
using Microsoft.Data.SqlTypes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace DocumentIntelligence.Infrastructure.Embeddings;

/// <summary>
/// Embeds every page of a Completed document that has no embeddings of the configured model yet:
/// new, reprocessed and older documents, and all of them after a model change. The database is the
/// work list, so a failed or interrupted pass is simply repeated, and an outage of the embedding
/// service never affects the document. The worker scales to zero; a long backlog continues
/// whenever a new message wakes it up.
/// </summary>
internal sealed partial class EmbeddingIndexer(
    IServiceScopeFactory scopeFactory,
    ITextEmbedder embedder,
    TimeProvider time,
    ILogger<EmbeddingIndexer> logger) : BackgroundService
{
    internal const int PagesPerBatch = 20;

    // 64 chunks of 1,500 characters stay below the service's 300,000 tokens per request even at
    // 3 tokens per character (Polish text has about 0.4).
    private const int ChunksPerRequest = 64;

    private static readonly TimeSpan _pollInterval = TimeSpan.FromSeconds(15);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await IndexPendingAsync(stoppingToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
#pragma warning disable CA1031 // An outage, or a page changed meanwhile, must not stop the worker; the next pass retries.
            catch (Exception e)
#pragma warning restore CA1031
            {
                LogPassFailed(e);
            }

            try
            {
                await Task.Delay(_pollInterval, time, stoppingToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    /// <summary>Embeds batch after batch until no page is left.</summary>
    internal async Task IndexPendingAsync(CancellationToken cancellationToken)
    {
        while (await IndexBatchAsync(cancellationToken).ConfigureAwait(false))
        {
        }
    }

    /// <returns>True when the batch was full and more pages may be waiting.</returns>
    private async Task<bool> IndexBatchAsync(CancellationToken cancellationToken)
    {
        var scope = scopeFactory.CreateAsyncScope();
        await using (scope.ConfigureAwait(false))
        {
            var context = scope.ServiceProvider.GetRequiredService<DocumentIntelligenceDbContext>();

            // Newest first: a document uploaded now does not wait for the backlog.
            var pages = await context.Documents
                .Where(d => d.Status == DocumentStatus.Completed)
                .SelectMany(d => d.Pages)
                .Where(p => EF.Property<string?>(p, DocumentPageConfiguration.EmbeddingModelProperty) != embedder.Model)
                .OrderByDescending(p => p.Id)
                .Take(PagesPerBatch)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);
            if (pages.Count == 0)
            {
                return false;
            }

            var chunks = pages
                .SelectMany(page => PageChunker.Split(page.Text).Select((chunk, index) => (page, chunk, number: index + 1)))
                .ToList();
            var vectors = new List<ReadOnlyMemory<float>>(chunks.Count);
            foreach (var request in chunks.Chunk(ChunksPerRequest))
            {
                vectors.AddRange(await embedder
                    .EmbedAsync([.. request.Select(c => c.page.Text.Substring(c.chunk.Start, c.chunk.Length))], cancellationToken)
                    .ConfigureAwait(false));
            }

            // Chunks of an earlier model, their replacements and the page marker commit together.
            var pageIds = pages.Select(p => p.Id).ToList();
            context.DocumentChunks.RemoveRange(await context.DocumentChunks
                .Where(c => pageIds.Contains(c.PageId))
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false));
            context.DocumentChunks.AddRange(chunks.Zip(vectors, (c, vector) => new DocumentChunk
            {
                PageId = c.page.Id,
                Number = c.number,
                Start = c.chunk.Start,
                Length = c.chunk.Length,
                Embedding = new SqlVector<float>(vector),
            }));
            foreach (var page in pages)
            {
                context.Entry(page).Property(DocumentPageConfiguration.EmbeddingModelProperty).CurrentValue = embedder.Model;
            }

            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            LogIndexed(pages.Count, chunks.Count);
            return pages.Count == PagesPerBatch;
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Embedded {Pages} pages in {Chunks} chunks")]
    private partial void LogIndexed(int pages, int chunks);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Embedding pass failed; retrying after the poll interval")]
    private partial void LogPassFailed(Exception exception);
}
