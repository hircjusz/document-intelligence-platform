using System.Globalization;
using System.Threading.RateLimiting;
using DocumentIntelligence.Api.Contracts;
using DocumentIntelligence.Application.Questions;
using Microsoft.AspNetCore.Mvc;

namespace DocumentIntelligence.Api.Endpoints;

/// <summary>Questions about document content (SRCH-8). Each one is a paid call, so they are limited per user.</summary>
internal static class QuestionEndpoints
{
    /// <summary>Questions per user and hour. Counted in each API replica separately.</summary>
    public const int PerHour = 60;

    /// <summary>One limit for single questions and chats.</summary>
    public const string RateLimitPolicy = "questions";

    public static IServiceCollection AddQuestionRateLimit(this IServiceCollection services) =>
        services.AddRateLimiter(options =>
        {
            options.AddPolicy(RateLimitPolicy, context => RateLimitPartition.GetFixedWindowLimiter(
                CurrentUser.GetId(context.User),
                _ => new FixedWindowRateLimiterOptions { PermitLimit = PerHour, Window = TimeSpan.FromHours(1) }));
            options.OnRejected = async (context, _) =>
            {
                var http = context.HttpContext;
                http.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var wait))
                {
                    http.Response.Headers.RetryAfter = ((int)Math.Ceiling(wait.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
                }

                await http.RequestServices.GetRequiredService<IProblemDetailsService>().TryWriteAsync(new ProblemDetailsContext
                {
                    HttpContext = http,
                    ProblemDetails = new ProblemDetails
                    {
                        Status = StatusCodes.Status429TooManyRequests,
                        Title = "Too many questions.",
                        Detail = $"You can ask {PerHour} questions an hour. Try again later.",
                    },
                });
            };
        });

    public static IEndpointRouteBuilder MapQuestionEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/questions", async (QuestionRequest request, QuestionService questions, CancellationToken ct) =>
                TypedResults.Ok((await questions.AskAsync(request.Question, request.CategoryId, ct)).ToContract()))
            .RequireRateLimiting(RateLimitPolicy)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable)
            .WithTags("Questions")
            .WithName("AskQuestion")
            .WithSummary("Ask a question about the documents")
            .WithDescription(
                "Answers from the content of the documents, optionally of one category, and names the pages it used. " +
                "The answer is null when the documents do not hold it. Answers are generated: check them against the sources. " +
                "It answers 400 when the question is invalid or a safety filter blocks it, and 503 when it is switched off (see /api/features) or temporarily unavailable.");

        return app;
    }
}
