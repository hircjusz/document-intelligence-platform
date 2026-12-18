using DocumentIntelligence.Domain.Categories;
using DocumentIntelligence.Domain.Documents;
using Microsoft.EntityFrameworkCore;

namespace DocumentIntelligence.IntegrationTests.Persistence;

[Collection(SqlServerTestGroup.Name)]
public sealed class DatabaseSchemaTests(SqlServerDatabase database)
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Migrations_seed_the_built_in_categories_with_their_keywords()
    {
        database.SkipIfUnavailable();
        await using var context = database.CreateContext();

        var categories = await context.Categories.AsNoTracking().ToListAsync(Cancellation);

        Assert.Superset(
            new HashSet<string> { "Invoices", "Contracts", "Court filings", "HR documents", "Other" },
            categories.Select(c => c.Name).ToHashSet());
        var other = Assert.Single(categories, c => c.Id == Category.OtherId);
        Assert.True(other.IsBuiltIn);
        Assert.Contains("termin płatności", categories.Single(c => c.Name == "Invoices").Keywords);
    }

    [Fact]
    public async Task Category_names_are_unique_regardless_of_case()
    {
        database.SkipIfUnavailable();
        await using var context = database.CreateContext();

        context.Categories.Add(Category.Create(Guid.NewGuid(), "invoices", []));

        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync(Cancellation));
    }

    [Fact]
    public async Task A_completed_document_round_trips_with_pages_tags_and_category()
    {
        database.SkipIfUnavailable();
        var document = TestDocuments.Completed("Strona pierwsza", "Strona druga");
        document.ApplyAutomaticCategory(Category.OtherId, 0.25);
        await using (var context = database.CreateContext())
        {
            context.Documents.Add(document);
            await context.SaveChangesAsync(Cancellation);
        }

        await using var readContext = database.CreateContext();
        var loaded = await readContext.Documents
            .Include(d => d.Pages)
            .SingleAsync(d => d.Id == document.Id, Cancellation);

        Assert.Equal(DocumentStatus.Completed, loaded.Status);
        Assert.Equal(["test"], loaded.Tags);
        Assert.Equal(CategorySource.Automatic, loaded.CategorySource);
        Assert.Equal(0.25, loaded.CategoryConfidence);
        Assert.Equal(["Strona pierwsza", "Strona druga"], loaded.Pages.OrderBy(p => p.PageNumber).Select(p => p.Text));
    }

    [Fact]
    public async Task Reprocessing_leaves_exactly_one_set_of_pages()
    {
        database.SkipIfUnavailable();
        var document = TestDocuments.Completed("one", "two", "three");
        await using (var context = database.CreateContext())
        {
            context.Documents.Add(document);
            await context.SaveChangesAsync(Cancellation);
        }

        await using (var context = database.CreateContext())
        {
            var loaded = await context.Documents.Include(d => d.Pages).SingleAsync(d => d.Id == document.Id, Cancellation);
            loaded.Reprocess();
            loaded.StartProcessing(Guid.NewGuid(), TestDocuments.Now);
            loaded.Complete(["first again", "second again"], TestDocuments.Now);
            await context.SaveChangesAsync(Cancellation);
        }

        await using var readContext = database.CreateContext();
        var pages = await readContext.DocumentPages
            .Where(p => p.DocumentId == document.Id)
            .OrderBy(p => p.PageNumber)
            .Select(p => p.Text)
            .ToListAsync(Cancellation);
        Assert.Equal(["first again", "second again"], pages);
    }

    [Fact]
    public async Task Soft_deleted_documents_are_hidden_from_queries()
    {
        database.SkipIfUnavailable();
        var document = TestDocuments.Queued();
        document.Delete(TestDocuments.Now);
        await using (var context = database.CreateContext())
        {
            context.Documents.Add(document);
            await context.SaveChangesAsync(Cancellation);
        }

        await using var readContext = database.CreateContext();
        Assert.False(await readContext.Documents.AnyAsync(d => d.Id == document.Id, Cancellation));
        Assert.True(await readContext.Documents.IgnoreQueryFilters().AnyAsync(d => d.Id == document.Id, Cancellation));
    }
}
