using Azure.Identity;
using DocumentIntelligence.Infrastructure.Azure;
using DocumentIntelligence.Infrastructure.Messaging;
using DocumentIntelligence.Infrastructure.Persistence;
using DocumentIntelligence.Infrastructure.Storage;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;

namespace DocumentIntelligence.UnitTests.Infrastructure;

/// <summary>
/// The configuration switch of ADR 0012: a connection string for the local emulators, otherwise an
/// endpoint plus the user-assigned managed identity. Creating the clients does not connect.
/// </summary>
public sealed class AdapterConfigurationTests
{
    private const string ClientId = "00000000-0000-0000-0000-00000000c1d0";
    private const string EmulatorServiceBus =
        "Endpoint=sb://localhost;SharedAccessKeyName=RootManageSharedAccessKey;SharedAccessKey=SAS_KEY_VALUE;UseDevelopmentEmulator=true;";

    [Fact]
    public void Credential_is_a_managed_identity_credential_for_the_given_client_id() =>
        Assert.IsType<ManagedIdentityCredential>(AzureCredentials.Create(ClientId));

    [Fact]
    public void Blob_uses_the_connection_string_when_set_and_creates_the_container()
    {
        var (client, mode) = BlobContainerFactory.Create(new BlobStorageOptions
        {
            ConnectionString = "UseDevelopmentStorage=true",
            ServiceUri = new Uri("https://ignored.blob.core.windows.net"),
            ManagedIdentityClientId = ClientId,
        });

        Assert.Equal(ConnectionMode.ConnectionString, mode);
        Assert.Equal("devstoreaccount1", client.AccountName);
        Assert.Equal("documents", client.Name);
    }

    [Fact]
    public void Blob_uses_the_endpoint_and_managed_identity_without_a_connection_string()
    {
        var (client, mode) = BlobContainerFactory.Create(new BlobStorageOptions
        {
            ServiceUri = new Uri("https://stdocinteldev.blob.core.windows.net"),
            ManagedIdentityClientId = ClientId,
            ContainerName = "originals",
        });

        Assert.Equal(ConnectionMode.ManagedIdentity, mode);
        Assert.Equal(new Uri("https://stdocinteldev.blob.core.windows.net/originals"), client.Uri);
        Assert.False(client.CanGenerateSasUri); // no account key anywhere
    }

    [Fact]
    public async Task Service_bus_uses_the_connection_string_when_set()
    {
        var (client, mode) = ServiceBusClientFactory.Create(new ServiceBusOptions { ConnectionString = EmulatorServiceBus });
        await using var _ = client;

        Assert.Equal(ConnectionMode.ConnectionString, mode);
        Assert.Equal("localhost", client.FullyQualifiedNamespace);
    }

    [Fact]
    public async Task Service_bus_uses_the_namespace_and_managed_identity_without_a_connection_string()
    {
        var (client, mode) = ServiceBusClientFactory.Create(new ServiceBusOptions
        {
            FullyQualifiedNamespace = "sb-docintel-dev.servicebus.windows.net",
            ManagedIdentityClientId = ClientId,
        });
        await using var _ = client;

        Assert.Equal(ConnectionMode.ManagedIdentity, mode);
        Assert.Equal("sb-docintel-dev.servicebus.windows.net", client.FullyQualifiedNamespace);
    }

    [Fact]
    public void Sql_uses_the_connection_string_when_set()
    {
        const string local = "Server=localhost,1433;Database=DocumentIntelligence;User ID=sa;Password=x;TrustServerCertificate=True";
        var configuration = Configuration(new()
        {
            ["ConnectionStrings:DocumentIntelligence"] = local,
            ["Sql:Server"] = "ignored.database.windows.net",
            ["Sql:ManagedIdentityClientId"] = ClientId,
        });

        var (connectionString, mode) = SqlOptions.ResolveConnectionString(configuration);

        Assert.Equal(ConnectionMode.ConnectionString, mode);
        Assert.Equal(local, connectionString);
    }

    [Fact]
    public void Sql_signs_in_with_the_managed_identity_and_no_password_without_a_connection_string()
    {
        var configuration = Configuration(new()
        {
            ["Sql:Server"] = "sql-docintel-dev.database.windows.net",
            ["Sql:ManagedIdentityClientId"] = ClientId,
        });

        var (connectionString, mode) = SqlOptions.ResolveConnectionString(configuration);

        Assert.Equal(ConnectionMode.ManagedIdentity, mode);
        var builder = new SqlConnectionStringBuilder(connectionString);
        Assert.Equal("tcp:sql-docintel-dev.database.windows.net,1433", builder.DataSource);
        Assert.Equal("DocumentIntelligence", builder.InitialCatalog);
        Assert.Equal(SqlAuthenticationMethod.ActiveDirectoryManagedIdentity, builder.Authentication);
        Assert.Equal(ClientId, builder.UserID);
        Assert.Empty(builder.Password);
        Assert.Equal(SqlConnectionEncryptOption.Mandatory, builder.Encrypt);
        // A paused serverless database takes up to a minute to resume (the 15 s default fails).
        Assert.Equal(60, builder.ConnectTimeout);
    }

    [Fact]
    public void Sql_connect_timeout_in_azure_is_configurable()
    {
        var configuration = Configuration(new()
        {
            ["Sql:Server"] = "sql-docintel-dev.database.windows.net",
            ["Sql:ManagedIdentityClientId"] = ClientId,
            ["Sql:ConnectTimeoutSeconds"] = "90",
        });

        var (connectionString, _) = SqlOptions.ResolveConnectionString(configuration);

        Assert.Equal(90, new SqlConnectionStringBuilder(connectionString).ConnectTimeout);
    }

    public static TheoryData<string?, string?> IncompleteAzureSettings => new()
    {
        { null, null },
        { "https://stdocinteldev.blob.core.windows.net", null },
        { null, ClientId },
    };

    [Theory]
    [MemberData(nameof(IncompleteAzureSettings))]
    public void Missing_settings_fail_with_a_message_naming_the_keys(string? endpoint, string? clientId)
    {
        var options = new BlobStorageOptions
        {
            ServiceUri = endpoint is null ? null : new Uri(endpoint),
            ManagedIdentityClientId = clientId,
        };

        var error = Assert.Throws<InvalidOperationException>(() => BlobContainerFactory.Create(options));

        Assert.Contains("Storage:Blob:ConnectionString", error.Message, StringComparison.Ordinal);
        Assert.Contains("Storage:Blob:ManagedIdentityClientId", error.Message, StringComparison.Ordinal);
    }

    private static IConfiguration Configuration(Dictionary<string, string?> values) =>
        new ConfigurationBuilder().AddInMemoryCollection(values).Build();
}
