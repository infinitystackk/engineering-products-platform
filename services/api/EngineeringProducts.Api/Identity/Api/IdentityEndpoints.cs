using System.IdentityModel.Tokens.Jwt;
using System.Security.Cryptography;
using System.Security.Claims;
using System.Text;
using System.Text.RegularExpressions;
using System.Text.Json;
using EngineeringProducts.Api.Data;
using EngineeringProducts.Api.Approvals.Domain;
using EngineeringProducts.Api.Identity.Application;
using EngineeringProducts.Api.Identity.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace EngineeringProducts.Api.Identity.Api;

public sealed record RegisterAccountRequest(string Email, string Password, string DisplayName, string TenantName);
public sealed record LoginRequest(string Email, string Password);
public sealed record AccountResponse(Guid UserId, Guid TenantId, string Email, string DisplayName, string TenantRole, bool IsVendor, bool IsVendorSuspended, DateTimeOffset CreatedAtUtc);
public sealed record SessionResponse(AccountResponse User, DateTimeOffset ExpiresAtUtc);
public sealed record UpdateProfileRequest(string DisplayName);
public sealed record VendorOnboardingRequest(string BusinessName, string? Website, string Reason);
public sealed record VendorOnboardingResponse(Guid Id, string BusinessName, string? Website, string Reason, string Status, DateTimeOffset CreatedAtUtc, DateTimeOffset? DecidedAtUtc);
public sealed record VendorOnboardingDetails(string BusinessName, string? Website, string Reason);

public static partial class IdentityEndpoints
{
    public static IEndpointRouteBuilder MapIdentityEndpoints(this IEndpointRouteBuilder endpoints, IHostEnvironment environment)
    {
        var group = endpoints.MapGroup("/api/identity");

        if (environment.IsDevelopment() || environment.IsEnvironment("Testing"))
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

        group.MapPost("/logout", (HttpContext context) =>
        {
            context.Response.Cookies.Delete(JwtSessionIssuer.CookieName, CookieOptions(context, DateTimeOffset.UtcNow));
            return Results.NoContent();
        })
        .AllowAnonymous()
        .WithName("LogoutAccount");

        group.MapGet("/me", GetCurrentUser)
            .RequireAuthorization()
            .WithName("GetCurrentAccount");

        group.MapPut("/profile", UpdateProfileAsync)
            .RequireAuthorization()
            .WithName("UpdateCurrentProfile");

        group.MapGet("/vendor-onboarding", GetVendorOnboardingAsync)
            .RequireAuthorization()
            .WithName("GetVendorOnboardingStatus");

        group.MapPost("/vendor-onboarding", RequestVendorOnboardingAsync)
            .RequireAuthorization()
            .WithName("RequestVendorOnboarding");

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

        if (user.IsSuspended)
        {
            db.AuditEvents.Add(Audit("account.login-failed", user.TenantId, user.Id, user.Id.ToString(), DateTimeOffset.UtcNow));
            await db.SaveChangesAsync(cancellationToken);
            return Results.Json(new { error = "Email or password is incorrect." }, statusCode: StatusCodes.Status401Unauthorized);
        }

        user.UpdatedAtUtc = DateTimeOffset.UtcNow;
        db.AuditEvents.Add(Audit("account.login-succeeded", user.TenantId, user.Id, user.Id.ToString(), user.UpdatedAtUtc));
        await db.SaveChangesAsync(cancellationToken);
        return CreateSession(context, sessions, user, StatusCodes.Status200OK);
    }

