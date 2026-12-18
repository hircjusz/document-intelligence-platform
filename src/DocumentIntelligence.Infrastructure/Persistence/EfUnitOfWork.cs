using DocumentIntelligence.Application.Common;
using DocumentIntelligence.Application.Documents;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace DocumentIntelligence.Infrastructure.Persistence;

internal sealed class EfUnitOfWork(DocumentIntelligenceDbContext context) : IUnitOfWork
{
    // Cannot insert duplicate key row with unique index / Violation of unique constraint.
    private static readonly int[] _uniqueViolations = [2601, 2627];

    public async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is SqlException sql && _uniqueViolations.Contains(sql.Number))
        {
            throw new ConflictException("The change conflicts with existing data (a name or key is already in use).", exception);
        }
    }
}
