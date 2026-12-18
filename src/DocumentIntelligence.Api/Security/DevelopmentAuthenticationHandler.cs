using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace DocumentIntelligence.Api.Security;

/// <summary>
/// Local development without Entra ID: signs every request in as the configured development
/// user, with the API scope. Registered only in the Development environment (see <see cref="AuthSettings"/>).
/// </summary>
internal sealed class DevelopmentAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    AuthSettings settings) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "Development";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var identity = new ClaimsIdentity(
            [
                new Claim(ApiClaims.ObjectId, settings.DevelopmentUserId),
                new Claim(ApiClaims.Name, settings.DevelopmentUserName),
                new Claim(ApiClaims.Scope, settings.RequiredScope),
            ],
            SchemeName,
            ApiClaims.Name,
            roleType: null);
        var ticket = new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName);
        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}
