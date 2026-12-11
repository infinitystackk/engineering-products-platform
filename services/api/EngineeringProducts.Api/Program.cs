using EngineeringProducts.Api.Data;
using EngineeringProducts.Api.Catalogue.Api;
using EngineeringProducts.Api.Catalogue.Application;
using EngineeringProducts.Api.Products.Factory;
using EngineeringProducts.Api.Products.Application;
using EngineeringProducts.Api.Products.Api;
using EngineeringProducts.Api.Health;
using EngineeringProducts.Api.DevOps.Api;
using EngineeringProducts.Api.IaC.Api;
using EngineeringProducts.Api.Identity.Api;
using EngineeringProducts.Api.Identity.Application;
using EngineeringProducts.Api.Identity.Domain;
using EngineeringProducts.Api.Workspaces.Api;
using EngineeringProducts.Api.ProductFactory.Api;
using EngineeringProducts.Api.ProductFactory.Application;
using EngineeringProducts.Api.Commerce.Api;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Amazon.Lambda.AspNetCoreServer.Hosting;
using Amazon;
using Amazon.RDS.Util;
using Amazon.SecretsManager;
using Amazon.SecretsManager.Model;
using Npgsql;
using System.Threading.RateLimiting;

if (args is ["--migrate-database"])
{
    var configuration = new ConfigurationBuilder().AddEnvironmentVariables().Build();
    var migrationConnection = configuration.GetConnectionString("Postgres");
    if (string.IsNullOrWhiteSpace(migrationConnection))
        throw new InvalidOperationException("Migration requires ConnectionStrings__Postgres.");

    var options = new DbContextOptionsBuilder<PlatformDbContext>()
        .UseNpgsql(migrationConnection)
        .Options;
    await using var database = new PlatformDbContext(options);
    await database.Database.MigrateAsync();
    return;
}

var builder = WebApplication.CreateBuilder(args);
var hostedPreview = HostedMarketplacePreview.Enabled(builder.Environment, builder.Configuration);
var sandboxCommerce = SandboxCommerceEndpoints.Enabled(builder.Environment, builder.Configuration);
var oidcIdentitySettings = OidcIdentitySettings.Read(builder.Configuration);
if (sandboxCommerce)
{
    if (builder.Environment.IsEnvironment("MarketplaceSandbox") &&
        (!string.Equals(builder.Configuration["ProductRegistry:StorageProvider"], "AzureBlob", StringComparison.OrdinalIgnoreCase)
         || string.IsNullOrWhiteSpace(builder.Configuration["ProductRegistry:AzureBlobAccount"])))
        throw new InvalidOperationException("MarketplaceSandbox requires explicit private Azure Blob storage.");
    if (builder.Environment.IsEnvironment("MarketplaceSandbox"))
        EngineeringProducts.Api.Commerce.Application.StripeSandboxPayments.ValidateConfiguration(builder.Configuration);
    builder.Services.AddSingleton(TimeProvider.System);
    builder.Services.AddScoped<EngineeringProducts.Api.Commerce.Application.SandboxOrderProcessor>();
    builder.Services.AddHttpClient<EngineeringProducts.Api.Commerce.Application.StripeSandboxPayments>(client =>
        client.Timeout = TimeSpan.FromSeconds(15)).ConfigurePrimaryHttpMessageHandler(() =>
            new SocketsHttpHandler { AllowAutoRedirect = false });
}

builder.Services.AddAWSLambdaHosting(LambdaEventSource.HttpApi);

var signingKeySecretArn = builder.Configuration["Authentication:Jwt:SigningKeySecretArn"];
if (!string.IsNullOrWhiteSpace(signingKeySecretArn))
{
    var region = RegionEndpoint.GetBySystemName(builder.Configuration["Database:AwsRegion"] ?? "ap-south-1");
    using var secretsManager = new AmazonSecretsManagerClient(region);
    var signingKeyResponse = await secretsManager.GetSecretValueAsync(new GetSecretValueRequest
    {
        SecretId = signingKeySecretArn
    });
    if (string.IsNullOrWhiteSpace(signingKeyResponse.SecretString))
        throw new InvalidOperationException("The configured JWT signing secret is empty.");
    builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
    {
        ["Authentication:Jwt:SigningKey"] = signingKeyResponse.SecretString
    });
}

builder.Services.AddProblemDetails();
builder.Services.AddAntiforgery(options =>
{
    options.HeaderName = "X-CSRF-TOKEN";
    options.Cookie.Name = "engineering_platform_csrf";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Strict;
});
builder.Services.AddScoped<CatalogueQueryService>();
builder.Services.AddScoped<ProductFactoryWorkflowService>();
builder.Services.AddHttpClient<IPublicIssueResearchSource, GitHubIssueResearchSource>(client =>
    client.Timeout = TimeSpan.FromSeconds(12));
builder.Services.AddSingleton<ProductPackageInspectionOptions>();
builder.Services.AddSingleton<ProductPackageInspector>();
builder.Services.AddSingleton<IClamAvScanner, ClamAvScanner>();
builder.Services.AddSingleton<IPasswordHasher<PlatformUser>, PasswordHasher<PlatformUser>>();
builder.Services.AddScoped<IOidcAccountService, OidcAccountService>();
var jwtSessionIssuer = new JwtSessionIssuer(builder.Configuration, builder.Environment);
builder.Services.AddSingleton(jwtSessionIssuer);
var authentication = builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = jwtSessionIssuer.ValidationParameters;
        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                if (context.Request.Cookies.TryGetValue(JwtSessionIssuer.CookieName, out var token))
                    context.Token = token;
                return Task.CompletedTask;
            }
        };
    });
