namespace DocumentIntelligence.Infrastructure.Messaging;

/// <summary>Configuration section <c>Messaging:ServiceBus</c>.</summary>
public sealed class ServiceBusOptions
{
    public const string SectionName = "Messaging:ServiceBus";

    /// <summary>Local only: the Service Bus emulator connection string (UseDevelopmentEmulator=true).</summary>
    public string? ConnectionString { get; set; }

    /// <summary>Azure: the namespace host name, for example sb-docintel-dev.servicebus.windows.net.</summary>
    public string? FullyQualifiedNamespace { get; set; }

    /// <summary>Azure: client ID of the app's user-assigned managed identity.</summary>
    public string? ManagedIdentityClientId { get; set; }

    public string QueueName { get; set; } = "document-processing";
}
