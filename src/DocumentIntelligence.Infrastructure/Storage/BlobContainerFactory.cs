using Azure.Storage.Blobs;
using DocumentIntelligence.Infrastructure.Azure;

namespace DocumentIntelligence.Infrastructure.Storage;

internal static class BlobContainerFactory
{
    public static (BlobContainerClient Client, ConnectionMode Mode) Create(BlobStorageOptions options)
    {
        var mode = AzureCredentials.Resolve(
            "Blob Storage",
            options.ConnectionString,
            options.ServiceUri?.ToString(),
            options.ManagedIdentityClientId,
            $"{BlobStorageOptions.SectionName}:{nameof(BlobStorageOptions.ConnectionString)}",
            $"{BlobStorageOptions.SectionName}:{nameof(BlobStorageOptions.ServiceUri)}",
            $"{BlobStorageOptions.SectionName}:{nameof(BlobStorageOptions.ManagedIdentityClientId)}");

        var service = mode == ConnectionMode.ConnectionString
            ? new BlobServiceClient(options.ConnectionString)
            : new BlobServiceClient(options.ServiceUri, AzureCredentials.Create(options.ManagedIdentityClientId!));

        return (service.GetBlobContainerClient(options.ContainerName), mode);
    }
}
