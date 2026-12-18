namespace DocumentIntelligence.Infrastructure.Storage;

/// <summary>Configuration section <c>Storage:Blob</c>.</summary>
public sealed class BlobStorageOptions
{
    public const string SectionName = "Storage:Blob";

    /// <summary>Local only: <c>UseDevelopmentStorage=true</c> for Azurite.</summary>
    public string? ConnectionString { get; set; }

    /// <summary>Azure: the Blob service endpoint, for example https://account.blob.core.windows.net.</summary>
    public Uri? ServiceUri { get; set; }

    /// <summary>Azure: client ID of the app's user-assigned managed identity.</summary>
    public string? ManagedIdentityClientId { get; set; }

    /// <summary>Private container that holds the original files.</summary>
    public string ContainerName { get; set; } = "documents";

    /// <summary>
    /// Creates the container on first use. On by default with a connection string (Azurite starts
    /// empty); in Azure, Terraform creates it and the app's role does not allow creating containers.
    /// </summary>
    public bool? CreateContainerIfMissing { get; set; }
}
