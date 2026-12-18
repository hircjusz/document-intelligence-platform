using System.Security.Cryptography;
using DocumentIntelligence.Application.Categories;
using DocumentIntelligence.Application.Documents;
using DocumentIntelligence.Application.Documents.Upload;
using DocumentIntelligence.UnitTests.Application.Upload;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace DocumentIntelligence.IntegrationTests.Security;

/// <summary>
/// The API in Entra ID mode (Microsoft.Identity.Web) with in-memory adapters. Tokens are issued
/// locally: the JWT handler trusts a test signing key and issuer instead of the Entra ID metadata,
/// everything else (audience, lifetime, scope, allowlist) is validated as in Azure.
/// </summary>
public sealed class EntraTestHost : WebApplicationFactory<Program>
{
    public const string ClientId = "6f1b7c55-3d2e-4f7a-9a51-0c1e2d3f4a5b";
    public const string Issuer = "https://login.microsoftonline.com/0b7e4c2a-1d3f-4e5a-8b6c-7d8e9f0a1b2c/v2.0";
    public const string AllowedUser = "3c9d2e1f-5a6b-4c7d-8e9f-0a1b2c3d4e5f";
    public const string OtherUser = "9a8b7c6d-5e4f-4a3b-2c1d-0e9f8a7b6c5d";
    public const string PanelOrigin = "https://panel.example.test";
    public const string Scope = "Documents.ReadWrite";

    private readonly RsaSecurityKey _signingKey = new(RSA.Create(2048)) { KeyId = "test-key" };

    public UploadFakes Fakes { get; } = new();

    /// <summary>A token as Entra ID would issue it to the panel; each part can be overridden.</summary>
    public string Token(
        string objectId = AllowedUser,
        string? scope = Scope,
        string audience = ClientId,
        string issuer = Issuer,
        DateTime? expires = null,
        SecurityKey? signingKey = null)
    {
        var now = DateTime.UtcNow;
        var claims = new Dictionary<string, object>
        {
            ["oid"] = objectId,
            ["sub"] = objectId,
            ["tid"] = "0b7e4c2a-1d3f-4e5a-8b6c-7d8e9f0a1b2c",
            ["ver"] = "2.0",
            ["name"] = "Test User",
        };
        if (scope is not null)
        {
            claims["scp"] = scope;
        }

        var notBefore = expires is { } e && e < now ? e.AddMinutes(-10) : now.AddMinutes(-1);
        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = issuer,
            Audience = audience,
            Claims = claims,
            NotBefore = notBefore,
            IssuedAt = notBefore,
            Expires = expires ?? now.AddMinutes(30),
            SigningCredentials = new SigningCredentials(signingKey ?? _signingKey, SecurityAlgorithms.RsaSha256),
        });
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("AzureAd:ClientId", ClientId);
        builder.UseSetting("AzureAd:TenantId", "common");
        builder.UseSetting("Access:AllowedUsers:0", AllowedUser);
        builder.UseSetting("Cors:AllowedOrigins:0", PanelOrigin);
        builder.UseSetting("Outbox:Enabled", "false");
        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<IDocumentFileStore>(Fakes);
            services.AddSingleton<IDocumentRepository>(Fakes);
            services.AddSingleton<ICategoryRepository>(Fakes);
            services.AddSingleton<IUploadIdempotency>(Fakes);
            services.AddSingleton<IProcessingRequests>(Fakes);
            services.AddSingleton<IUnitOfWork>(Fakes);

            // Trust the local test key and issuer instead of downloading the Entra ID metadata.
            services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
            {
                var configuration = new OpenIdConnectConfiguration { Issuer = Issuer };
                configuration.SigningKeys.Add(_signingKey);
                options.Configuration = configuration;
                options.ConfigurationManager = null;
                options.TokenValidationParameters.ValidIssuer = Issuer;
                options.TokenValidationParameters.IssuerValidator = null;
                options.TokenValidationParameters.IssuerSigningKey = _signingKey;
            });
        });
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _signingKey.Rsa.Dispose();
        }

        base.Dispose(disposing);
    }
}
