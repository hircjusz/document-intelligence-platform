using System.Security.Claims;
using DocumentIntelligence.Api.Contracts;
using DocumentIntelligence.Application.Chats;

namespace DocumentIntelligence.Api.Endpoints;

/// <summary>Conversations about the documents (SRCH-9). A user sees only their own.</summary>
internal static class ChatEndpoints
{
    public static IEndpointRouteBuilder MapChatEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/chats").WithTags("Chats");

        group.MapPost("/", async (ChatRequest request, ClaimsPrincipal user, ChatService chats, CancellationToken ct) =>
            {
                var (chatId, turn) = await chats.AskAsync(
                    CurrentUser.GetId(user), request.Question, request.ChatId, request.DocumentId, ct);
                return TypedResults.Ok(new ChatReplyResponse(chatId, turn.ToContract()));
            })
            .RequireRateLimiting(QuestionEndpoints.RateLimitPolicy)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable)
            .WithName("AskInChat")
            .WithSummary("Ask a question in a chat")
            .WithDescription(
                "Starts a chat, or continues one when chatId is given: the question can then refer to earlier ones. " +
                "Answers from all documents or, with documentId, only from that one, and names the pages it used. " +
                "The answer is null when the documents do not hold it. Answers are generated: check them against the sources. " +
                "Chat questions count towards the same hourly limit as single questions. " +
                "It answers 400 when the question is invalid, a safety filter blocks it or the chat is full, and 503 when the chat is switched off (see /api/features) or temporarily unavailable.");

        group.MapGet("/", async (ClaimsPrincipal user, ChatService chats, CancellationToken ct) =>
                TypedResults.Ok((await chats.ListAsync(CurrentUser.GetId(user), ct)).Select(chat => chat.ToContract()).ToList()))
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable)
            .WithName("ListChats")
            .WithSummary("The user's latest chats")
            .WithDescription($"At most {ChatService.ListLength}, newest first. A chat is deleted 30 days after its last question.");

        group.MapGet("/{id:guid}", async (Guid id, ClaimsPrincipal user, ChatService chats, CancellationToken ct) =>
                TypedResults.Ok((await chats.GetAsync(CurrentUser.GetId(user), id, ct)).ToContract()))
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable)
            .WithName("GetChat")
            .WithSummary("One chat with its questions and answers");

        return app;
    }
}
