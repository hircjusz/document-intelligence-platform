using DocumentIntelligence.Application;
using DocumentIntelligence.Infrastructure;

namespace DocumentIntelligence.Worker.Ocr;

/// <summary>Service registration of the OCR worker, shared by Program and the integration tests.</summary>
public static class WorkerHost
{
    public static IServiceCollection AddOcrWorker(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddApplication();
        services.AddDocumentProcessing();
        services.AddInfrastructure(configuration);
        services.AddProcessingWorker(configuration);
        services.AddHostedService<StuckDocumentSweeper>();
        return services;
    }
}
