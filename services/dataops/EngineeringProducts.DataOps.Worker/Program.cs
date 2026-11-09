using EngineeringProducts.Api.Data;
using EngineeringProducts.Api.Secrets.Application;
using EngineeringProducts.DataOps.Worker;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
var connectionString = builder.Configuration.GetConnectionString("Postgres")
    ?? throw new InvalidOperationException("ConnectionStrings:Postgres is required.");
builder.Services.AddDbContext<PlatformDbContext>(options => options.UseNpgsql(connectionString));
builder.Services.AddSingleton<SecretVault>();
builder.Services.AddHostedService<DataOpsPipelineWorker>();

var app = builder.Build();
app.MapGet("/health/live", () => Results.Ok(new { status = "healthy" }));
app.MapGet("/metrics", () => Results.Text(DataOpsMetrics.Render(), "text/plain; version=0.0.4; charset=utf-8"));
await app.RunAsync();