    private static async Task<IResult> UpdateProfileAsync(UpdateProfileRequest request, ClaimsPrincipal principal, PlatformDbContext db, CancellationToken token)
    {
        if (!TryAccountContext(principal, out var userId, out var tenantId)) return Results.Unauthorized();
        var displayName = request.DisplayName?.Trim();
        if (string.IsNullOrWhiteSpace(displayName) || displayName.Length > 120)
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["displayName"] = ["Display name is required and must be at most 120 characters."] });
        var user = await db.Users.SingleOrDefaultAsync(x => x.Id == userId && x.TenantId == tenantId, token);
        if (user is null) return Results.Unauthorized();
        user.DisplayName = displayName;
        user.UpdatedAtUtc = DateTimeOffset.UtcNow;
        db.AuditEvents.Add(Audit("account.profile-updated", tenantId, userId, userId.ToString(), user.UpdatedAtUtc));
        await db.SaveChangesAsync(token);
        return Results.Ok(new AccountResponse(user.Id, user.TenantId, user.Email, user.DisplayName, user.TenantRole, user.IsVendor, user.IsVendorSuspended, user.CreatedAtUtc));
    }

    private static async Task<IResult> GetVendorOnboardingAsync(ClaimsPrincipal principal, PlatformDbContext db, CancellationToken token)
    {
        if (!TryAccountContext(principal, out var userId, out var tenantId)) return Results.Unauthorized();
        var request = await db.Approvals.AsNoTracking().Where(x => x.TenantId == tenantId && x.RequestedBySubjectId == userId.ToString() && x.Action == "vendor.onboarding").OrderByDescending(x => x.CreatedAtUtc).FirstOrDefaultAsync(token);
        return request is null ? Results.NoContent() : Results.Ok(ToVendorOnboardingResponse(request));
    }

    private static async Task<IResult> RequestVendorOnboardingAsync(VendorOnboardingRequest request, ClaimsPrincipal principal, PlatformDbContext db, CancellationToken token)
    {
        if (!TryAccountContext(principal, out var userId, out var tenantId)) return Results.Unauthorized();
        var businessName = request.BusinessName?.Trim();
        var website = request.Website?.Trim();
        var reason = request.Reason?.Trim();
        var validWebsite = string.IsNullOrEmpty(website) || (website.Length <= 240 && Uri.TryCreate(website, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps));
        if (string.IsNullOrWhiteSpace(businessName) || businessName.Length > 120 || !validWebsite || string.IsNullOrWhiteSpace(reason) || reason.Length > 600)
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["vendorOnboarding"] = ["Provide a business name (maximum 120 characters), an optional HTTP(S) website (maximum 240 characters), and a reason (maximum 600 characters)."] });
        var detailsJson = JsonSerializer.Serialize(new VendorOnboardingDetails(businessName, website, reason));
        if (detailsJson.Length > 1000)
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["vendorOnboarding"] = ["The combined vendor application details are too long."] });
        var existing = await db.Approvals.Where(x => x.TenantId == tenantId && x.RequestedBySubjectId == userId.ToString() && x.Action == "vendor.onboarding" && (x.Status == "pending" || x.Status == "approved")).OrderByDescending(x => x.CreatedAtUtc).FirstOrDefaultAsync(token);
        if (existing is not null) return Results.Conflict(ToVendorOnboardingResponse(existing));
        var now = DateTimeOffset.UtcNow;
        var approval = new PlatformApprovalRequest { Id = Guid.NewGuid(), TenantId = tenantId, RequestedBySubjectId = userId.ToString(), RequiredRole = "product-moderator", Action = "vendor.onboarding", Resource = userId.ToString(), Reason = detailsJson, Status = "pending", CreatedAtUtc = now };
        db.Approvals.Add(approval);
        db.AuditEvents.Add(Audit("vendor.onboarding-requested", tenantId, userId, approval.Id.ToString(), now));
        await db.SaveChangesAsync(token);
        return Results.Created("/api/identity/vendor-onboarding", ToVendorOnboardingResponse(approval));
    }

    private static VendorOnboardingResponse ToVendorOnboardingResponse(PlatformApprovalRequest request)
    {
        var details = JsonSerializer.Deserialize<VendorOnboardingDetails>(request.Reason)
            ?? new VendorOnboardingDetails("Vendor application", null, "Details unavailable.");
        return new VendorOnboardingResponse(request.Id, details.BusinessName, details.Website, details.Reason, request.Status, request.CreatedAtUtc, request.DecidedAtUtc);
    }

    private static bool TryAccountContext(ClaimsPrincipal principal, out Guid userId, out Guid tenantId)
    {
        var hasUser = Guid.TryParse(principal.FindFirstValue(JwtRegisteredClaimNames.Sub), out userId);
        var hasTenant = Guid.TryParse(principal.FindFirstValue(JwtSessionIssuer.TenantIdClaim), out tenantId);
        return hasUser && hasTenant;
    }
    private static IResult GetCurrentUser(ClaimsPrincipal principal, PlatformDbContext db)
    {
        var userId = principal.FindFirstValue(JwtRegisteredClaimNames.Sub);
        var tenantId = principal.FindFirstValue(JwtSessionIssuer.TenantIdClaim);
        if (!Guid.TryParse(userId, out var id) || !Guid.TryParse(tenantId, out var tenant))
            return Results.Unauthorized();

        var user = db.Users.AsNoTracking().Where(x => x.Id == id && x.TenantId == tenant)
            .Select(x => new AccountResponse(x.Id, x.TenantId, x.Email, x.DisplayName, x.TenantRole, x.IsVendor, x.IsVendorSuspended, x.CreatedAtUtc))
            .FirstOrDefault();
        return user is null ? Results.Unauthorized() : Results.Ok(user);
    }

    private static IResult CreateSession(HttpContext context, JwtSessionIssuer sessions, PlatformUser user, int status)
    {
        var (token, expiry) = sessions.Issue(user);
        context.Response.Cookies.Append(JwtSessionIssuer.CookieName, token, CookieOptions(context, expiry));
        var account = new AccountResponse(user.Id, user.TenantId, user.Email, user.DisplayName, user.TenantRole, user.IsVendor, user.IsVendorSuspended, user.CreatedAtUtc);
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
