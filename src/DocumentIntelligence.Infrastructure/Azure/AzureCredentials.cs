using Azure.Core;
using Azure.Identity;

namespace DocumentIntelligence.Infrastructure.Azure;

/// <summary>How an adapter connects to its Azure service (ADR 0012).</summary>
internal enum ConnectionMode
{
    /// <summary>A connection string: the local emulators (Azurite, Service Bus emulator, SQL container).</summary>
    ConnectionString,

    /// <summary>An endpoint plus the app's user-assigned managed identity: Azure.</summary>
    ManagedIdentity,
}

/// <summary>
/// Chooses the connection mode from configuration and creates the token credential for Azure.
/// A connection string wins when one is set; otherwise an endpoint and the managed identity's
/// client ID are required. The client ID is passed explicitly, so no credential chain is probed.
/// </summary>
internal static class AzureCredentials
{
    public static ConnectionMode Resolve(
        string service,
        string? connectionString,
        string? endpoint,
        string? managedIdentityClientId,
        string connectionStringKey,
        string endpointKey,
        string managedIdentityClientIdKey)
    {
        if (!string.IsNullOrWhiteSpace(connectionString))
        {
            return ConnectionMode.ConnectionString;
        }

        if (!string.IsNullOrWhiteSpace(endpoint) && !string.IsNullOrWhiteSpace(managedIdentityClientId))
        {
            return ConnectionMode.ManagedIdentity;
        }

        throw new InvalidOperationException(
            $"{service} is not configured. Set {connectionStringKey} for a local emulator, " +
            $"or {endpointKey} and {managedIdentityClientIdKey} for Azure.");
    }

    public static TokenCredential Create(string managedIdentityClientId) =>
        new ManagedIdentityCredential(ManagedIdentityId.FromUserAssignedClientId(managedIdentityClientId));
}
