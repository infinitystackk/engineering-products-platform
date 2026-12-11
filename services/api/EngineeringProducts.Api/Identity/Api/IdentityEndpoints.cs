using System.IdentityModel.Tokens.Jwt;
using System.Security.Cryptography;
using System.Security.Claims;
using System.Text;
using System.Text.RegularExpressions;
using EngineeringProducts.Api.Data;
using EngineeringProducts.Api.Identity.Application;
using EngineeringProducts.Api.Identity.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace EngineeringProducts.Api.Identity.Api;

public sealed record RegisterAccountRequest(string Email, string Password, string DisplayName, string TenantName);
public sealed record LoginRequest(string Email, string Password);
public sealed record AccountResponse(Guid UserId, Guid TenantId, string Email, string DisplayName, string TenantRole, DateTimeOffset CreatedAtUtc);
public sealed record SessionResponse(AccountResponse User, DateTimeOffset ExpiresAtUtc);

public static partial class IdentityEndpoints
{
    public static IEndpointRouteBuilder MapIdentityEndpoints(this IEndpointRouteBuilder endpoints, IHostEnvironment environment, bool sandboxEnabled = false, bool oidcEnabled = false)
    {
        var group = endpoints.MapGroup("/api/identity");

        if (environment.IsDevelopment() || sandboxEnabled)
        {
            group.MapPost("/register", RegisterAsync)
                .AllowAnonymous()
                .RequireRateLimiting("identity-auth")
                .WithName("RegisterAccount")
                .WithMetadata(new RequestSizeLimitAttribute(16 * 1024));

            group.MapPost("/login", LoginAsync)
                .AllowAnonymous()
                .RequireRateLimiting("identity-auth")
                .WithName("LoginAccount")
                .WithMetadata(new RequestSizeLimitAttribute(8 * 1024));
        }
        else
        {
            group.MapPost("/register", () => Results.Problem(
                statusCode: StatusCodes.Status503ServiceUnavailable,
                title: "Production identity provider is not configured."))
                .AllowAnonymous()
                .WithName("RegisterAccountUnavailable");
            group.MapPost("/login", () => Results.Problem(
                statusCode: StatusCodes.Status503ServiceUnavailable,
                title: "Production identity provider is not configured."))
                .AllowAnonymous()
                .WithName("LoginAccountUnavailable");
        }

        if (oidcEnabled)
        {
            group.MapGet("/oidc/login", (string? returnUrl) =>
            {
                var destination = ValidLocalReturnUrl(returnUrl) ? returnUrl! : "/account";
                var properties = new AuthenticationProperties
                {
                    RedirectUri = $"/api/identity/oidc/complete?returnUrl={Uri.EscapeDataString(destination)}"
                };
                return Results.Challenge(properties, [OidcIdentitySettings.Scheme]);
            })
            .AllowAnonymous()
            .RequireRateLimiting("identity-auth")
            .WithName("OidcLogin");

            group.MapGet("/oidc/complete", CompleteOidcSignInAsync)
                .AllowAnonymous()
                .RequireRateLimiting("identity-auth")
                .WithName("OidcComplete");
        }
        else
        {
            group.MapGet("/oidc/login", () => Results.Problem(
                statusCode: StatusCodes.Status503ServiceUnavailable,
                title: "Production identity provider is not configured."))
                .AllowAnonymous()
                .WithName("OidcLoginUnavailable");
        }

        group.MapPost("/logout", async (HttpContext context) =>
        {
            context.Response.Cookies.Delete(JwtSessionIssuer.CookieName, CookieOptions(context, DateTimeOffset.UtcNow));
            if (oidcEnabled)
                await context.SignOutAsync(OidcIdentitySettings.ExternalCookieScheme);
            return Results.NoContent();
        })
        .AllowAnonymous()
        .WithName("LogoutAccount");

        group.MapGet("/me", GetCurrentUser)
            .RequireAuthorization()
            .WithName("GetCurrentAccount");

        group.MapGet("/tenant", (ClaimsPrincipal principal) =>
        {
            var tenantId = principal.FindFirstValue(JwtSessionIssuer.TenantIdClaim);
            return Guid.TryParse(tenantId, out var id)
                ? Results.Ok(new { tenantId = id })
                : Results.Forbid();
        })
        .RequireAuthorization(policy => policy.RequireRole("tenant-admin"))
        .WithName("GetCurrentTenant");

        return endpoints;
    }

