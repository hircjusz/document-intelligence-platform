using DocumentIntelligence.Domain.Categories;

namespace DocumentIntelligence.Infrastructure.Persistence.Configurations;

/// <summary>
/// Categories present in a fresh database (CAT-4), with the keywords from the accepted mockup.
/// IDs are fixed so the seed is stable across migrations.
/// </summary>
internal static class CategorySeed
{
    public static readonly Guid InvoicesId = new("6f3d1c1e-0000-4000-8000-000000000001");
    public static readonly Guid ContractsId = new("6f3d1c1e-0000-4000-8000-000000000002");
    public static readonly Guid CourtFilingsId = new("6f3d1c1e-0000-4000-8000-000000000003");
    public static readonly Guid HrDocumentsId = new("6f3d1c1e-0000-4000-8000-000000000004");

    public static object[] All =>
    [
        Row(InvoicesId, "Invoices", ["faktura", "VAT", "termin płatności", "NIP"]),
        Row(ContractsId, "Contracts", ["umowa", "strony", "wynagrodzenie"]),
        Row(CourtFilingsId, "Court filings", ["sygn. akt", "sąd", "pozew", "wyrok"]),
        Row(HrDocumentsId, "HR documents", ["świadectwo pracy", "zatrudnienie", "urlop"]),
        Row(Category.OtherId, "Other", [], isBuiltIn: true),
    ];

    private static object Row(Guid id, string name, List<string> keywords, bool isBuiltIn = false) =>
        new { Id = id, Name = name, Keywords = keywords, IsBuiltIn = isBuiltIn };
}
