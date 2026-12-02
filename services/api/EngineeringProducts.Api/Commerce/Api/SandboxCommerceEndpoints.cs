using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using EngineeringProducts.Api.Commerce.Application;
using EngineeringProducts.Api.Commerce.Domain;
using EngineeringProducts.Api.Data;
using EngineeringProducts.Api.Identity.Application;
using EngineeringProducts.Api.Products.Application;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EngineeringProducts.Api.Commerce.Api;

public static class SandboxCommerceEndpoints
{
    public static bool Enabled(IHostEnvironment environment, IConfiguration configuration) =>
        (environment.IsDevelopment() || environment.IsEnvironment("MarketplaceSandbox")) &&
        configuration.GetValue<bool>("Commerce:StripeSandbox:Enabled");

    public static void MapSandboxCommerce(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/commerce/sandbox");
        group.MapPost("/checkout/{slug}", CheckoutAsync).RequireAuthorization().RequireRateLimiting("marketplace-write");
        group.MapPost("/stripe-events", WebhookAsync).AllowAnonymous()
            .WithMetadata(new RequestSizeLimitAttribute(65_536));
        group.MapGet("/admin/orders", OrdersAsync).RequireAuthorization("TenantAdmin");
        group.MapPost("/admin/orders/{id:guid}/refund", RefundAsync)
            .RequireAuthorization("TenantAdmin").RequireRateLimiting("marketplace-write");
    }

    private static async Task<IResult> CheckoutAsync(string slug, HttpContext request, ClaimsPrincipal principal,
        PlatformDbContext db, IConfiguration configuration, IWebHostEnvironment environment, StripeSandboxPayments stripe,
        TimeProvider clock, CancellationToken token)
    {
        if (!ExplicitAction(request)) return Results.BadRequest();
        if (!Guid.TryParse(principal.FindFirstValue(JwtRegisteredClaimNames.Sub), out var user) ||
            !Guid.TryParse(principal.FindFirstValue(JwtSessionIssuer.TenantIdClaim), out var tenant) ||
            !await db.Users.AnyAsync(x => x.Id == user && x.TenantId == tenant, token))
            return Results.Unauthorized();

        var listing = await (
            from product in db.Products.AsNoTracking()
            join catalogue in db.CatalogueListings.AsNoTracking() on product.Id equals catalogue.ProductId
            join release in db.ProductReleases.AsNoTracking() on product.Id equals release.ProductId
            where product.Slug == slug && catalogue.IsPublished && release.Status == "published" && release.PublishedAtUtc != null
            orderby release.PublishedAtUtc descending
            select new { Product = product, Listing = catalogue, Release = release }
        ).FirstOrDefaultAsync(token);
        if (listing is null || listing.Listing.PriceMinorUnits <= 0) return Results.NotFound();
        if (!(environment.IsDevelopment() &&
              configuration.GetValue<bool>("Commerce:StripeSandbox:AllowLocalTestArtifacts")) &&
            !AzureBlobArtifactStorage.IsConfigured(configuration))
            return Results.Problem("Private shared artifact storage is required.", statusCode: 503);
        var location = ProductArtifactStorage.Resolve(configuration, environment, listing.Release.ArtifactRelativePath);
        if (location is null || !await ProductArtifactStorage.VerifySha256Async(location, listing.Release.ArtifactSha256, token))
            return Results.Conflict(new { error = "No verified artifact is available." });

        var order = await db.CommercePurchases.SingleOrDefaultAsync(x => x.TenantId == tenant && x.UserId == user &&
            x.ProductReleaseId == listing.Release.Id &&
            (x.PaymentStatus == "sandbox-pending" || x.PaymentStatus == "sandbox-completed" ||
             x.PaymentStatus == "sandbox-refund-pending"), token);
        if (order is not null && order.PaymentStatus != "sandbox-pending") return Results.Conflict();
        if (order is null)
        {
            var amount = listing.Listing.PriceMinorUnits;
            var listingRate = configuration.GetValue("Commerce:Fees:ListingBasisPoints", 100);
            var platformRate = configuration.GetValue("Commerce:Fees:PlatformBasisPoints", 500);
            if (listingRate is < 0 or > 10_000 || platformRate is < 0 or > 10_000 || listingRate + platformRate > 10_000)
                return Results.Problem("Sandbox fee rates are invalid.", statusCode: 503);
            var listingFee = SandboxOrderProcessor.Fee(amount, listingRate);
            var platformFee = SandboxOrderProcessor.Fee(amount, platformRate);
            if (listingFee + platformFee > amount)
                return Results.Problem("Rounded fees exceed the sandbox sale amount.", statusCode: 503);
            order = new CommercePurchase
            {
                Id = Guid.NewGuid(), TenantId = tenant, UserId = user, ProductId = listing.Product.Id,
                ProductReleaseId = listing.Release.Id, Currency = listing.Listing.Currency,
                PriceMinorUnits = amount, PaymentStatus = "sandbox-pending",
                SandboxListingFeeMinorUnits = listingFee, SandboxPlatformFeeMinorUnits = platformFee,
                CreatedAtUtc = clock.GetUtcNow(),
            };
            db.CommercePurchases.Add(order);
            try { await db.SaveChangesAsync(token); }
            catch (DbUpdateException exception) when (exception.InnerException is Npgsql.PostgresException
                { SqlState: Npgsql.PostgresErrorCodes.UniqueViolation })
            {
                return Results.Conflict(new { error = "Checkout already started. Retry to resume." });
            }
        }
        try
        {
            var session = await stripe.CreateCheckoutAsync(order.Id, order.PriceMinorUnits, order.Currency,
                listing.Product.Name, token);
            if (order.SandboxCheckoutId is not null && order.SandboxCheckoutId != session.SessionId)
                return Results.Conflict();
            order.SandboxCheckoutId = session.SessionId;
            await db.SaveChangesAsync(token);
            return Results.Ok(new { orderId = order.Id, checkoutUrl = session.Url });
        }
        catch (Exception exception) when (exception is HttpRequestException or InvalidOperationException)
        {
            return Results.Problem("Sandbox checkout could not be started.", statusCode: 502);
        }
    }

