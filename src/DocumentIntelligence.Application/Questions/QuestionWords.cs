using DocumentIntelligence.Application.Search;

namespace DocumentIntelligence.Application.Questions;

/// <summary>
/// The words of a question worth searching for literally: names, amounts and invoice numbers, which
/// embeddings blur. Short words without digits ("ile", "kto") would match everywhere and are left out.
/// </summary>
internal sealed class QuestionWords
{
    private const int MinLetters = 4;
    private const int MaxWords = 30;

    private readonly HashSet<string> _folded;

    public QuestionWords(string question)
    {
        var words = TextFolding.Words(question)
            .Where(word => word.Length >= MinLetters || question.AsSpan(word.Start, word.Length).ContainsAnyInRange('0', '9'))
            .DistinctBy(word => word.Folded)
            .Take(MaxWords)
            .ToList();
        _folded = [.. words.Select(word => word.Folded)];
        // Words hold only letters and digits, so no full-text operator can be injected.
        FullTextCondition = string.Join(" OR ", words.Select(word => $"\"{question.Substring(word.Start, word.Length)}\""));
    }

    /// <summary>Any of the words; empty when the question has none worth searching for.</summary>
    public string FullTextCondition { get; }

    /// <summary>The chunk of the page that holds the most of the words.</summary>
    public TextChunk? BestChunk(string pageText)
    {
        var chunks = PageChunker.Split(pageText);
        return chunks.Count == 0 ? null : chunks.MaxBy(chunk =>
            TextFolding.Words(pageText.Substring(chunk.Start, chunk.Length))
                .Select(word => word.Folded).Where(_folded.Contains).Distinct().Count());
    }
}
