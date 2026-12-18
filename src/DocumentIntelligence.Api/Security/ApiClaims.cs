using System.Security.Claims;

namespace DocumentIntelligence.Api.Security;

/// <summary>
/// Claims the API reads from Entra ID access tokens. The JWT handler may map short names to the
/// long URIs, so both forms are accepted.
/// </summary>
internal static class ApiClaims
{
    public const string ObjectId = "oid";
    public const string ObjectIdUri = "http://schemas.microsoft.com/identity/claims/objectidentifier";
    public const string Scope = "scp";
    public const string ScopeUri = "http://schemas.microsoft.com/identity/claims/scope";
    public const string Name = "name";

    /// <summary>The user's object ID (<c>oid</c>), unique per user and tenant; <c>null</c> if absent.</summary>
    public static string? ObjectIdOf(ClaimsPrincipal user) =>
        user.FindFirstValue(ObjectId) ?? user.FindFirstValue(ObjectIdUri);

    /// <summary>Whether the delegated scopes (<c>scp</c>, space-separated) include <paramref name="scope"/>.</summary>
    public static bool HasScope(ClaimsPrincipal user, string scope) =>
        user.FindAll(Scope).Concat(user.FindAll(ScopeUri))
            .SelectMany(c => c.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            .Contains(scope, StringComparer.Ordinal);
}
