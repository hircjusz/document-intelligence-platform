namespace DocumentIntelligence.Api.Security;

/// <summary>How the API authenticates callers (ADR 0006, ADR 0015).</summary>
internal enum AuthScheme
{
    /// <summary>Microsoft Entra ID bearer tokens, validated by Microsoft.Identity.Web.</summary>
    Entra,

    /// <summary>
    /// Local development without Entra ID: every request is signed in as one configured user.
    /// Refused outside the Development environment.
    /// </summary>
    Development,
}

/// <summary>
/// Authentication and access settings, read once at startup. Section names:
/// <c>AzureAd</c> (Microsoft.Identity.Web), <c>Authentication</c>, <c>Access</c> and <c>Cors</c>.
/// </summary>
internal sealed record AuthSettings(
    AuthScheme Scheme,
    string RequiredScope,
    IReadOnlySet<string> AllowedUsers,
    string DevelopmentUserId,
    string DevelopmentUserName,
    IReadOnlyList<string> CorsOrigins)
{
    public const string AzureAdSection = "AzureAd";
    public const string ClientIdKey = "AzureAd:ClientId";
    public const string ScopesKey = "AzureAd:Scopes";
    public const string SchemeKey = "Authentication:Scheme";
    public const string DevelopmentUserIdKey = "Authentication:Development:UserId";
    public const string DevelopmentUserNameKey = "Authentication:Development:UserName";
    public const string AllowedUsersKey = "Access:AllowedUsers";
    public const string CorsOriginsKey = "Cors:AllowedOrigins";

    public const string DefaultScope = "Documents.ReadWrite";
    public const string DefaultDevelopmentUserId = "local-developer";

    /// <summary>
    /// Reads the settings and picks the scheme: <c>Authentication:Scheme</c> when set; otherwise
    /// Entra when <c>AzureAd:ClientId</c> is set, Development in the Development environment, and
    /// a startup error anywhere else, so a misconfigured deployment never runs unauthenticated.
    /// </summary>
    public static AuthSettings Read(IConfiguration configuration, IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(environment);

        var clientId = configuration[ClientIdKey];
        var scheme = ResolveScheme(configuration[SchemeKey], clientId, environment);

        var scope = FirstScope(configuration[ScopesKey]) ?? DefaultScope;
        var developmentUserId = NonEmpty(configuration[DevelopmentUserIdKey]) ?? DefaultDevelopmentUserId;
        var developmentUserName = NonEmpty(configuration[DevelopmentUserNameKey]) ?? "Local developer";

        var allowed = new HashSet<string>(ReadList(configuration, AllowedUsersKey), StringComparer.OrdinalIgnoreCase);
        if (scheme == AuthScheme.Development)
        {
            allowed.Add(developmentUserId);
        }

        return new AuthSettings(scheme, scope, allowed, developmentUserId, developmentUserName, ReadList(configuration, CorsOriginsKey));
    }

    private static AuthScheme ResolveScheme(string? configured, string? clientId, IHostEnvironment environment)
    {
        AuthScheme scheme;
        if (NonEmpty(configured) is { } name)
        {
            if (!Enum.TryParse(name, ignoreCase: true, out scheme) || !Enum.IsDefined(scheme))
            {
                throw new InvalidOperationException($"{SchemeKey} must be 'Entra' or 'Development', not '{name}'.");
            }
        }
        else if (NonEmpty(clientId) is not null)
        {
            scheme = AuthScheme.Entra;
        }
        else if (environment.IsDevelopment())
        {
            scheme = AuthScheme.Development;
        }
        else
        {
            throw new InvalidOperationException(
                $"API authentication is not configured. Set {ClientIdKey} (and {AzureAdSection}:TenantId) to the API app registration; " +
                $"for local development without Entra ID run in the Development environment.");
        }

        if (scheme == AuthScheme.Entra && NonEmpty(clientId) is null)
        {
            throw new InvalidOperationException($"{SchemeKey} is Entra but {ClientIdKey} is not set.");
        }

        if (scheme == AuthScheme.Development && !environment.IsDevelopment())
        {
            throw new InvalidOperationException(
                $"{SchemeKey} 'Development' signs every request in without a token and is allowed only in the Development environment.");
        }

        return scheme;
    }

    private static string? FirstScope(string? scopes) =>
        scopes?.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault();

    private static string? NonEmpty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    /// <summary>
    /// A list from configuration: array items (<c>Key:0</c>, <c>Key:1</c>, as in JSON or
    /// <c>Key__0</c> environment variables) or one comma- or semicolon-separated value.
    /// </summary>
    private static List<string> ReadList(IConfiguration configuration, string key)
    {
        var section = configuration.GetSection(key);
        var values = section.GetChildren().Select(c => c.Value).Append(section.Value);
        return values
            .SelectMany(v => (v ?? string.Empty).Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }
}
