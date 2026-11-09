using EngineeringProducts.Api.Catalogue.Api;
using EngineeringProducts.Api.Catalogue.Application;
using EngineeringProducts.Api.Data;
using EngineeringProducts.Api.DevOps.Api;
using EngineeringProducts.Api.DataOps.Api;
using EngineeringProducts.Api.MLOps.Api;
using EngineeringProducts.Api.Marketplace.Api;
using EngineeringProducts.Api.Marketplace.Application;
using EngineeringProducts.Api.Health;
using EngineeringProducts.Api.IaC.Api;
using EngineeringProducts.Api.Products.Api;
using EngineeringProducts.Api.Products.Application;
using EngineeringProducts.Api.Products.Factory;
using EngineeringProducts.Api.Products.Storage;
using EngineeringProducts.Api.Identity.Api;
using EngineeringProducts.Api.Identity.Application;
using EngineeringProducts.Api.Identity.Domain;
using EngineeringProducts.Api.Workspaces.Api;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using System.Threading.RateLimiting;
using EngineeringProducts.Api.Secrets.Api;
using EngineeringProducts.Api.Secrets.Application;
using EngineeringProducts.Api.Integrations.Api;
using EngineeringProducts.Api.Workflows.Api;
using EngineeringProducts.Api.Workflows.Application;
using EngineeringProducts.Api.Jobs.Application;
using EngineeringProducts.Api.Notifications.Api;
using EngineeringProducts.Api.Approvals.Api;
using EngineeringProducts.Api.Artifacts.Api;
using EngineeringProducts.Api.Artifacts.Storage;
using EngineeringProducts.Api.Kubernetes.Api;
using EngineeringProducts.Api.Kubernetes.Application;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddProblemDetails();
builder.Services.AddScoped<CatalogueQueryService>();
builder.Services.AddScoped<ProductPublishingService>();
builder.Services.AddScoped<FreeAcquisitionService>();
builder.Services.AddScoped<MarketplaceDownloadService>();
builder.Services.AddSingleton<SecretVault>();
builder.Services.AddSingleton<IPlatformJobQueue, PlatformJobQueue>();
builder.Services.AddScoped<PlatformJobProcessor>();
builder.Services.AddHttpClient<IKubernetesApiClient, KubernetesApiClient>(client =>
    client.Timeout = TimeSpan.FromSeconds(12))
    .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
builder.Services.AddHostedService<PlatformJobWorker>();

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

var registryRoot = builder.Configuration["ArtifactStorage:RegistryRootPath"] ??
    Path.Combine(artifactStorageOptions.RootPath, "registry");
builder.Services.AddSingleton<IPlatformArtifactStore>(new FileSystemPlatformArtifactStore(registryRoot));

var authority = builder.Configuration["Authentication:Authority"];
var audience = builder.Configuration["Authentication:Audience"];
builder.Services.AddSingleton<IPasswordHasher<PlatformUser>, PasswordHasher<PlatformUser>>();
var localSessionsEnabled = builder.Environment.IsDevelopment() || builder.Environment.IsEnvironment("Testing");
JwtSessionIssuer? localSessions = null;
if (localSessionsEnabled)
{
    localSessions = new JwtSessionIssuer(builder.Configuration, builder.Environment);
    builder.Services.AddSingleton(localSessions);
}
builder.Services.AddAuthentication(options =>
    {
        options.DefaultAuthenticateScheme = "PlatformAuth";
        options.DefaultChallengeScheme = "PlatformAuth";
    })
    .AddPolicyScheme("PlatformAuth", "External bearer or local development session", options =>
    {
        options.ForwardDefaultSelector = context =>
            context.Request.Headers.ContainsKey("Authorization") ||
            !localSessionsEnabled ||
            !context.Request.Cookies.ContainsKey(JwtSessionIssuer.CookieName)
                ? JwtBearerDefaults.AuthenticationScheme
                : "LocalSession";
    })
    .AddJwtBearer(JwtBearerDefaults.AuthenticationScheme, options =>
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
        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = SuspendedAccountTokenGuard.ValidateAsync
        };
    });
if (localSessions is not null)
{
    builder.Services.AddAuthentication()
        .AddJwtBearer("LocalSession", options =>
        {
            options.MapInboundClaims = false;
            options.TokenValidationParameters = localSessions.ValidationParameters;
            options.Events = new JwtBearerEvents
            {
                OnMessageReceived = context =>
                {
                    if (context.Request.Cookies.TryGetValue(JwtSessionIssuer.CookieName, out var token))
                        context.Token = token;
                    return Task.CompletedTask;
                },
                OnTokenValidated = SuspendedAccountTokenGuard.ValidateAsync
            };
        });
}
builder.Services.AddAuthorizationBuilder()
    .AddPolicy(ProductAuthorizationPolicies.Vendor, policy =>
        policy.RequireAuthenticatedUser().RequireClaim("sub").RequireRole("vendor"))
    .AddPolicy(ProductAuthorizationPolicies.Publisher, policy =>
        policy.RequireAuthenticatedUser().RequireClaim("sub").RequireAssertion(context =>
            context.User.IsInRole("product-publisher") || context.User.IsInRole("vendor")))
    .AddPolicy("TenantAdmin", policy =>
        policy.RequireAuthenticatedUser().RequireRole("tenant-admin"))
    .AddPolicy("PlatformAdmin", policy =>
        policy.RequireAuthenticatedUser().RequireAssertion(context =>
            AdminEndpoints.HasAnyRole(context.User, "support-admin", "product-moderator", "finance-admin", "platform-admin", "super-admin")));
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("identity-auth", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown-client",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 10,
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
app.MapVendorCatalogueEndpoints();
app.MapProductFactoryEndpoints();
app.MapMarketplaceEndpoints();
app.MapDevOpsEndpoints();
app.MapDataOpsEndpoints();
app.MapDataOpsDeploymentEndpoints();
app.MapDataOpsRunEndpoints();
app.MapMLOpsEndpoints();
app.MapInfrastructureEndpoints();
app.MapInfrastructureWorkspaceEndpoints();
app.MapInfrastructureExecutionEndpoints();
app.MapIdentityEndpoints(builder.Environment);
app.MapAdminEndpoints();
app.MapAdminOperationsEndpoints();
app.MapAuditEndpoints();
app.MapWorkspaceEndpoints();
app.MapSecretEndpoints();
app.MapIntegrationEndpoints();
app.MapWorkflowEndpoints();
app.MapNotificationEndpoints();
app.MapApprovalEndpoints();
app.MapArtifactEndpoints();
app.MapKubernetesEndpoints();

app.Run();

public partial class Program { }
