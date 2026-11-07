using System.IdentityModel.Tokens.Jwt;
using EngineeringProducts.Api.Data;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;

namespace EngineeringProducts.Api.Identity.Application;

public static class SuspendedAccountTokenGuard
{
    public static async Task ValidateAsync(TokenValidatedContext context)
    {
        if (!Guid.TryParse(context.Principal?.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, out var userId))
            return;
        var db = context.HttpContext.RequestServices.GetRequiredService<PlatformDbContext>();
        var suspended = await db.Users.AsNoTracking().AnyAsync(x => x.Id == userId && x.IsSuspended, context.HttpContext.RequestAborted);
        if (suspended)
            context.Fail("This account has been suspended.");
    }
}
