using System.Text.Json;
using EngineeringProducts.Api.IaC;
using Microsoft.AspNetCore.Mvc;

namespace EngineeringProducts.Api.IaC.Api;

public static class InfrastructureEndpoints
{
    public static IEndpointRouteBuilder MapInfrastructureEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/api/iac/plans/validate", (JsonElement plan) =>
        {
            var result = InfrastructurePlanValidator.Validate(plan.GetRawText());
            return result.IsValid ? Results.Ok(result) : Results.BadRequest(result);
        })
        .WithName("ValidateInfrastructurePlan")
        .WithMetadata(new RequestSizeLimitAttribute(128 * 1024));

        return endpoints;
    }
}
