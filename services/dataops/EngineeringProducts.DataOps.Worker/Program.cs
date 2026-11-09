using EngineeringProducts.Api.Data;
using EngineeringProducts.Api.Secrets.Application;
using EngineeringProducts.DataOps.Worker;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

var builder = Host.CreateApplicationBuilder(args);
var connectionString = builder.Configuration.GetConnectionString("Postgres")
    ?? throw new InvalidOperationException("ConnectionStrings:Postgres is required.");
builder.Services.AddDbContext<PlatformDbContext>(options => options.UseNpgsql(connectionString));
builder.Services.AddSingleton<SecretVault>();
builder.Services.AddHostedService<DataOpsPipelineWorker>();
await builder.Build().RunAsync();
