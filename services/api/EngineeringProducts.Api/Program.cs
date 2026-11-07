using EngineeringProducts.Api.Catalogue.Api;
using EngineeringProducts.Api.Catalogue.Application;
using EngineeringProducts.Api.Data;
using EngineeringProducts.Api.DevOps.Api;
using EngineeringProducts.Api.Health;
using EngineeringProducts.Api.IaC.Api;
using EngineeringProducts.Api.Products.Api;
using EngineeringProducts.Api.Products.Application;
using EngineeringProducts.Api.Products.Factory;
using EngineeringProducts.Api.Products.Storage;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddProblemDetails();
builder.Services.AddScoped<CatalogueQueryService>();
builder.Services.AddScoped<ProductPublishingService>();

var packageConfiguration = builder.Configuration.GetSection("ProductPackages");
var packageDefaults = new ProductPackageInspectionOptions();
var inspectionOptions = new ProductPackageInspectionOptions
{
    MaxPackageBytes = packageConfiguration.GetValue<long?>(nameof(ProductPackageInspectionOptions.MaxPackageBytes)) ?? packageDefaults.MaxPackageBytes,
    MaxArchiveEntries = packageConfiguration.GetValue<int?>(nameof(ProductPackageInspectionOptions.MaxArchiveEntries)) ?? packageDefaults.MaxArchiveEntries,
    MaxExpandedBytes = packageConfiguration.GetValue<long?>(nameof(ProductPackageInspectionOptions.MaxExpandedBytes)) ?? packageDefaults.MaxExpandedBytes,
    MaxEntryBytes = packageConfiguration.GetValue<long?>(nameof(ProductPackageInspectionOptions.MaxEntryBytes)) ?? packageDefaults.MaxEntryBytes
};
builder.Services.AddSingleton(inspectionOptions);
builder.Services.AddSingleton<ProductPackageInspector>();

var artifactStorageDefaults = new ProductArtifactStorageOptions();
var artifactStorageOptions = new ProductArtifactStorageOptions
{
    RootPath = builder.Configuration["ArtifactStorage:RootPath"] ?? artifactStorageDefaults.RootPath
};
builder.Services.AddSingleton(artifactStorageOptions);
builder.Services.AddSingleton<IProductArtifactStore>(
    new FileSystemProductArtifactStore(artifactStorageOptions.RootPath));

var authority = builder.Configuration["Authentication:Authority"];
var audience = builder.Configuration["Authentication:Audience"];
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.Authority = authority;
        options.Audience = audience;
        options.RequireHttpsMetadata = true;
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateIssuerSigningKey = true,
            ValidateLifetime = true,
            NameClaimType = "sub",
            RoleClaimType = "role"
        };
    });
builder.Services.AddAuthorizationBuilder()
    .AddPolicy(ProductAuthorizationPolicies.Vendor, policy =>
        policy.RequireAuthenticatedUser().RequireClaim("sub").RequireRole("vendor"))
    .AddPolicy(ProductAuthorizationPolicies.Publisher, policy =>
        policy.RequireAuthenticatedUser().RequireClaim("sub").RequireRole("product-publisher"));

var connectionString = builder.Configuration.GetConnectionString("Postgres");
if (!string.IsNullOrWhiteSpace(connectionString))
{
    builder.Services.AddDbContext<PlatformDbContext>(options => options.UseNpgsql(connectionString));
}
else if (builder.Environment.IsEnvironment("Testing"))
{
    builder.Services.AddDbContext<PlatformDbContext>(options =>
        options.UseInMemoryDatabase("engineering-products-platform-tests"));
}
else
{
    throw new InvalidOperationException(
        "ConnectionStrings:Postgres must be configured outside the Testing environment.");
}

builder.Services.AddHealthChecks()
    .AddCheck("live", () => HealthCheckResult.Healthy(), tags: ["live"])
    .AddCheck<DatabaseHealthCheck>("postgresql", tags: ["ready"]);

var app = builder.Build();

app.UseExceptionHandler();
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

app.Run();

public partial class Program { }
