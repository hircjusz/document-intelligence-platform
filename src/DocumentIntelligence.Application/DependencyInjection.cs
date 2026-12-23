using DocumentIntelligence.Application.Categories;
using DocumentIntelligence.Application.Chats;
using DocumentIntelligence.Application.Classification;
using DocumentIntelligence.Application.Documents;
using DocumentIntelligence.Application.Documents.Processing;
using DocumentIntelligence.Application.Questions;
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
        services.AddScoped<SemanticSearchService>();
        services.AddScoped<QuestionService>();
        services.AddScoped<ChatService>();
        services.AddScoped<CategoryService>();
        return services;
    }

    /// <summary>
    /// Registers the processing use cases for a worker host. The host also needs a
    /// <see cref="ITextExtractor"/> and the Infrastructure adapters. The keyword classifier is the
    /// default <see cref="IDocumentClassifier"/>; a host may register another one first.
    /// </summary>
    public static IServiceCollection AddDocumentProcessing(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddOptions<ProcessingOptions>();
        services.TryAddScoped<IDocumentClassifier, KeywordDocumentClassifier>();
        services.AddScoped<ProcessDocumentHandler>();
        services.AddScoped<FailStuckDocuments>();
        return services;
    }
}