    private static async Task<IResult> CompleteOidcSignInAsync(
        string? returnUrl,
        HttpContext context,
        IOidcAccountService accounts,
        JwtSessionIssuer sessions,
        CancellationToken cancellationToken)
    {
        if (!ValidLocalReturnUrl(returnUrl))
            return Results.BadRequest(new { error = "The sign-in return URL must be a local path." });

        var external = await context.AuthenticateAsync(OidcIdentitySettings.ExternalCookieScheme);
        if (!external.Succeeded || external.Principal is null)
            return Results.Unauthorized();

        try
        {
            var user = await accounts.FindOrProvisionAsync(external.Principal, cancellationToken);
            var (token, expiry) = sessions.Issue(user);
            context.Response.Cookies.Append(JwtSessionIssuer.CookieName, token, CookieOptions(context, expiry));
            await context.SignOutAsync(OidcIdentitySettings.ExternalCookieScheme);
            return Results.Redirect(returnUrl!);
        }
        catch (OidcAccountException)
        {
            await context.SignOutAsync(OidcIdentitySettings.ExternalCookieScheme);
            return Results.Forbid();
        }
    }

    private static bool ValidLocalReturnUrl(string? value) =>
        !string.IsNullOrWhiteSpace(value) && value.StartsWith('/', StringComparison.Ordinal) &&
        !value.StartsWith("//", StringComparison.Ordinal) && !value.Contains('\\') &&
        !value.Contains('\r') && !value.Contains('\n') && Uri.TryCreate(value, UriKind.Relative, out _);

    private static async Task<IResult> RegisterAsync(
        RegisterAccountRequest request,
        PlatformDbContext db,
        IPasswordHasher<PlatformUser> passwordHasher,
        JwtSessionIssuer sessions,
        HttpContext context,
        CancellationToken cancellationToken)
    {
        var errors = ValidateRegistration(request);
        if (errors.Count > 0)
            return Results.ValidationProblem(errors);

        var normalizedEmail = request.Email.Trim().ToUpperInvariant();
        if (await db.Users.AnyAsync(x => x.NormalizedEmail == normalizedEmail, cancellationToken))
            return Results.Conflict(new { error = "An account already exists for this email address." });

        var now = DateTimeOffset.UtcNow;
        var tenant = new PlatformTenant
        {
            Id = Guid.NewGuid(),
            Name = request.TenantName.Trim(),
            Slug = TenantSlug(request.TenantName, Guid.NewGuid()),
            CreatedAtUtc = now
        };
        var user = new PlatformUser
        {
            Id = Guid.NewGuid(),
            TenantId = tenant.Id,
            Email = request.Email.Trim(),
            NormalizedEmail = normalizedEmail,
            DisplayName = request.DisplayName.Trim(),
            PasswordHash = string.Empty,
            TenantRole = "tenant-admin",
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
            Tenant = tenant
        };
        user.PasswordHash = passwordHasher.HashPassword(user, request.Password);

        db.Tenants.Add(tenant);
        db.Users.Add(user);
        db.AuditEvents.Add(Audit("account.registered", tenant.Id, user.Id, user.Id.ToString(), now));
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return Results.Conflict(new { error = "An account could not be created with these details." });
        }

