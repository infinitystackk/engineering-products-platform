using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using EngineeringProducts.Api.Data;
using EngineeringProducts.Api.Identity.Domain;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;

namespace EngineeringProducts.Api.Identity.Application;

public static class SuspendedAccountTokenGuard
{
    private static readonly string[] TenantRoleValues = ["tenant-admin", "product-publisher", "vendor"];

    public static async Task ValidateAsync(TokenValidatedContext context)
    {
        if (!Guid.TryParse(context.Principal?.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, out var userId))
            return;
        var db = context.HttpContext.RequestServices.GetRequiredService<PlatformDbContext>();
        var user = await db.Users.AsNoTracking()
            .Where(x => x.Id == userId)
            .Select(x => new { x.IsSuspended, x.IsVendor, x.IsVendorSuspended, x.TenantRole })
            .SingleOrDefaultAsync(context.HttpContext.RequestAborted);
        if (user is null)
            return;
        if (user.IsSuspended)
        {
            context.Fail("This account has been suspended.");
            return;
        }

        // Tenant roles and vendor membership are database-backed so role changes take effect
        // on the next request without waiting for an access token to expire.
        foreach (var identity in context.Principal!.Identities.Where(x => x.IsAuthenticated))
        {
            foreach (var claim in identity.Claims.Where(x =>
                         x.Type == JwtSessionIssuer.TenantRoleClaim && TenantRoleValues.Contains(x.Value, StringComparer.Ordinal)).ToArray())
                identity.RemoveClaim(claim);
            foreach (var claim in identity.Claims.Where(x =>
                         x.Type == "role" && x.Value == "vendor").ToArray())
                identity.RemoveClaim(claim);

            identity.AddClaim(new Claim(JwtSessionIssuer.TenantRoleClaim, user.TenantRole));
            if (user.IsVendor && !user.IsVendorSuspended)
                identity.AddClaim(new Claim(identity.RoleClaimType, "vendor"));
        }
    }
}
