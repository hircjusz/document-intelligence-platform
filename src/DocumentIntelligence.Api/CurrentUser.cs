using System.Security.Claims;

namespace DocumentIntelligence.Api;

/// <summary>
/// Identifies the caller. Until Entra ID sign-in arrives (Stage 1 task 9) every request is
/// anonymous; afterwards the token's object ID (<c>oid</c>) identifies the user.
/// </summary>
internal static class CurrentUser
{
    public const string Anonymous = "anonymous";

    public static string GetId(ClaimsPrincipal user) =>
        user.FindFirstValue("oid")
        ?? user.FindFirstValue("http://schemas.microsoft.com/identity/claims/objectidentifier")
        ?? user.FindFirstValue(ClaimTypes.NameIdentifier)
        ?? Anonymous;
}