        return CreateSession(context, sessions, user, StatusCodes.Status201Created);
    }

    private static async Task<IResult> LoginAsync(
        LoginRequest request,
        PlatformDbContext db,
        IPasswordHasher<PlatformUser> passwordHasher,
        JwtSessionIssuer sessions,
        HttpContext context,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Email) || request.Email.Length > 254 ||
            string.IsNullOrEmpty(request.Password) || request.Password.Length > 256)
            return Results.BadRequest(new { error = "Email or password is invalid." });

        var normalizedEmail = request.Email.Trim().ToUpperInvariant();
        var user = await db.Users.SingleOrDefaultAsync(x => x.NormalizedEmail == normalizedEmail, cancellationToken);
        if (user is null || passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.Password) == PasswordVerificationResult.Failed)
        {
            var targetHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(normalizedEmail))).ToLowerInvariant();
            db.AuditEvents.Add(Audit("account.login-failed", user?.TenantId, user?.Id, targetHash, DateTimeOffset.UtcNow));
            await db.SaveChangesAsync(cancellationToken);
            return Results.Json(new { error = "Email or password is incorrect." }, statusCode: StatusCodes.Status401Unauthorized);
        }

        user.UpdatedAtUtc = DateTimeOffset.UtcNow;
        db.AuditEvents.Add(Audit("account.login-succeeded", user.TenantId, user.Id, user.Id.ToString(), user.UpdatedAtUtc));
        await db.SaveChangesAsync(cancellationToken);
        return CreateSession(context, sessions, user, StatusCodes.Status200OK);
    }

    private static IResult GetCurrentUser(ClaimsPrincipal principal, PlatformDbContext db)
    {
        var userId = principal.FindFirstValue(JwtRegisteredClaimNames.Sub);
        var tenantId = principal.FindFirstValue(JwtSessionIssuer.TenantIdClaim);
        if (!Guid.TryParse(userId, out var id) || !Guid.TryParse(tenantId, out var tenant))
            return Results.Unauthorized();

        var user = db.Users.AsNoTracking().Where(x => x.Id == id && x.TenantId == tenant)
            .Select(x => new AccountResponse(x.Id, x.TenantId, x.Email, x.DisplayName, x.TenantRole, x.CreatedAtUtc))
            .FirstOrDefault();
        return user is null ? Results.Unauthorized() : Results.Ok(user);
    }

    private static IResult CreateSession(HttpContext context, JwtSessionIssuer sessions, PlatformUser user, int status)
    {
        var (token, expiry) = sessions.Issue(user);
        context.Response.Cookies.Append(JwtSessionIssuer.CookieName, token, CookieOptions(context, expiry));
        var account = new AccountResponse(user.Id, user.TenantId, user.Email, user.DisplayName, user.TenantRole, user.CreatedAtUtc);
        return Results.Json(new SessionResponse(account, expiry), statusCode: status);
    }

    private static CookieOptions CookieOptions(HttpContext context, DateTimeOffset expires) => new()
    {
        HttpOnly = true,
        Secure = !context.RequestServices.GetRequiredService<IHostEnvironment>().IsDevelopment(),
        SameSite = SameSiteMode.Strict,
        Path = "/api",
        Expires = expires
    };

    private static PlatformAuditEvent Audit(string action, Guid? tenantId, Guid? actorId, string target, DateTimeOffset now) => new()
    {
        Id = Guid.NewGuid(),
        TenantId = tenantId,
        ActorUserId = actorId,
        Action = action,
        Target = target.Length > 160 ? target[..160] : target,
        Outcome = action.EndsWith("failed", StringComparison.Ordinal) ? "denied" : "succeeded",
        CreatedAtUtc = now
    };

    private static Dictionary<string, string[]> ValidateRegistration(RegisterAccountRequest request)
    {
        var errors = new Dictionary<string, string[]>();
        if (string.IsNullOrWhiteSpace(request.Email) || request.Email.Length > 254 || !EmailPattern().IsMatch(request.Email.Trim()))
            errors["email"] = ["Enter a valid email address (maximum 254 characters)."];
        if (request.Password is null || request.Password.Length < 12 || request.Password.Length > 256 ||
            !request.Password.Any(char.IsUpper) || !request.Password.Any(char.IsLower) ||
            !request.Password.Any(char.IsDigit) || !request.Password.Any(character => !char.IsLetterOrDigit(character)))
            errors["password"] = ["Use 12-256 characters with uppercase, lowercase, number and symbol characters."];
        if (string.IsNullOrWhiteSpace(request.DisplayName) || request.DisplayName.Trim().Length > 120)
            errors["displayName"] = ["Display name is required (maximum 120 characters)."];
        if (string.IsNullOrWhiteSpace(request.TenantName) || request.TenantName.Trim().Length > 120)
            errors["tenantName"] = ["Workspace name is required (maximum 120 characters)."];
        return errors;
    }

    private static string TenantSlug(string name, Guid suffix)
    {
        var normalized = string.Join("-", SlugPart().Matches(name.ToLowerInvariant()).Select(match => match.Value)).Trim('-');
        return $"{(normalized.Length > 50 ? normalized[..50].TrimEnd('-') : normalized)}-{suffix.ToString("N")[..8]}";
    }

    [GeneratedRegex("^[^\\s@]+@[^\\s@]+\\.[^\\s@]+$", RegexOptions.CultureInvariant)]
    private static partial Regex EmailPattern();

    [GeneratedRegex("[a-z0-9]+", RegexOptions.CultureInvariant)]
    private static partial Regex SlugPart();
}
