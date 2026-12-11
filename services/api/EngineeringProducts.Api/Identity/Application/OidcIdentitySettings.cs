namespace EngineeringProducts.Api.Identity.Application;

public sealed record OidcIdentitySettings(string Authority, string ClientId, string? ClientSecret, string CallbackPath, string RedirectUri)
{
    public const string Scheme = "epp-oidc";
    public const string ExternalCookieScheme = "epp-oidc-external";
    public const string ConfigurationSection = "Authentication:Oidc";

    public static OidcIdentitySettings? Read(IConfiguration configuration)
    {
        var section = configuration.GetSection(ConfigurationSection);
        var authority = section["Authority"]?.Trim();
        var clientId = section["ClientId"]?.Trim();
        var clientSecret = section["ClientSecret"];
        var callbackPath = section["CallbackPath"]?.Trim() ?? "/api/identity/oidc/callback";
        var redirectUri = section["RedirectUri"]?.Trim();

        if (string.IsNullOrEmpty(authority) && string.IsNullOrEmpty(clientId) && string.IsNullOrEmpty(clientSecret) && string.IsNullOrEmpty(redirectUri))
            return null;
        if (string.IsNullOrEmpty(authority) || string.IsNullOrEmpty(clientId))
            throw new InvalidOperationException("Authentication:Oidc:Authority and ClientId must be configured together.");
        if (!Uri.TryCreate(authority, UriKind.Absolute, out var authorityUri) || authorityUri.Scheme != Uri.UriSchemeHttps ||
            !string.IsNullOrEmpty(authorityUri.UserInfo) || !string.IsNullOrEmpty(authorityUri.Query) || !string.IsNullOrEmpty(authorityUri.Fragment))
            throw new InvalidOperationException("Authentication:Oidc:Authority must be an absolute HTTPS URL.");
        if (clientId.Length > 256 || clientSecret?.Length > 4096 || callbackPath.Length > 256 ||
            !callbackPath.StartsWith('/', StringComparison.Ordinal) || callbackPath.StartsWith("//", StringComparison.Ordinal) ||
            callbackPath.Contains('?') || callbackPath.Contains('#') || callbackPath.Contains('\\'))
            throw new InvalidOperationException("Authentication:Oidc:ClientId or CallbackPath is invalid.");

        if (!Uri.TryCreate(redirectUri, UriKind.Absolute, out var redirect) || redirect.Scheme != Uri.UriSchemeHttps ||
            !string.IsNullOrEmpty(redirect.UserInfo) || !string.IsNullOrEmpty(redirect.Query) || !string.IsNullOrEmpty(redirect.Fragment) ||
            !string.Equals(redirect.AbsolutePath, callbackPath, StringComparison.Ordinal))
            throw new InvalidOperationException("Authentication:Oidc:RedirectUri must be an absolute HTTPS URI whose path matches CallbackPath.");

        return new OidcIdentitySettings(authority.TrimEnd('/'), clientId, clientSecret, callbackPath, redirectUri);
    }
}
