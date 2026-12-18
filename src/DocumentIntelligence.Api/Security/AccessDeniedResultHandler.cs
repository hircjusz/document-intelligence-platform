using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;

namespace DocumentIntelligence.Api.Security;

/// <summary>
/// A signed-in user who is not on the allowlist gets a <c>403</c> problem that says so and carries
/// their own user ID, which the owner adds to <c>Access:AllowedUsers</c> (AUTH-2). Every other
/// result keeps the default handling.
/// </summary>
internal sealed partial class AccessDeniedResultHandler(
    IProblemDetailsService problemDetails,
    ILogger<AccessDeniedResultHandler> logger) : IAuthorizationMiddlewareResultHandler
{
    public const string UserIdExtension = "userId";

    private readonly AuthorizationMiddlewareResultHandler _default = new();

    public async Task HandleAsync(RequestDelegate next, HttpContext context, AuthorizationPolicy policy, PolicyAuthorizationResult authorizeResult)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(authorizeResult);

        var failed = authorizeResult.AuthorizationFailure?.FailedRequirements.ToList() ?? [];
        if (!authorizeResult.Forbidden || failed.Count == 0 || !failed.All(r => r is AllowlistedUserRequirement))
        {
            await _default.HandleAsync(next, context, policy, authorizeResult).ConfigureAwait(false);
            return;
        }

        var userId = ApiClaims.ObjectIdOf(context.User);
        LogNotAllowlisted(logger, userId);

        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        await problemDetails.WriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            ProblemDetails =
            {
                Status = StatusCodes.Status403Forbidden,
                Title = "No access to this workspace",
                Detail = "Your account is signed in but does not have access to this workspace yet. Ask the workspace owner to add your user ID.",
                Extensions = { [UserIdExtension] = userId },
            },
        }).ConfigureAwait(false);
    }

    [LoggerMessage(EventId = 3, Level = LogLevel.Information,
        Message = "Signed-in user {UserId} is not on the access allowlist (Access:AllowedUsers).")]
    private static partial void LogNotAllowlisted(ILogger logger, string? userId);
}
