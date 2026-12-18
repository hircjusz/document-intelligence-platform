using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace DocumentIntelligence.Infrastructure.Persistence;

/// <summary>
/// Lets `dotnet ef` build the context without a host. `migrations add` never connects;
/// for `database update`, pass `--connection` or set ConnectionStrings__DocumentIntelligence.
/// </summary>
internal sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<DocumentIntelligenceDbContext>
{
    public DocumentIntelligenceDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__DocumentIntelligence")
            ?? "Server=localhost,1433;Database=DocumentIntelligence;Encrypt=True;TrustServerCertificate=True";

        var options = new DbContextOptionsBuilder<DocumentIntelligenceDbContext>()
            .UseSqlServer(connectionString)
            .Options;

        return new DocumentIntelligenceDbContext(options);
    }
}
