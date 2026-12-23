using System.Collections.Concurrent;
using DocumentIntelligence.Application.Chats;
using DocumentIntelligence.Application.Documents;
using DocumentIntelligence.Application.Questions;
using DocumentIntelligence.Application.Search;
using DocumentIntelligence.Domain.Categories;
using DocumentIntelligence.Domain.Documents;
using DocumentIntelligence.Infrastructure;
using DocumentIntelligence.Infrastructure.Embeddings;
using DocumentIntelligence.IntegrationTests.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.SqlTypes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DocumentIntelligence.IntegrationTests.Api;

/// <summary>
/// The API host on the throw-away test database. Blob storage and the processing outbox
/// are replaced by in-memory fakes, so these tests need only SQL Server.
/// </summary>
public sealed class ApiTestHost(SqlServerDatabase database) : WebApplicationFactory<Program>
{
    public FakeFileStore Files { get; } = new();

    public FakeProcessingRequests ProcessingRequests { get; } = new();

    public SqlServerDatabase Database => database;

    /// <summary>Null leaves search by meaning off, as without an embedding service.</summary>
    public ITextEmbedder? Embedder { get; init; }

    /// <summary>Null leaves questions off, as without an answering service.</summary>
    public IAnswerWriter? AnswerWriter { get; init; }

    /// <summary>Null leaves the chat off, like a missing <see cref="ChatStore"/>.</summary>
    public IChatAgent? ChatAgent { get; init; }

    public IChatStore? ChatStore { get; init; }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting($"ConnectionStrings:{DependencyInjection.ConnectionStringName}", database.ConnectionString);
        builder.UseSetting("Outbox:Enabled", "false");
        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<IDocumentFileStore>(Files);
            services.AddSingleton<IProcessingRequests>(ProcessingRequests);
            if (Embedder is not null)
            {
                services.AddSingleton(Embedder);
            }

            if (AnswerWriter is not null)
            {
                services.AddSingleton(AnswerWriter);
            }

            if (ChatAgent is not null)
            {
                services.AddSingleton(ChatAgent);
            }

            if (ChatStore is not null)
            {
                services.AddSingleton(ChatStore);
            }
        });
    }

    public async Task<Document> SaveAsync(Document document)
    {
        await using var context = database.CreateContext();
        context.Documents.Add(document);
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        return document;
    }

    public async Task<Category> SaveAsync(Category category)
    {
        await using var context = database.CreateContext();
        context.Categories.Add(category);
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        return category;
    }

    /// <summary>
    /// Saves the document with one chunk per page, as close to every query as given (0 to 1).
    /// Pages beyond the given numbers stay without an embedding.
    /// </summary>
    public async Task<Document> SaveEmbeddedAsync(Document document, string model, params float[] closeness)
    {
        await SaveAsync(document);
        await using var context = database.CreateContext();
        var pages = await context.DocumentPages
            .Where(p => p.DocumentId == document.Id)
            .OrderBy(p => p.PageNumber)
            .ToListAsync(TestContext.Current.CancellationToken);
        foreach (var (page, cosine) in pages.Zip(closeness))
        {
            context.Entry(page).Property("EmbeddingModel").CurrentValue = model;
            context.DocumentChunks.Add(new DocumentChunk
            {
                PageId = page.Id,
                Number = 1,
                Start = 0,
                Length = page.Text.Length,
                Embedding = new SqlVector<float>(FakeEmbedder.Vector(cosine)),
            });
        }

        await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        return document;
    }

    /// <summary>A category with a unique name, so a test can filter on its own documents.</summary>
    public Task<Category> NewCategoryAsync() =>
        SaveAsync(Category.Create(Guid.NewGuid(), "Test " + Guid.NewGuid().ToString("N")[..8], []));

    public sealed class FakeFileStore : IDocumentFileStore
    {
        private readonly ConcurrentDictionary<Guid, byte[]> _files = new();

        public void Put(Guid documentId, byte[] content) => _files[documentId] = content;

        public Task<Stream?> OpenReadAsync(Guid documentId, CancellationToken cancellationToken) =>
            Task.FromResult<Stream?>(_files.TryGetValue(documentId, out var content) ? new MemoryStream(content) : null);

        public async Task SaveAsync(Guid documentId, Stream content, string contentType, CancellationToken cancellationToken)
        {
            using var buffer = new MemoryStream();
            await content.CopyToAsync(buffer, cancellationToken);
            _files[documentId] = buffer.ToArray();
        }

        public Task DeleteAsync(Guid documentId, CancellationToken cancellationToken)
        {
            _files.TryRemove(documentId, out _);
            return Task.CompletedTask;
        }
    }

    public sealed class FakeProcessingRequests : IProcessingRequests
    {
        public ConcurrentBag<Guid> Requested { get; } = [];

        public void Request(Guid documentId) => Requested.Add(documentId);
    }
}
