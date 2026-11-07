using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using EngineeringProducts.Api.Identity.Domain;
using Microsoft.IdentityModel.Tokens;

namespace EngineeringProducts.Api.Identity.Application;

public sealed class JwtSessionIssuer(IConfiguration configuration, IHostEnvironment environment)
{
    public const string CookieName = "engineering_platform_session";
    public const string TenantIdClaim = "tenant_id";
    public const string TenantRoleClaim = "tenant_role";

    private readonly IConfiguration _configuration = configuration;
    private readonly string _issuer = configuration["Authentication:Jwt:Issuer"] ?? "engineering-products-platform";
    private readonly string _audience = configuration["Authentication:Jwt:Audience"] ?? "engineering-products-platform-web";
    private readonly int _lifetimeMinutes = int.TryParse(configuration["Authentication:Jwt:AccessTokenMinutes"], out var minutes)
        ? Math.Clamp(minutes, 5, 60)
        : 15;
    private readonly byte[] _signingKey = GetSigningKey(configuration, environment);

    public TokenValidationParameters ValidationParameters => new()
    {
        ValidateIssuer = true,
        ValidIssuer = _issuer,
        ValidateAudience = true,
        ValidAudience = _audience,
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(_signingKey),
        ValidateLifetime = true,
        ClockSkew = TimeSpan.FromSeconds(30),
        NameClaimType = ClaimTypes.Name,
        RoleClaimType = TenantRoleClaim
    };

    public (string Token, DateTimeOffset ExpiresAtUtc) Issue(PlatformUser user)
    {
        var now = DateTimeOffset.UtcNow;
        var expiry = now.AddMinutes(_lifetimeMinutes);
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new(JwtRegisteredClaimNames.Email, user.Email),
            new(ClaimTypes.Name, user.DisplayName),
            new(TenantIdClaim, user.TenantId.ToString()),
            new(TenantRoleClaim, user.TenantRole),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N"))
        };
        var bootstrapIds = (_configuration["PlatformAdmin:BootstrapUserIds"] ?? string.Empty)
            .Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (bootstrapIds.Contains(user.Id.ToString(), StringComparer.OrdinalIgnoreCase))
            claims.Add(new Claim(TenantRoleClaim, "super-admin"));
        if (user.IsVendor && !user.IsVendorSuspended)
            claims.Add(new Claim(TenantRoleClaim, "vendor"));
        var credentials = new SigningCredentials(new SymmetricSecurityKey(_signingKey), SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(_issuer, _audience, claims, now.UtcDateTime, expiry.UtcDateTime, credentials);
        return (new JwtSecurityTokenHandler().WriteToken(token), expiry);
    }

    private static byte[] GetSigningKey(IConfiguration configuration, IHostEnvironment environment)
    {
        var configured = configuration["Authentication:Jwt:SigningKey"];
        if (!string.IsNullOrWhiteSpace(configured))
        {
            var key = Encoding.UTF8.GetBytes(configured);
            if (key.Length < 32)
                throw new InvalidOperationException("Authentication:Jwt:SigningKey must contain at least 32 UTF-8 bytes.");
            return key;
        }

        if (environment.IsDevelopment() || environment.IsEnvironment("Testing"))
            return RandomNumberGenerator.GetBytes(32);

        throw new InvalidOperationException("Authentication:Jwt:SigningKey is required outside Development. Configure it through a secret store.");
    }
}
