using Azure.Messaging.ServiceBus;
using DocumentIntelligence.Application.Categories;
using DocumentIntelligence.Application.Chats;
using DocumentIntelligence.Application.Documents;
using DocumentIntelligence.Application.Documents.Processing;
using DocumentIntelligence.Application.Documents.Upload;
using DocumentIntelligence.Application.Questions;
using DocumentIntelligence.Application.Search;
using DocumentIntelligence.Infrastructure.Azure;
using DocumentIntelligence.Infrastructure.Chats;
using DocumentIntelligence.Infrastructure.Embeddings;
using DocumentIntelligence.Infrastructure.Health;
using DocumentIntelligence.Infrastructure.Messaging;
using DocumentIntelligence.Infrastructure.Outbox;
using DocumentIntelligence.Infrastructure.Persistence;
using DocumentIntelligence.Infrastructure.Persistence.Repositories;
using DocumentIntelligence.Infrastructure.Questions;
using DocumentIntelligence.Infrastructure.Search;
using DocumentIntelligence.Infrastructure.Storage;
using DocumentIntelligence.Infrastructure.TextExtraction;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace DocumentIntelligence.Infrastructure;

/// <summary>
/// Registers the adapters. Each one is configured lazily, on first use, so a host starts even when
/// a service it does not use yet is not configured.
/// </summary>
public static class DependencyInjection
{
    public const string ConnectionStringName = SqlOptions.ConnectionStringName;

    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        services.TryAddSingleton(TimeProvider.System);

        services.AddDbContext<DocumentIntelligenceDbContext>(options =>
        {
            var (connectionString, mode) = SqlOptions.ResolveConnectionString(configuration);
            options.UseSqlServer(connectionString, sql =>
            {
                // Azure SQL: retry transient errors such as 40613 "database not currently
                // available" while a paused serverless database resumes.
                if (mode == ConnectionMode.ManagedIdentity)
                {
                    sql.EnableRetryOnFailure(maxRetryCount: 6, maxRetryDelay: TimeSpan.FromSeconds(15), errorNumbersToAdd: null);
                }
            });
        });
        services.AddScoped<IDocumentRepository, DocumentRepository>();
        services.AddScoped<IDocumentReader, DocumentReader>();
        services.AddScoped<ICategoryRepository, CategoryRepository>();
        services.AddScoped<ISearchIndex, SqlFullTextSearchIndex>();
        services.AddScoped<ISemanticSearchIndex, SqlSemanticSearchIndex>();
        services.AddScoped<IPassageSearch, SqlPassageSearch>();
        services.AddScoped<IUploadIdempotency, UploadIdempotency>();
        services.AddScoped<IProcessingRequests, EfProcessingRequests>();
        services.AddScoped<IUnitOfWork, EfUnitOfWork>();
        services.AddSingleton<OutboxSignal>();

        services.Configure<BlobStorageOptions>(configuration.GetSection(BlobStorageOptions.SectionName));
        services.AddSingleton(sp =>
        {
            var options = sp.GetRequiredService<IOptions<BlobStorageOptions>>().Value;
            var (container, mode) = BlobContainerFactory.Create(options);
            return new BlobDocumentFileStore(
                container,
                options.CreateContainerIfMissing ?? mode == ConnectionMode.ConnectionString);
        });
        services.AddSingleton<IDocumentFileStore>(sp => sp.GetRequiredService<BlobDocumentFileStore>());

        services.Configure<ServiceBusOptions>(configuration.GetSection(ServiceBusOptions.SectionName));
        services.AddSingleton(sp => ServiceBusClientFactory.Create(sp.GetRequiredService<IOptions<ServiceBusOptions>>().Value).Client);
        services.AddSingleton<IProcessingQueue>(sp => new ServiceBusProcessingQueue(
            sp.GetRequiredService<ServiceBusClient>().CreateSender(sp.GetRequiredService<IOptions<ServiceBusOptions>>().Value.QueueName)));

        // Optional (SRCH-8): without an endpoint there is no ITextEmbedder and search by meaning is off.
        if (EmbeddingOptions.Read(configuration) is { } embeddings)
        {
            services.AddSingleton<ITextEmbedder>(_ => OpenAiTextEmbedder.Create(embeddings));
            // Questions need the embeddings too, and the chat model is in the same account.
            if (configuration["Answers:Model"] is { Length: > 0 } answerModel)
            {
                services.AddSingleton<IAnswerWriter>(_ => OpenAiAnswerWriter.Create(embeddings, answerModel));

                // Chats also need a place to be kept (ADR 0020).
                if (CosmosChatOptions.Read(configuration) is { } chats)
                {
                    services.AddSingleton<IChatAgent>(_ => DocumentChatAgent.Create(embeddings, answerModel));
                    services.AddSingleton<IChatStore>(_ => CosmosChatStore.Create(chats));
                }
            }
        }

        // Readiness (NFR-OPS-3). The Service Bus queue has no check here: with send-only rights the
        // API cannot probe it, and the outbox keeps messages until the queue is back.
        services.AddHealthChecks()
            .AddCheck<DatabaseHealthCheck>(HealthCheckNames.Database, timeout: HealthCheckNames.Timeout)
            .AddCheck<BlobStorageHealthCheck>(HealthCheckNames.BlobStorage, timeout: HealthCheckNames.Timeout);

        return services;
    }

    /// <summary>
    /// Adds the background service that sends outbox messages to the queue (the API host).
    /// It does nothing when <c>Outbox:Enabled</c> is false.
    /// </summary>
    public static IServiceCollection AddOutboxDispatcher(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var section = configuration.GetSection(OutboxOptions.SectionName);
        services.Configure<OutboxOptions>(section);
        if (section.Get<OutboxOptions>()?.Enabled ?? true)
        {
            services.AddHostedService<OutboxDispatcher>();
        }

        return services;
    }

    /// <summary>
    /// Adds what the OCR worker host needs besides <see cref="AddInfrastructure"/>: the default text
    /// extractor (Poppler and Tesseract command-line tools, ADR 0013), the processing rules and the
    /// consumer of the processing queue. With embeddings configured it also embeds processed pages.
    /// </summary>
    public static IServiceCollection AddProcessingWorker(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        services.Configure<ProcessingOptions>(configuration.GetSection(ProcessingOptions.SectionName));
        services.Configure<TextExtractionOptions>(configuration.GetSection(TextExtractionOptions.SectionName));
        services.Configure<QueueConsumerOptions>(configuration.GetSection(QueueConsumerOptions.SectionName));
        services.AddSingleton<IProcessRunner, ProcessRunner>();
        services.AddSingleton<ITextExtractor, CommandLineTextExtractor>();
        services.AddSingleton<ProcessingQueueState>();
        services.AddHostedService<ProcessingQueueConsumer>();
        if (EmbeddingOptions.Read(configuration) is not null)
        {
            services.AddHostedService<EmbeddingIndexer>();
        }

        services.AddHealthChecks()
            .AddCheck<ProcessingQueueHealthCheck>(HealthCheckNames.ProcessingQueue, timeout: HealthCheckNames.Timeout);
        return services;
    }
}
