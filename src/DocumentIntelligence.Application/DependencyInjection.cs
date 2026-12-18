using DocumentIntelligence.Application.Categories;
using DocumentIntelligence.Application.Documents;
using DocumentIntelligence.Application.Search;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace DocumentIntelligence.Application;

public static class DependencyInjection
{
    /// <summary>
    /// Registers the use cases. Ports are registered by Infrastructure; <see cref="DocumentContent"/>
    /// and <see cref="ReprocessDocument"/> also need the file store and processing-request adapters.
    /// </summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<DocumentQueries>();
        services.AddScoped<DocumentCommands>();
        services.AddScoped<DocumentContent>();
        services.AddScoped<ReprocessDocument>();
        services.AddScoped<SearchService>();
        services.AddScoped<CategoryService>();
        return services;
    }
}
