using System.Security.Claims;
using EngineeringProducts.Api.Data;
using EngineeringProducts.Api.Identity.Domain;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace EngineeringProducts.Api.Identity.Application;

public interface IOidcAccountService
{
    Task<PlatformUser> FindOrProvisionAsync(ClaimsPrincipal principal, CancellationToken cancellationToken);
}

public sealed class OidcAccountService(PlatformDbContext db) : IOidcAccountService
{
    public async Task<PlatformUser> FindOrProvisionAsync(ClaimsPrincipal principal, CancellationToken cancellationToken)
    {
        var issuer = principal.FindFirstValue("epp_oidc_issuer");
        var subject = principal.FindFirstValue("sub");
        var email = principal.FindFirstValue("email")?.Trim();
        var verifiedEmail = principal.FindFirstValue("email_verified");
        var displayName = principal.FindFirstValue("name")?.Trim();

        if (string.IsNullOrWhiteSpace(issuer) || issuer.Length > 512 ||
            string.IsNullOrWhiteSpace(subject) || subject.Length > 256 ||
            string.IsNullOrWhiteSpace(email) || email.Length > 254 ||
            !string.Equals(verifiedEmail, "true", StringComparison.OrdinalIgnoreCase) ||
            string.IsNullOrWhiteSpace(displayName) || displayName.Length > 120)
            throw new OidcAccountException("The identity provider did not return a verified email and valid profile.");

        var existing = await db.Users.SingleOrDefaultAsync(
            user => user.ExternalIssuer == issuer && user.ExternalSubject == subject,
            cancellationToken);
        if (existing is not null)
            return existing;

        var normalizedEmail = email.ToUpperInvariant();
        if (await db.Users.AnyAsync(user => user.NormalizedEmail == normalizedEmail, cancellationToken))
            throw new OidcAccountException("This email already belongs to an account. Sign in with its existing identity provider or contact support to link accounts.");

        var now = DateTimeOffset.UtcNow;
        var tenant = new PlatformTenant
        {
            Id = Guid.NewGuid(),
            Name = $"{displayName}'s workspace".Length <= 120 ? $"{displayName}'s workspace" : displayName,
            Slug = $"workspace-{Guid.NewGuid():N}"[..17],
            CreatedAtUtc = now
        };
        var user = new PlatformUser
        {
            Id = Guid.NewGuid(),
            TenantId = tenant.Id,
            Email = email,
            NormalizedEmail = normalizedEmail,
            DisplayName = displayName,
            PasswordHash = string.Empty,
            TenantRole = "tenant-admin",
            ExternalIssuer = issuer,
            ExternalSubject = subject,
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
            Tenant = tenant
        };

        db.Tenants.Add(tenant);
        db.Users.Add(user);
        db.AuditEvents.Add(new PlatformAuditEvent
        {
            Id = Guid.NewGuid(),
            TenantId = tenant.Id,
            ActorUserId = user.Id,
            Action = "account.oidc-registered",
            Target = user.Id.ToString(),
            Outcome = "succeeded",
            CreatedAtUtc = now
        });
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return user;
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            var raced = await db.Users.AsNoTracking().SingleOrDefaultAsync(
                candidate => candidate.ExternalIssuer == issuer && candidate.ExternalSubject == subject,
                cancellationToken);
            if (raced is not null)
                return raced;

            throw new OidcAccountException("An account already exists for this email. External sign-in will not link accounts by email.");
        }
    }
}

public sealed class OidcAccountException(string message) : Exception(message);
