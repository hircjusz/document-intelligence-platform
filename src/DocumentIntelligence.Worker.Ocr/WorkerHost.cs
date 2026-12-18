using DocumentIntelligence.Application;
using DocumentIntelligence.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;

namespace DocumentIntelligence.Worker.Ocr;

/// <summary>Service registration of the OCR worker, shared by Program and the integration tests.</summary>
public static class WorkerHost
{
    /// <summary>Where the health endpoints listen when no address is configured (local runs).</summary>
    public const string DefaultHealthUrl = "http://localhost:5081";

    private static readonly string[] _addressKeys = ["urls", "http_ports", "https_ports"];

    public static IServiceCollection AddOcrWorker(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddApplication();
        services.AddDocumentProcessing();
        services.AddInfrastructure(configuration);
        services.AddProcessingWorker(configuration);
        services.AddHostedService<StuckDocumentSweeper>();
        return services;
    }

    /// <summary>
    /// Local default for the health endpoints: <see cref="DefaultHealthUrl"/>, so the worker does not
    /// take the API's port 5000. A configured address wins: <c>ASPNETCORE_HTTP_PORTS</c> (8080 in
    /// the container image), <c>ASPNETCORE_URLS</c> or <c>--urls</c>.
    /// </summary>
    public static WebApplicationBuilder UseHealthPortWhenNoneConfigured(this WebApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        var configured = _addressKeys.Any(key => !string.IsNullOrWhiteSpace(builder.Configuration[key]));
        if (!configured)
        {
            builder.WebHost.UseUrls(DefaultHealthUrl);
        }

        return builder;
    }
}
