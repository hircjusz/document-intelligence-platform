using System.Text.RegularExpressions;
using DocumentIntelligence.Application.Common;

namespace DocumentIntelligence.Application.Search;

/// <summary>
/// A parsed search query (SRCH-4). Text in double quotes is a phrase; other words must all appear.
/// A term is one word or a phrase of adjacent words. All terms must occur on the same page.
/// </summary>
public sealed partial class SearchQuery
{
    public const int MaxLength = 200;
    public const int MaxTerms = 10;

    private SearchQuery(IReadOnlyList<IReadOnlyList<string>> terms)
    {
        Terms = terms;
    }

    /// <summary>Each term is a list of words as typed (not folded); a term of several words is a phrase.</summary>
    public IReadOnlyList<IReadOnlyList<string>> Terms { get; }

    /// <summary>
    /// The SQL Server full-text condition for CONTAINS / CONTAINSTABLE: every term as a quoted
    /// phrase, joined with AND. Words contain only letters and digits, so the user cannot inject
    /// full-text operators. Diacritics are left as typed: the catalog folds them.
    /// </summary>
    public string FullTextCondition =>
        string.Join(" AND ", Terms.Select(term => $"\"{string.Join(' ', term)}\""));

    /// <summary>Parses the query typed by the user; throws <see cref="RequestValidationException"/> when it has no words.</summary>
    public static SearchQuery Parse(string? text, string field = "q")
    {
        var trimmed = text?.Trim() ?? string.Empty;
        if (trimmed.Length > MaxLength)
        {
            throw RequestValidationException.For(field, $"The search text must be at most {MaxLength} characters.");
        }

        var terms = new List<IReadOnlyList<string>>();
        foreach (Match match in TermPattern().Matches(trimmed))
        {
            var part = match.Groups["phrase"].Success ? match.Groups["phrase"].Value : match.Groups["word"].Value;
            var words = TextFolding.Words(part).Select(w => part.Substring(w.Start, w.Length)).ToList();
            if (words.Count > 0)
            {
                terms.Add(words);
            }
        }

        if (terms.Count == 0)
        {
            throw RequestValidationException.For(field, "Enter at least one word to search for.");
        }

        if (terms.Count > MaxTerms)
        {
            throw RequestValidationException.For(field, $"Use at most {MaxTerms} words or phrases.");
        }

        return new SearchQuery(terms);
    }

    [GeneratedRegex("\"(?<phrase>[^\"]*)\"|(?<word>[^\\s\"]+)", RegexOptions.CultureInvariant)]
    private static partial Regex TermPattern();
}
