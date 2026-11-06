using EngineeringProducts.Api.Data;
using EngineeringProducts.Api.Catalogue.Api;
using EngineeringProducts.Api.Catalogue.Application;
using EngineeringProducts.Api.Products.Factory;
using EngineeringProducts.Api.Products.Api;
using EngineeringProducts.Api.Health;
using EngineeringProducts.Api.DevOps.Api;
using EngineeringProducts.Api.IaC.Api;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddProblemDetails();
builder.Services.AddScoped<CatalogueQueryService>();
builder.Services.AddSingleton<ProductPackageInspectionOptions>();
builder.Services.AddSingleton<ProductPackageInspector>();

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

app.Run();

public partial class Program { }
