using DocumentIntelligence.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace DocumentIntelligence.IntegrationTests.Persistence;

/// <summary>
/// A throw-away database on the Docker Compose SQL Server (with Full-Text Search), migrated
/// with the real EF Core migrations. Set DOCINTEL_TEST_SQL to a server connection string
/// (no Database) to run these tests; without it they are skipped, unless
/// DOCINTEL_REQUIRE_SQL=true, which turns the skip into a failure (CI does this).
/// </summary>
public sealed class SqlServerDatabase : IAsyncLifetime
{
    public const string ConnectionVariable = "DOCINTEL_TEST_SQL";
    public const string RequireVariable = "DOCINTEL_REQUIRE_SQL";

    private readonly string? _serverConnectionString = Environment.GetEnvironmentVariable(ConnectionVariable);
    private readonly string _databaseName = $"DocumentIntelligence_Test_{Guid.NewGuid():N}";

    public bool IsAvailable => !string.IsNullOrWhiteSpace(_serverConnectionString);

    public string ConnectionString => new SqlConnectionStringBuilder(RequireServer())
    {
        InitialCatalog = _databaseName,
    }.ConnectionString;

    /// <summary>Skips the calling test when no SQL Server is configured (or fails it when one is required).</summary>
    public void SkipIfUnavailable()
    {
        if (IsAvailable)
        {
            return;
        }

        if (string.Equals(Environment.GetEnvironmentVariable(RequireVariable), "true", StringComparison.OrdinalIgnoreCase))
        {
            Assert.Fail($"{RequireVariable}=true but {ConnectionVariable} is not set.");
        }

        Assert.Skip($"Set {ConnectionVariable} to run tests against SQL Server (see CLAUDE.md, Local stack).");
    }

    public DocumentIntelligenceDbContext CreateContext() => new(
        new DbContextOptionsBuilder<DocumentIntelligenceDbContext>()
            .UseSqlServer(ConnectionString)
            .Options);

    public async ValueTask InitializeAsync()
    {
        if (!IsAvailable)
        {
            return;
        }

        await using var context = CreateContext();
        await context.Database.MigrateAsync();
    }

    public async ValueTask DisposeAsync()
    {
        if (!IsAvailable)
        {
            return;
        }

        SqlConnection.ClearAllPools();
        await using var connection = new SqlConnection(RequireServer());
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
#pragma warning disable CA2100 // The name is generated above, not user input.
        command.CommandText =
            $"IF DB_ID(N'{_databaseName}') IS NOT NULL BEGIN " +
            $"ALTER DATABASE [{_databaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; " +
            $"DROP DATABASE [{_databaseName}]; END";
#pragma warning restore CA2100
        await command.ExecuteNonQueryAsync();
    }

    private string RequireServer() =>
        _serverConnectionString ?? throw new InvalidOperationException($"{ConnectionVariable} is not set.");
}

[CollectionDefinition(Name)]
public sealed class SqlServerTestGroup : ICollectionFixture<SqlServerDatabase>
{
    public const string Name = "SQL Server";
}
