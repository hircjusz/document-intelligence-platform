using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Identity.Web;

namespace DocumentIntelligence.Api.Security;

/// <summary>
/// Authentication, authorization and CORS for the API (Stage 1 task 9, ADR 0006, ADR 0015).
/// Every endpoint requires an authenticated, allowlisted caller with the API scope unless it opts
/// out with <c>AllowAnonymous</c> (the health probes do).
/// </summary>
internal static class SecurityExtensions
{
    public const string PanelCorsPolicy = "Panel";

    public static WebApplicationBuilder AddApiSecurity(this WebApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        var settings = AuthSettings.Read(builder.Configuration, builder.Environment);
        builder.Services.AddSingleton(settings);

        string scheme;
        if (settings.Scheme == AuthScheme.Entra)
        {
            scheme = JwtBearerDefaults.AuthenticationScheme;
            builder.Services.AddAuthentication(scheme)
                .AddMicrosoftIdentityWebApi(builder.Configuration.GetSection(AuthSettings.AzureAdSection));
        }
        else
        {
            scheme = DevelopmentAuthenticationHandler.SchemeName;
            builder.Services.AddAuthentication(scheme)
                .AddScheme<AuthenticationSchemeOptions, DevelopmentAuthenticationHandler>(scheme, configureOptions: null);
        }

        var policy = new AuthorizationPolicyBuilder(scheme)
            .RequireAuthenticatedUser()
            .RequireAssertion(context => ApiClaims.HasScope(context.User, settings.RequiredScope))
            .AddRequirements(new AllowlistedUserRequirement())
            .Build();
        builder.Services.AddSingleton<IAuthorizationHandler, AllowlistedUserHandler>();
        builder.Services.AddSingleton<IAuthorizationMiddlewareResultHandler, AccessDeniedResultHandler>();
        builder.Services.AddAuthorizationBuilder()
            .SetDefaultPolicy(policy)
            .SetFallbackPolicy(policy);

        builder.Services.AddCors(options => options.AddPolicy(PanelCorsPolicy, cors => cors
            .WithOrigins([.. settings.CorsOrigins])
            .WithMethods("GET", "POST", "PUT", "PATCH", "DELETE")
            .WithHeaders("Authorization", "Content-Type", "Idempotency-Key")
            .WithExposedHeaders("Location", "Content-Disposition")
            .SetPreflightMaxAge(TimeSpan.FromMinutes(10))));

        return builder;
    }

    /// <summary>CORS first, so preflight requests are answered before authentication.</summary>
    public static WebApplication UseApiSecurity(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        app.UseCors(PanelCorsPolicy);
        app.UseAuthentication();
        app.UseAuthorization();

        LogMode(app);
        return app;
    }

    private static void LogMode(WebApplication app)
    {
        var settings = app.Services.GetRequiredService<AuthSettings>();
        var logger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(SecurityExtensions).FullName!);
        if (settings.Scheme == AuthScheme.Development)
        {
            SecurityLog.DevelopmentMode(logger, settings.DevelopmentUserId);
        }
        else if (settings.AllowedUsers.Count == 0)
        {
            SecurityLog.EmptyAllowlist(logger, AuthSettings.AllowedUsersKey);
        }
    }
}

internal static partial class SecurityLog
{
    [LoggerMessage(EventId = 1, Level = LogLevel.Warning,
        Message = "API authentication is in Development mode: every request is signed in as '{UserId}' without a token. Never use this outside local development.")]
    public static partial void DevelopmentMode(ILogger logger, string userId);

    [LoggerMessage(EventId = 2, Level = LogLevel.Warning,
        Message = "{Key} is empty: every signed-in user will get 403 until their object ID is added.")]
    public static partial void EmptyAllowlist(ILogger logger, string key);
}