    private static async Task<IResult> WebhookAsync(HttpRequest request, StripeSandboxPayments stripe,
        SandboxOrderProcessor orders, CancellationToken token)
    {
        if (!request.Headers.TryGetValue("Stripe-Signature", out var signature)) return Results.BadRequest();
        using var body = new MemoryStream();
        var buffer = new byte[8192];
        while (true)
        {
            var read = await request.Body.ReadAsync(buffer, token);
            if (read == 0) break;
            if (body.Length + read > 65_536) return Results.StatusCode(413);
            body.Write(buffer, 0, read);
        }
        var message = stripe.VerifyEvent(body.ToArray(), signature.ToString());
        if (message is null) return Results.BadRequest();
        return await orders.ProcessVerifiedEventAsync(message, token) ? Results.NoContent() : Results.Conflict();
    }

    private static async Task<IResult> OrdersAsync(ClaimsPrincipal principal, IConfiguration configuration,
        PlatformDbContext db, CancellationToken token)
    {
        if (!IsAdministrator(principal, configuration)) return Results.Forbid();
        var orders = await db.CommercePurchases.AsNoTracking().Where(x => x.PaymentStatus.StartsWith("sandbox-"))
            .OrderByDescending(x => x.CreatedAtUtc).Take(100).ToListAsync(token);
        var ids = orders.Select(x => x.Id).ToArray();
        var ledger = await db.SandboxFeeEntries.AsNoTracking().Where(x => ids.Contains(x.PurchaseId)).ToListAsync(token);
        return Results.Ok(new { orders, ledger });
    }

    private static async Task<IResult> RefundAsync(Guid id, HttpContext request, ClaimsPrincipal principal,
        IConfiguration configuration, PlatformDbContext db, StripeSandboxPayments stripe, CancellationToken token)
    {
        if (!IsAdministrator(principal, configuration)) return Results.Forbid();
        if (!ExplicitAction(request)) return Results.BadRequest();
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        var order = await db.CommercePurchases.FromSqlInterpolated(
            $"SELECT * FROM commerce.purchases WHERE \"Id\" = {id} FOR UPDATE").SingleOrDefaultAsync(token);
        if (order is null) return Results.NotFound();
        if (order.PaymentStatus == "sandbox-refund-pending") return Results.NoContent();
        if (order.PaymentStatus != "sandbox-completed" || order.SandboxPaymentIntentId is null || order.SandboxRefundId is not null)
            return Results.Conflict();
        try
        {
            order.SandboxRefundId = await stripe.RequestFullRefundAsync(order.Id, order.SandboxPaymentIntentId,
                order.PriceMinorUnits, order.Currency, token);
            order.PaymentStatus = "sandbox-refund-pending";
            await db.SaveChangesAsync(token);
            await transaction.CommitAsync(token);
            return Results.Accepted();
        }
        catch (Exception exception) when (exception is HttpRequestException or InvalidOperationException)
        {
            return Results.Problem("Sandbox refund could not be requested.", statusCode: 502);
        }
    }

    private static bool ExplicitAction(HttpContext request) => request.Request.Headers["X-Marketplace-Action"] == "sandbox";

    private static bool IsAdministrator(ClaimsPrincipal principal, IConfiguration configuration) =>
        Guid.TryParse(principal.FindFirstValue(JwtRegisteredClaimNames.Sub), out var id) &&
        configuration.GetSection("Commerce:StripeSandbox:AdministratorUserIds").GetChildren()
            .Any(x => Guid.TryParse(x.Value, out var approved) && approved == id);
}
