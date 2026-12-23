using DocumentIntelligence.Application.Common;
using DocumentIntelligence.Application.Search;

namespace DocumentIntelligence.Application.Questions;

/// <summary>A page the answer is based on, with the beginning of the passage used.</summary>
public sealed record AnswerSource(Guid DocumentId, string Title, int Page, Snippet Excerpt);

/// <param name="Question">The question as understood (trimmed).</param>
/// <param name="Text">Null when the documents do not answer the question.</param>
/// <param name="Sources">At least one when there is an answer.</param>
public sealed record Answer(string Question, string? Text, IReadOnlyList<AnswerSource> Sources);

/// <summary>
/// Answers a question from the content of the documents and names the pages (SRCH-8). An answer
/// without a source among the passages sent is not trusted and counts as not found.
/// </summary>
/// <param name="passages">Finds candidate passages.</param>
/// <param name="embedder">Null when embeddings are not configured: the feature is off.</param>
/// <param name="writer">Null when no answering service is configured: the feature is off.</param>
public sealed class QuestionService(IPassageSearch passages, ITextEmbedder? embedder = null, IAnswerWriter? writer = null)
{
    public const int MaxLength = 500;
    public const int MaxPassages = 8;

    private const string NoAnswerService = "Questions cannot be answered right now. Try again later or use the search.";

    // Rank fusion: the usual constant, large enough that being in both lists beats leading one.
    private const double FusionOffset = 60;

    private static readonly TimeSpan _embeddingLimit = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan _writingLimit = TimeSpan.FromSeconds(45);

    public bool IsAvailable => embedder is not null && writer is not null;

    public async Task<Answer> AskAsync(string? text, Guid? categoryId, CancellationToken cancellationToken)
    {
        var question = Validate(text);
        if (embedder is null || writer is null)
        {
            throw new ServiceUnavailableException("Questions about documents are not switched on.");
        }

        var found = await FindPassagesAsync(passages, embedder, question, categoryId, null, cancellationToken);
        if (found.Count == 0)
        {
            return new Answer(question, null, []);
        }

        var written = await ExternalCall.RunAsync(
            token => writer.WriteAsync(question, found, token), _writingLimit, NoAnswerService, cancellationToken);
        return Ground(question, written, found);
    }

    /// <summary>The trimmed question, or a validation error.</summary>
    internal static string Validate(string? text)
    {
        var question = text?.Trim() ?? string.Empty;
        if (question.Length > MaxLength)
        {
            throw RequestValidationException.For("question", $"The question must be at most {MaxLength} characters.");
        }

        if (TextFolding.Words(question).Count == 0)
        {
            throw RequestValidationException.For("question", "Enter a question.");
        }

        return question;
    }

    /// <summary>Keeps only sources among the passages found; without one the answer counts as not found.</summary>
    internal static Answer Ground(string question, WrittenAnswer written, List<Passage> found)
    {
        var sources = written.Sources
            .Where(number => number >= 1 && number <= found.Count)
            .Select(number => found[number - 1])
            .DistinctBy(passage => passage.Page.PageId)
            .Select(passage => new AnswerSource(
                passage.Page.DocumentId, passage.Page.Title, passage.Page.PageNumber, Snippet.OfPassage(passage.Page.Text, passage.Chunk)))
            .ToList();
        return string.IsNullOrWhiteSpace(written.Text) || sources.Count == 0
            ? new Answer(question, null, [])
            : new Answer(question, written.Text.Trim(), sources);
    }

    internal static async Task<List<Passage>> FindPassagesAsync(
        IPassageSearch passages, ITextEmbedder textEmbedder, string question, Guid? categoryId, Guid? documentId, CancellationToken cancellationToken)
    {
        var vectors = await ExternalCall.RunAsync(
            token => textEmbedder.EmbedAsync([question], token), _embeddingLimit, NoAnswerService, cancellationToken);
        var byMeaning = await passages.FindByMeaningAsync(vectors[0], textEmbedder.Model, categoryId, documentId, MaxPassages, cancellationToken);

        var words = new QuestionWords(question);
        var pages = words.FullTextCondition.Length == 0
            ? []
            : await passages.FindByWordsAsync(words.FullTextCondition, categoryId, documentId, MaxPassages, cancellationToken);
        var byWords = pages
            .Select(page => words.BestChunk(page.Text) is { } chunk ? new Passage(page, chunk) : null)
            .OfType<Passage>();

        return [.. byMeaning.Select((passage, rank) => (passage, rank))
            .Concat(byWords.Select((passage, rank) => (passage, rank)))
            .GroupBy(item => (item.passage.Page.PageId, item.passage.Chunk.Start))
            .OrderByDescending(group => group.Sum(item => 1 / (FusionOffset + item.rank)))
            .Take(MaxPassages)
            .Select(group => group.First().passage)];
    }
}