if (oidcIdentitySettings is not null)
{
    authentication
        .AddCookie(OidcIdentitySettings.ExternalCookieScheme, options =>
        {
            options.Cookie.Name = "engineering_platform_oidc";
            options.Cookie.HttpOnly = true;
            options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            options.Cookie.SameSite = SameSiteMode.Lax;
            options.Cookie.Path = "/api/identity/oidc";
            options.ExpireTimeSpan = TimeSpan.FromMinutes(10);
            options.SlidingExpiration = false;
        })
        .AddOpenIdConnect(OidcIdentitySettings.Scheme, options =>
        {
            options.SignInScheme = OidcIdentitySettings.ExternalCookieScheme;
            options.Authority = oidcIdentitySettings.Authority;
            options.ClientId = oidcIdentitySettings.ClientId;
            options.ClientSecret = oidcIdentitySettings.ClientSecret;
            options.CallbackPath = oidcIdentitySettings.CallbackPath;
            options.RequireHttpsMetadata = true;
            options.ResponseType = "code";
            options.UsePkce = true;
            options.SaveTokens = false;
            options.GetClaimsFromUserInfoEndpoint = true;
            options.MapInboundClaims = false;
            options.TokenValidationParameters.ValidateIssuer = true;
            options.TokenValidationParameters.ValidateAudience = true;
            options.TokenValidationParameters.NameClaimType = "name";
            options.Events.OnRedirectToIdentityProvider = context =>
            {
                context.ProtocolMessage.RedirectUri = oidcIdentitySettings.RedirectUri;
                return Task.CompletedTask;
            };
            options.Scope.Clear();
            options.Scope.Add("openid");
            options.Scope.Add("profile");
            options.Scope.Add("email");
            options.Events.OnTokenValidated = context =>
            {
                if (context.Principal?.Identity is System.Security.Claims.ClaimsIdentity identity && !string.IsNullOrWhiteSpace(context.SecurityToken.Issuer))
                    identity.AddClaim(new System.Security.Claims.Claim("epp_oidc_issuer", context.SecurityToken.Issuer));
                else
                    context.Fail("The validated identity did not include an issuer.");
                return Task.CompletedTask;
            };
        });
}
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
    options.AddPolicy("product-factory-research", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown-client",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 5,
            Window = TimeSpan.FromMinutes(10),
            QueueLimit = 0,
            AutoReplenishment = true
        }));
    options.AddPolicy("marketplace-download", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirst("sub")?.Value ?? $"ip:{context.Connection.RemoteIpAddress}",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 30,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0,
            AutoReplenishment = true
        }));
    options.AddPolicy("marketplace-write", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirst("sub")?.Value ?? $"ip:{context.Connection.RemoteIpAddress}",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 60,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0,
            AutoReplenishment = true
        }));
});

var connectionString = builder.Configuration.GetConnectionString("Postgres");
if (!string.IsNullOrWhiteSpace(connectionString))
{
    if (builder.Configuration.GetValue<bool>("Database:IamAuthentication"))
    {
        var dataSourceBuilder = new NpgsqlDataSourceBuilder(connectionString);
        var region = RegionEndpoint.GetBySystemName(builder.Configuration["Database:AwsRegion"] ?? "ap-south-1");
        dataSourceBuilder.UsePeriodicPasswordProvider((settings, _) =>
        {
            var token = RDSAuthTokenGenerator.GenerateAuthToken(region, settings.Host!, settings.Port, settings.Username!);
            return ValueTask.FromResult(token);
        }, TimeSpan.FromMinutes(10), TimeSpan.FromSeconds(30));
        var dataSource = dataSourceBuilder.Build();
        builder.Services.AddSingleton(dataSource);
        builder.Services.AddDbContext<PlatformDbContext>(options => options.UseNpgsql(dataSource));
    }
    else
    {
        builder.Services.AddDbContext<PlatformDbContext>(options => options.UseNpgsql(connectionString));
    }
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
app.Use(async (context, next) =>
{
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["X-Frame-Options"] = "DENY";
    context.Response.Headers["Referrer-Policy"] = "no-referrer";
    context.Response.Headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
    if (!app.Environment.IsDevelopment() && context.Request.IsHttps)
        context.Response.Headers["Strict-Transport-Security"] = "max-age=31536000; includeSubDomains";
    await next();
});
app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();
app.UseAntiforgery();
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
app.MapMarketplaceReviewEndpoints();
app.MapMarketplaceOwnerEndpoints();
app.MapCommerceEndpoints(builder.Environment, sandboxCommerce, hostedPreview);
if (sandboxCommerce) app.MapSandboxCommerce();
app.MapProductFactoryEndpoints();
app.MapProductFactoryWorkflowEndpoints();
app.MapDevOpsEndpoints();
app.MapInfrastructureEndpoints();
app.MapIdentityEndpoints(builder.Environment, sandboxCommerce || hostedPreview, oidcIdentitySettings is not null);
app.MapWorkspaceEndpoints();

app.Run();

public partial class Program { }
