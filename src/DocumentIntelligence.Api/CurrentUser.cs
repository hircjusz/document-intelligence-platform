using System.Security.Claims;
using DocumentIntelligence.Api.Security;

namespace DocumentIntelligence.Api;

/// <summary>
/// Identifies the caller: the token's object ID (<c>oid</c>), or the development user's ID when the
/// API runs without Entra ID. Every API endpoint requires an authenticated caller (Stage 1 task 9).
/// </summary>
internal static class CurrentUser
{
    public static string GetId(ClaimsPrincipal user) =>
        ApiClaims.ObjectIdOf(user)
        ?? throw new InvalidOperationException("The caller has no object ID; the authorization policy should have refused the request.");
}
