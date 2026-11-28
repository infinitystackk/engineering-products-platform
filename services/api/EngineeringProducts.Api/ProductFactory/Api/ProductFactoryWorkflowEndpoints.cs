using EngineeringProducts.Api.ProductFactory.Application;
using EngineeringProducts.Api.ProductFactory.Contracts;
using EngineeringProducts.Api.Identity.Application;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace EngineeringProducts.Api.ProductFactory.Api;

public static class ProductFactoryWorkflowEndpoints
{
    public static IEndpointRouteBuilder MapProductFactoryWorkflowEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/product-factory")
            .RequireAuthorization(policy => policy.RequireRole("tenant-admin"));

        group.MapGet("/dashboard", async (HttpContext context, ProductFactoryWorkflowService workflow, CancellationToken token) =>
        {
            if (!TryTenant(context.User, out var tenantId)) return Results.Unauthorized();
            return Results.Ok(await workflow.GetDashboardAsync(tenantId, token));
        });

        group.MapGet("/opportunities", async (HttpContext context, ProductFactoryWorkflowService workflow, CancellationToken token) =>
        {
            if (!TryTenant(context.User, out var tenantId)) return Results.Unauthorized();
            return Results.Ok(await workflow.GetOpportunitiesAsync(tenantId, token));
        });

        group.MapGet("/score-weights", () => Results.Ok(new ScoreWeightsResponse(ProductFactoryWorkflowService.GetScoreWeights())));

        group.MapGet("/drafts", async (HttpContext context, ProductFactoryWorkflowService workflow, CancellationToken token) =>
        {
            if (!TryTenant(context.User, out var tenantId)) return Results.Unauthorized();
            return Results.Ok(await workflow.GetDraftsAsync(tenantId, token));
        });

        group.MapPost("/drafts/build", async (CreateDraftRequest request, HttpContext context, ProductFactoryWorkflowService workflow, CancellationToken token) =>
        {
            if (!TryTenant(context.User, out var tenantId)) return Results.Unauthorized();
            try { return Results.Created("/api/product-factory/drafts", await workflow.BuildDraftAsync(tenantId, request, token)); }
            catch (ProductFactoryRequestException exception)
            {
                return Results.ValidationProblem(new Dictionary<string, string[]> { [exception.Field] = [exception.Message] });
            }
        }).RequireRateLimiting("product-factory-research");

        group.MapGet("/drafts/{id:guid}/artifact", async (Guid id, HttpContext context, ProductFactoryWorkflowService workflow, CancellationToken token) =>
        {
            if (!TryTenant(context.User, out var tenantId)) return Results.Unauthorized();
            var artifact = await workflow.GetDraftArtifactAsync(tenantId, id, token);
            return artifact is null ? Results.NotFound() : Results.File(artifact.Value.Path, "application/zip", artifact.Value.Name);
        });

        group.MapPost("/drafts/{id:guid}/submit-for-approval", async (Guid id, HttpContext context, ProductFactoryWorkflowService workflow, CancellationToken token) =>
        {
            if (!TryTenant(context.User, out var tenantId) || !Guid.TryParse(context.User.FindFirstValue("sub"), out var actorUserId))
                return Results.Unauthorized();
            try
            {
                var draft = await workflow.SubmitForApprovalAsync(tenantId, actorUserId, id, token);
                return draft is null ? Results.NotFound() : Results.Ok(draft);
            }
            catch (ProductFactoryRequestException exception)
            {
                return Results.ValidationProblem(new Dictionary<string, string[]> { [exception.Field] = [exception.Message] });
            }
        });

        group.MapPost("/research", async (ResearchRequest request, HttpContext context, ProductFactoryWorkflowService workflow, CancellationToken token) =>
        {
            if (!TryTenant(context.User, out var tenantId)) return Results.Unauthorized();
            try { return Results.Ok(await workflow.ResearchAsync(tenantId, request, token)); }
            catch (ProductFactoryRequestException exception)
            {
                return Results.ValidationProblem(new Dictionary<string, string[]> { [exception.Field] = [exception.Message] });
            }
            catch (ProductFactoryResearchException exception)
            {
                var status = exception.Code == "source_rate_limited" ? StatusCodes.Status429TooManyRequests : StatusCodes.Status503ServiceUnavailable;
                return Results.Problem(statusCode: status, title: "Public research source is unavailable.", detail: exception.Code);
            }
        })
        .RequireRateLimiting("product-factory-research");

        group.MapPost("/opportunities/{id:guid}/validate", async (Guid id, HttpContext context, ProductFactoryWorkflowService workflow, CancellationToken token) =>
        {
            if (!TryTenant(context.User, out var tenantId)) return Results.Unauthorized();
            var result = await workflow.ValidateAsync(tenantId, id, token);
            return result is null ? Results.NotFound() : Results.Ok(result);
        });

        group.MapGet("/opportunities/{id:guid}/solutions", async (Guid id, HttpContext context, ProductFactoryWorkflowService workflow, CancellationToken token) =>
        {
            if (!TryTenant(context.User, out var tenantId)) return Results.Unauthorized();
            var solutions = await workflow.GetSolutionsAsync(tenantId, id, token);
            return solutions is null ? Results.NotFound() : Results.Ok(solutions);
        });

        group.MapPost("/opportunities/{id:guid}/score", async (Guid id, ScoreOpportunityRequest request, HttpContext context, ProductFactoryWorkflowService workflow, CancellationToken token) =>
        {
            if (!TryTenant(context.User, out var tenantId)) return Results.Unauthorized();
            try
            {
                var result = await workflow.ScoreAsync(tenantId, id, request, token);
                return result is null ? Results.NotFound() : Results.Ok(result);
            }
            catch (ProductFactoryRequestException exception)
            {
                return Results.ValidationProblem(new Dictionary<string, string[]> { [exception.Field] = [exception.Message] });
            }
        });

        group.MapPost("/opportunities/{id:guid}/solutions", async (Guid id, CreateSolutionRequest request, HttpContext context, ProductFactoryWorkflowService workflow, CancellationToken token) =>
        {
            if (!TryTenant(context.User, out var tenantId)) return Results.Unauthorized();
            try
            {
                var solution = await workflow.CreateSolutionAsync(tenantId, id, request, token);
                return solution is null ? Results.NotFound() : Results.Created($"/api/product-factory/solutions/{solution.Id}", solution);
            }
            catch (ProductFactoryRequestException exception)
            {
                return Results.ValidationProblem(new Dictionary<string, string[]> { [exception.Field] = [exception.Message] });
            }
        });

        return endpoints;
    }

    private static bool TryTenant(ClaimsPrincipal principal, out Guid tenantId) =>
        Guid.TryParse(principal.FindFirstValue(JwtSessionIssuer.TenantIdClaim), out tenantId);
}
