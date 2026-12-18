using Microsoft.AspNetCore.Authorization;

namespace DocumentIntelligence.Api.Security;

/// <summary>
/// Stage 1 workspace access (AUTH-2, ADR 0006): the caller's object ID must be in
/// <c>Access:AllowedUsers</c>. A valid token of anyone else gets <c>403</c>.
/// </summary>
internal sealed class AllowlistedUserRequirement : IAuthorizationRequirement;

internal sealed class AllowlistedUserHandler(AuthSettings settings) : AuthorizationHandler<AllowlistedUserRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, AllowlistedUserRequirement requirement)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (ApiClaims.ObjectIdOf(context.User) is { } objectId && settings.AllowedUsers.Contains(objectId))
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}
