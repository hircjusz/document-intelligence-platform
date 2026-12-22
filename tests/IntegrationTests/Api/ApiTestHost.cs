using System.Collections.Concurrent;
using DocumentIntelligence.Application.Documents;
using DocumentIntelligence.Application.Search;
using DocumentIntelligence.Domain.Categories;
using DocumentIntelligence.Domain.Documents;
using DocumentIntelligence.Infrastructure;
using DocumentIntelligence.IntegrationTests.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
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
