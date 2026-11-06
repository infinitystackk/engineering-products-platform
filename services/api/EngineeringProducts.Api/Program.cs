using EngineeringProducts.Api.Data;
using EngineeringProducts.Api.Catalogue.Api;
using EngineeringProducts.Api.Catalogue.Application;
using EngineeringProducts.Api.Products.Factory;
using EngineeringProducts.Api.Products.Api;
using EngineeringProducts.Api.Health;
using EngineeringProducts.Api.DevOps.Api;
using EngineeringProducts.Api.IaC.Api;
using EngineeringProducts.Api.Identity.Api;
using EngineeringProducts.Api.Identity.Application;
using EngineeringProducts.Api.Identity.Domain;
using EngineeringProducts.Api.Workspaces.Api;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.IdentityModel.Tokens;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddProblemDetails();
builder.Services.AddScoped<CatalogueQueryService>();
builder.Services.AddSingleton<ProductPackageInspectionOptions>();
builder.Services.AddSingleton<ProductPackageInspector>();
builder.Services.AddSingleton<IPasswordHasher<PlatformUser>, PasswordHasher<PlatformUser>>();
var jwtSessionIssuer = new JwtSessionIssuer(builder.Configuration, builder.Environment);
builder.Services.AddSingleton(jwtSessionIssuer);
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = jwtSessionIssuer.ValidationParameters;
        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                if (context.Request.Cookies.TryGetValue(JwtSessionIssuer.CookieName, out var cookieToken))
                    context.Token = cookieToken;
                return Task.CompletedTask;
            }
        };
    });
builder.Services.AddAuthorization(options =>
    options.AddPolicy("TenantAdmin", policy => policy.RequireRole("tenant-admin")));
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("identity-auth", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown-client",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 30,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0,
            AutoReplenishment = true
        }));
});

var connectionString = builder.Configuration.GetConnectionString("Postgres");
if (!string.IsNullOrWhiteSpace(connectionString))
{
    builder.Services.AddDbContext<PlatformDbContext>(options => options.UseNpgsql(connectionString));
}

builder.Services.AddHealthChecks()
    .AddCheck("live", () => HealthCheckResult.Healthy(), tags: ["live"]);

if (!string.IsNullOrWhiteSpace(connectionString))
{
    builder.Services.AddHealthChecks()
        .AddCheck<DatabaseHealthCheck>("postgresql", tags: ["ready"]);
}
else
{
    builder.Services.AddHealthChecks()
        .AddCheck("database-configuration", () =>
            HealthCheckResult.Unhealthy("ConnectionStrings:Postgres is not configured."),
            tags: ["ready"]);
}

var app = builder.Build();

app.UseExceptionHandler();
app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapGet("/", () => Results.Ok(new
{
    name = "Engineering Products Platform API",
    status = "running"
})).WithName("GetServiceInfo");

app.MapHealthChecks("/health/live", new()
{
    Predicate = check => check.Tags.Contains("live")
}).WithName("Liveness");

app.MapHealthChecks("/health/ready", new()
{
    Predicate = check => check.Tags.Contains("ready")
}).WithName("Readiness");

app.MapCatalogueEndpoints();
app.MapProductFactoryEndpoints();
app.MapDevOpsEndpoints();
app.MapInfrastructureEndpoints();
app.MapIdentityEndpoints(builder.Environment);
app.MapWorkspaceEndpoints();

app.Run();

public partial class Program { }
