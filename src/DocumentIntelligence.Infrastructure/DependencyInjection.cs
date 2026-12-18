using Azure.Messaging.ServiceBus;
using DocumentIntelligence.Application.Categories;
using DocumentIntelligence.Application.Documents;
using DocumentIntelligence.Application.Documents.Upload;
using DocumentIntelligence.Application.Search;
using DocumentIntelligence.Infrastructure.Azure;
using DocumentIntelligence.Infrastructure.Messaging;
using DocumentIntelligence.Infrastructure.Outbox;
using DocumentIntelligence.Infrastructure.Persistence;
using DocumentIntelligence.Infrastructure.Persistence.Repositories;
using DocumentIntelligence.Infrastructure.Search;
using DocumentIntelligence.Infrastructure.Storage;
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
            options.UseSqlServer(SqlOptions.ResolveConnectionString(configuration).ConnectionString));
        services.AddScoped<IDocumentRepository, DocumentRepository>();
        services.AddScoped<IDocumentReader, DocumentReader>();
        services.AddScoped<ICategoryRepository, CategoryRepository>();
        services.AddScoped<ISearchIndex, SqlFullTextSearchIndex>();
        services.AddScoped<IUploadIdempotency, UploadIdempotency>();
        services.AddScoped<IProcessingRequests, EfProcessingRequests>();
        services.AddScoped<IUnitOfWork, EfUnitOfWork>();
        services.AddSingleton<OutboxSignal>();

        services.Configure<BlobStorageOptions>(configuration.GetSection(BlobStorageOptions.SectionName));
        services.AddSingleton<IDocumentFileStore>(sp =>
        {
            var options = sp.GetRequiredService<IOptions<BlobStorageOptions>>().Value;
            var (container, mode) = BlobContainerFactory.Create(options);
            return new BlobDocumentFileStore(
                container,
                options.CreateContainerIfMissing ?? mode == ConnectionMode.ConnectionString);
        });

        services.Configure<ServiceBusOptions>(configuration.GetSection(ServiceBusOptions.SectionName));
        services.AddSingleton(sp => ServiceBusClientFactory.Create(sp.GetRequiredService<IOptions<ServiceBusOptions>>().Value).Client);
        services.AddSingleton<IProcessingQueue>(sp => new ServiceBusProcessingQueue(
            sp.GetRequiredService<ServiceBusClient>().CreateSender(sp.GetRequiredService<IOptions<ServiceBusOptions>>().Value.QueueName)));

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
}
