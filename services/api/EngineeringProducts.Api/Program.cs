var builder = WebApplication.CreateBuilder(args);

builder.Services.AddProblemDetails();
builder.Services.AddHealthChecks();

var app = builder.Build();

app.UseExceptionHandler();
app.MapGet("/", () => Results.Ok(new
{
    name = "Engineering Products Platform API",
    status = "running"
})).WithName("GetServiceInfo");

app.MapHealthChecks("/health").WithName("Health");

app.Run();

public partial class Program { }
