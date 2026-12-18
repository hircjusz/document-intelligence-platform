using Azure.Messaging.ServiceBus;
using DocumentIntelligence.Infrastructure.Azure;

namespace DocumentIntelligence.Infrastructure.Messaging;

internal static class ServiceBusClientFactory
{
    public static (ServiceBusClient Client, ConnectionMode Mode) Create(ServiceBusOptions options)
    {
        var mode = AzureCredentials.Resolve(
            "Service Bus",
            options.ConnectionString,
            options.FullyQualifiedNamespace,
            options.ManagedIdentityClientId,
            $"{ServiceBusOptions.SectionName}:{nameof(ServiceBusOptions.ConnectionString)}",
            $"{ServiceBusOptions.SectionName}:{nameof(ServiceBusOptions.FullyQualifiedNamespace)}",
            $"{ServiceBusOptions.SectionName}:{nameof(ServiceBusOptions.ManagedIdentityClientId)}");

        var client = mode == ConnectionMode.ConnectionString
            ? new ServiceBusClient(options.ConnectionString)
            : new ServiceBusClient(options.FullyQualifiedNamespace, AzureCredentials.Create(options.ManagedIdentityClientId!));

        return (client, mode);
    }
}
