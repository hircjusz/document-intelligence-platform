using DocumentIntelligence.Application.Categories;
using DocumentIntelligence.Application.Documents;
using DocumentIntelligence.Application.Search;
using DocumentIntelligence.Infrastructure.Persistence;
using DocumentIntelligence.Infrastructure.Persistence.Repositories;
using DocumentIntelligence.Infrastructure.Search;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace DocumentIntelligence.Infrastructure;

public static class DependencyInjection
{
    public const string ConnectionStringName = "DocumentIntelligence";

    /// <summary>
    /// Registers the SQL Server adapters. The connection string comes from
    /// ConnectionStrings:DocumentIntelligence (user secrets or environment variables locally).
    /// </summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddDbContext<DocumentIntelligenceDbContext>(options =>
            options.UseSqlServer(
                configuration.GetConnectionString(ConnectionStringName)
                ?? throw new InvalidOperationException($"Connection string '{ConnectionStringName}' is not configured.")));

        services.AddScoped<IUnitOfWork, EfUnitOfWork>();
        services.AddScoped<IDocumentRepository, DocumentRepository>();
        services.AddScoped<IDocumentReader, DocumentReader>();
        services.AddScoped<ICategoryRepository, CategoryRepository>();
        services.AddScoped<ISearchIndex, SqlFullTextSearchIndex>();

        // Until Stage 1 task 4 adds the Blob Storage and outbox adapters (see PendingAdapters.cs).
        services.TryAddScoped<IDocumentFileStore, PendingDocumentFileStore>();
        services.TryAddScoped<IProcessingRequests, PendingProcessingRequests>();
        return services;
    }
}
