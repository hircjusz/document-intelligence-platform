using System.Text.Encodings.Web;
using System.Text.Json;
using DocumentIntelligence.Application.Common;
using DocumentIntelligence.Application.Questions;

namespace DocumentIntelligence.Infrastructure.Questions;

/// <summary>The JSON a model answers with, for single questions and chats, and the JSON it reads passages from.</summary>
internal static class AnswerReply
{
    /// <summary>Strict JSON schema of the reply.</summary>
    public const string Schema =
        """
        {
          "type": "object",
          "properties": {
            "found": { "type": "boolean" },
            "answer": { "type": "string" },
            "sources": { "type": "array", "items": { "type": "integer" } }
          },
          "required": ["found", "answer", "sources"],
          "additionalProperties": false
        }
        """;

    // Polish letters stay as they are: escaped, each would cost several tokens. This JSON never reaches HTML.
    private static readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web)
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static string Write(object value) => JsonSerializer.Serialize(value, _json);

    public static object Passage(int number, Passage passage) => new
    {
        number,
        document = passage.Page.Title,
        page = passage.Page.PageNumber,
        text = passage.Text,
    };

    public static WrittenAnswer Read(string text)
    {
        var reply = JsonSerializer.Deserialize<Reply>(text, _json)
            ?? throw new InvalidOperationException("The model returned no answer.");
        return new WrittenAnswer(reply.Found ? reply.Answer : null, reply.Sources);
    }

    public static bool IsBlocked(Exception e) => e.Message.Contains("content_filter", StringComparison.Ordinal);

    public static RequestValidationException Blocked() => RequestValidationException.For(
        "question",
        "A safety filter blocked this question, because of its wording or because of text in a matching document. Ask it differently or use the search.");

    private sealed record Reply(bool Found, string Answer, IReadOnlyList<int> Sources);
}
