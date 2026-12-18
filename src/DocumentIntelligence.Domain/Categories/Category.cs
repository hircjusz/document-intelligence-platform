namespace DocumentIntelligence.Domain.Categories;

/// <summary>
/// A bucket for documents (for example Invoices) with optional keywords that drive
/// automatic classification (PRC-8, CAT-1–CAT-4). The built-in "Other" category always exists.
/// </summary>
public sealed class Category
{
    public const int MaxNameLength = 100;
    public const int MaxKeywordLength = 100;

    /// <summary>Fixed ID of the built-in "Other" category, seeded with the database (CAT-4).</summary>
    public static readonly Guid OtherId = new("6f3d1c1e-0000-4000-8000-000000000005");

    private List<string> _keywords = [];

    // Used by EF Core.
    private Category()
    {
        Name = string.Empty;
    }

    private Category(Guid id, string name, IEnumerable<string> keywords, bool isBuiltIn)
    {
        Id = id;
        Name = RequireName(name);
        _keywords = NormalizeKeywords(keywords);
        IsBuiltIn = isBuiltIn;
    }

    public Guid Id { get; private set; }

    /// <summary>Unique, compared case-insensitively (CAT-2).</summary>
    public string Name { get; private set; }

    public IReadOnlyList<string> Keywords => _keywords;

    /// <summary>Built-in categories cannot be removed (CAT-4).</summary>
    public bool IsBuiltIn { get; private set; }

    public static Category Create(Guid id, string name, IEnumerable<string> keywords)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("Category ID must not be empty.", nameof(id));
        }

        return new Category(id, name, keywords, isBuiltIn: false);
    }

    /// <summary>Creates the built-in "Other" category.</summary>
    public static Category CreateOther() => new(OtherId, "Other", [], isBuiltIn: true);

    public void Rename(string name) => Name = RequireName(name);

    /// <summary>
    /// Replaces the keywords. Existing documents are not re-classified (CAT-5).
    /// </summary>
    public void ChangeKeywords(IEnumerable<string> keywords) => _keywords = NormalizeKeywords(keywords);

    /// <summary>Throws when the category may not be removed (CAT-4).</summary>
    public void EnsureCanBeRemoved()
    {
        if (IsBuiltIn)
        {
            throw new DomainException($"The built-in category \"{Name}\" cannot be removed.");
        }
    }

    /// <summary>Splits comma-separated keywords as typed in the panel (CAT-2).</summary>
    public static IReadOnlyList<string> ParseKeywords(string? commaSeparated) =>
        NormalizeKeywords((commaSeparated ?? string.Empty).Split(','));

    private static string RequireName(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        var trimmed = name.Trim();
        if (trimmed.Length > MaxNameLength)
        {
            throw new ArgumentException($"A category name must be at most {MaxNameLength} characters.", nameof(name));
        }

        return trimmed;
    }

    private static List<string> NormalizeKeywords(IEnumerable<string> keywords)
    {
        ArgumentNullException.ThrowIfNull(keywords);

        var result = new List<string>();
        foreach (var keyword in keywords)
        {
            var trimmed = keyword?.Trim();
            if (string.IsNullOrEmpty(trimmed))
            {
                continue;
            }

            if (trimmed.Length > MaxKeywordLength)
            {
                throw new ArgumentException($"A keyword must be at most {MaxKeywordLength} characters.", nameof(keywords));
            }

            if (!result.Contains(trimmed, StringComparer.OrdinalIgnoreCase))
            {
                result.Add(trimmed);
            }
        }

        return result;
    }
}
