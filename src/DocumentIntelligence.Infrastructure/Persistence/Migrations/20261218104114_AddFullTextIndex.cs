using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DocumentIntelligence.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Full-text catalog and index on the page text (ADR 0003, SRCH-3).
    /// Full-text DDL cannot run inside a user transaction, hence suppressTransaction.
    /// The catalog is accent-insensitive, which also folds "ł" (diacritics spike, Stage 1 task 3);
    /// the index uses the Polish word breaker (LCID 1045) and no stoplist, so any phrase,
    /// including short words, can be found.
    /// </summary>
    public partial class AddFullTextIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                IF NOT EXISTS (SELECT 1 FROM sys.fulltext_catalogs WHERE name = N'DocumentIntelligenceCatalog')
                    CREATE FULLTEXT CATALOG DocumentIntelligenceCatalog WITH ACCENT_SENSITIVITY = OFF;
                """,
                suppressTransaction: true);

            migrationBuilder.Sql(
                """
                IF NOT EXISTS (SELECT 1 FROM sys.fulltext_indexes WHERE object_id = OBJECT_ID(N'dbo.DocumentPages'))
                    CREATE FULLTEXT INDEX ON dbo.DocumentPages (Text LANGUAGE 1045)
                        KEY INDEX PK_DocumentPages
                        ON DocumentIntelligenceCatalog
                        WITH CHANGE_TRACKING = AUTO, STOPLIST = OFF;
                """,
                suppressTransaction: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                IF EXISTS (SELECT 1 FROM sys.fulltext_indexes WHERE object_id = OBJECT_ID(N'dbo.DocumentPages'))
                    DROP FULLTEXT INDEX ON dbo.DocumentPages;
                """,
                suppressTransaction: true);

            migrationBuilder.Sql(
                """
                IF EXISTS (SELECT 1 FROM sys.fulltext_catalogs WHERE name = N'DocumentIntelligenceCatalog')
                    DROP FULLTEXT CATALOG DocumentIntelligenceCatalog;
                """,
                suppressTransaction: true);
        }
    }
}
