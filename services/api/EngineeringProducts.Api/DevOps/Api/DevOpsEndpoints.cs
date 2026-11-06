using System.Text.Json;
using EngineeringProducts.Api.DevOps;
using Microsoft.AspNetCore.Mvc;

namespace EngineeringProducts.Api.DevOps.Api;

public static class DevOpsEndpoints
{
    public static IEndpointRouteBuilder MapDevOpsEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/api/devops/pipelines/validate", (JsonElement plan) =>
        {
            var result = PipelinePlanValidator.Validate(plan.GetRawText());
            return result.IsValid ? Results.Ok(result) : Results.BadRequest(result);
        })
        .WithName("ValidateDevOpsPipelinePlan")
        .WithMetadata(new RequestSizeLimitAttribute(128 * 1024));

        return endpoints;
    }
}
