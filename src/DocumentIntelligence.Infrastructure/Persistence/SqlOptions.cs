using DocumentIntelligence.Infrastructure.Azure;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;

namespace DocumentIntelligence.Infrastructure.Persistence;

/// <summary>
/// Configuration section <c>Sql</c>, used in Azure. Locally, the connection string
/// <c>ConnectionStrings:DocumentIntelligence</c> (SQL container) takes precedence.
/// </summary>
public sealed class SqlOptions
{
    public const string SectionName = "Sql";
    public const string ConnectionStringName = "DocumentIntelligence";

    /// <summary>Logical server host name, for example sql-docintel-dev.database.windows.net.</summary>
    public string? Server { get; set; }

    public string Database { get; set; } = "DocumentIntelligence";

    /// <summary>Client ID of the app's user-assigned managed identity.</summary>
    public string? ManagedIdentityClientId { get; set; }

    /// <summary>
    /// Returns the connection string to use: the configured one, or one that signs in to Azure SQL
    /// with the managed identity (Entra-only authentication, no password; ADR 0012).
    /// </summary>
    internal static (string ConnectionString, ConnectionMode Mode) ResolveConnectionString(IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString(ConnectionStringName);
        var options = configuration.GetSection(SectionName).Get<SqlOptions>() ?? new SqlOptions();

        var mode = AzureCredentials.Resolve(
            "Azure SQL",
            connectionString,
            options.Server,
            options.ManagedIdentityClientId,
            $"ConnectionStrings:{ConnectionStringName}",
            $"{SectionName}:{nameof(Server)}",
            $"{SectionName}:{nameof(ManagedIdentityClientId)}");

        if (mode == ConnectionMode.ConnectionString)
        {
            return (connectionString!, mode);
        }

        var builder = new SqlConnectionStringBuilder
        {
            DataSource = $"tcp:{options.Server},1433",
            InitialCatalog = options.Database,
            Authentication = SqlAuthenticationMethod.ActiveDirectoryManagedIdentity,
            UserID = options.ManagedIdentityClientId,
            Encrypt = SqlConnectionEncryptOption.Mandatory,
            TrustServerCertificate = false,
        };

        return (builder.ConnectionString, mode);
    }
}
