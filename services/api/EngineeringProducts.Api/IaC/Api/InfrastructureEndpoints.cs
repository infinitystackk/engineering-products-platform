using System.Text.Json;
using EngineeringProducts.Api.IaC;
using Microsoft.AspNetCore.Mvc;

namespace EngineeringProducts.Api.IaC.Api;

public static class InfrastructureEndpoints
{
    public static IEndpointRouteBuilder MapInfrastructureEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/iac/catalogue", () => Results.Ok(InfrastructureServiceCatalogue.Get()))
            .WithName("GetInfrastructureServiceCatalogue");

        endpoints.MapPost("/api/iac/plans/validate", (JsonElement plan) =>
        {
            var result = InfrastructurePlanValidator.Validate(plan.GetRawText());
            return result.IsValid ? Results.Ok(result) : Results.BadRequest(result);
        })
        .WithName("ValidateInfrastructurePlan")
        .WithMetadata(new RequestSizeLimitAttribute(128 * 1024));

        endpoints.MapPost("/api/iac/configurations/generate", (JsonElement configuration) =>
        {
            var result = InfrastructureConfigurationGenerator.Generate(configuration.GetRawText());
            return result.IsValid
                ? Results.Ok(result.Package)
                : Results.BadRequest(new { errors = result.Errors });
        })
        .WithName("GenerateInfrastructureConfiguration")
        .WithMetadata(new RequestSizeLimitAttribute(32 * 1024));

        endpoints.MapPost("/api/iac/modules/demo-export", (JsonElement request, IConfiguration configuration) =>
        {
            var sourceRoot = configuration["IaC:SourceRoot"];
            var result = InfrastructureModuleExportGenerator.Generate(
                request.GetRawText(), sourceRoot, maxSelectedModules: 3, includeProviderSource: false);
            return result.IsValid
                ? Results.Ok(result.Package)
                : Results.BadRequest(new { errors = result.Errors });
        })
        .WithName("ExportInfrastructureDemoModules")
        .RequireAuthorization()
        .WithMetadata(new RequestSizeLimitAttribute(32 * 1024));

        endpoints.MapPost("/api/iac/modules/export", () =>
            Results.Json(new
            {
                code = "purchase_required",
                errors = new[] { "The full provider template requires a verified purchase. Checkout is not yet configured." }
            }, statusCode: StatusCodes.Status402PaymentRequired))
        .WithName("ExportPaidInfrastructureModules")
        .RequireAuthorization()
        .WithMetadata(new RequestSizeLimitAttribute(32 * 1024));

        /* DISABLED_UNPAID_EXPORT
        endpoints.MapPost("/api/iac/modules/legacy-export", (JsonElement request, IConfiguration configuration) =>
        {
            var sourceRoot = configuration["IaC:SourceRoot"];
            var result = InfrastructureModuleExportGenerator.Generate(request.GetRawText(), sourceRoot);
            return result.IsValid
                ? Results.Ok(result.Package)
                : Results.BadRequest(new { errors = result.Errors });
        })
        .WithName("ExportInfrastructureModules")
        .RequireAuthorization()
        .WithMetadata(new RequestSizeLimitAttribute(32 * 1024));
        */

        return endpoints;
    }
}
