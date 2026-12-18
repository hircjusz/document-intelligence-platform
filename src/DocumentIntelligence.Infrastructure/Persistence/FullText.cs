namespace DocumentIntelligence.Infrastructure.Persistence;

/// <summary>
/// Names and settings of the SQL Server full-text objects created by the migrations (ADR 0003).
/// </summary>
public static class FullText
{
    public const string CatalogName = "DocumentIntelligenceCatalog";

    /// <summary>LCID of the Polish word breaker and stemmer.</summary>
    public const int PolishLanguage = 1045;

    /// <summary>The column the full-text index covers: diacritic-folded page text (SRCH-3).</summary>
    public const string IndexedColumn = "FoldedText";
}
