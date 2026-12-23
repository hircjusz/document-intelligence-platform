using System.Reflection;

namespace DocumentIntelligence.ArchitectureTests;

/// <summary>
/// The production projects and the namespaces that identify them.
/// </summary>
internal static class Layers
{
    public const string Domain = "DocumentIntelligence.Domain";
    public const string Application = "DocumentIntelligence.Application";
    public const string Infrastructure = "DocumentIntelligence.Infrastructure";
    public const string Api = "DocumentIntelligence.Api";
    public const string WorkerOcr = "DocumentIntelligence.Worker.Ocr";
    public const string ServiceDefaults = "DocumentIntelligence.ServiceDefaults";

    public static readonly Assembly DomainAssembly = typeof(Domain.AssemblyMarker).Assembly;
    public static readonly Assembly ApplicationAssembly = typeof(Application.AssemblyMarker).Assembly;
    public static readonly Assembly InfrastructureAssembly = typeof(Infrastructure.AssemblyMarker).Assembly;
    public static readonly Assembly ApiAssembly = typeof(Api.AssemblyMarker).Assembly;
    public static readonly Assembly WorkerOcrAssembly = typeof(Worker.Ocr.AssemblyMarker).Assembly;
    public static readonly Assembly ServiceDefaultsAssembly = typeof(ServiceDefaults.AssemblyMarker).Assembly;

    /// <summary>
    /// Allowed project references between production projects (ADR 0002):
    /// Api / workers -> Application -> Domain; Infrastructure implements Application ports;
    /// Api and workers are composition roots and may reference Infrastructure. ServiceDefaults holds
    /// host wiring shared by the hosts (telemetry, health endpoints) and references no other project.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, string[]> AllowedProjectReferences =
        new Dictionary<string, string[]>
        {
            [Domain] = [],
            [Application] = [Domain],
            [Infrastructure] = [Application, Domain],
            [Api] = [Application, Infrastructure, Domain, ServiceDefaults],
            [WorkerOcr] = [Application, Infrastructure, Domain, ServiceDefaults],
            [ServiceDefaults] = [],
        };

    /// <summary>
    /// Namespaces of engine and vendor SDKs that must stay in Infrastructure (ADR 0008).
    /// </summary>
    public static readonly string[] EngineAndVendorNamespaces =
    [
        "Azure",
        "Microsoft.Agents",
        "Microsoft.Azure",
        "Microsoft.Data.SqlClient",
        "Microsoft.EntityFrameworkCore",
        "Microsoft.Extensions.AI",
        "OpenAI",
        "Tesseract",
    ];
}
