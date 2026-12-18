namespace DocumentIntelligence.Application.Classification;

/// <summary>A category and the keywords that point to it.</summary>
public sealed record CategoryKeywords(Guid CategoryId, IReadOnlyList<string> Keywords);

/// <summary>How well a category's keywords match a text.</summary>
/// <param name="CategoryId">The category.</param>
/// <param name="MatchedKeywords">How many different keywords occur at least once.</param>
/// <param name="Occurrences">How many times its keywords occur in total.</param>
public sealed record CategoryScore(Guid CategoryId, int MatchedKeywords, int Occurrences);
