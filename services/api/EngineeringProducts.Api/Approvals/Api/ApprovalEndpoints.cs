using System.Security.Claims;
using EngineeringProducts.Api.Data;
using EngineeringProducts.Api.Approvals.Domain;
using EngineeringProducts.Api.Identity.Domain;
using EngineeringProducts.Api.Notifications.Domain;
using EngineeringProducts.Api.Approvals.Application;
using Microsoft.EntityFrameworkCore;

namespace EngineeringProducts.Api.Approvals.Api;

public sealed record CreateApprovalRequest(string Action, string Resource, string Reason);
public sealed record DecideApprovalRequest(string Decision, string Reason);
public sealed record ApprovalResponse(Guid Id, string Action, string Resource, string Reason, string Status, string RequestedBySubjectId, string? DecidedBySubjectId, DateTimeOffset CreatedAtUtc, DateTimeOffset? DecidedAtUtc);

public static class ApprovalEndpoints
{
    public static IEndpointRouteBuilder MapApprovalEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/approvals").RequireAuthorization(policy => policy.RequireRole("tenant-admin"));
        group.MapGet("/", ListAsync);
        group.MapPost("/", CreateAsync);
        group.MapPost("/{approvalId:guid}/decision", DecideAsync);
        endpoints.MapPost("/api/policies/evaluate", EvaluatePolicyAsync).RequireAuthorization();
        return endpoints;
    }

    private static async Task<IResult> ListAsync(ClaimsPrincipal principal, PlatformDbContext db, CancellationToken token)
    {
        if (!TryContext(principal, out var tenantId, out _)) return Results.Unauthorized();
        var rows = await db.Approvals.AsNoTracking().Where(x => x.TenantId == tenantId)
            .OrderByDescending(x => x.CreatedAtUtc)
            .Select(x => ToResponse(x)).ToListAsync(token);
        return Results.Ok(rows);
    }

    private static async Task<IResult> CreateAsync(CreateApprovalRequest request, ClaimsPrincipal principal, PlatformDbContext db, CancellationToken token)
    {
        if (!TryContext(principal, out var tenantId, out var subject)) return Results.Unauthorized();
        var action = request.Action?.Trim().ToLowerInvariant();
        var resource = request.Resource?.Trim();
        var reason = request.Reason?.Trim();
        if (string.IsNullOrWhiteSpace(action) || action.Length > 80 ||
            string.IsNullOrWhiteSpace(resource) || resource.Length > 240 ||
            string.IsNullOrWhiteSpace(reason) || reason.Length > 1000)
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["approval"] = ["Action, resource and reason are required within their length limits."] });
        var approval = new PlatformApprovalRequest
        {
            Id = Guid.NewGuid(), TenantId = tenantId, RequestedBySubjectId = subject,
            RequiredRole = "tenant-admin", Action = action, Resource = resource, Reason = reason,
            Status = "pending", CreatedAtUtc = DateTimeOffset.UtcNow
        };
        db.Approvals.Add(approval);
        db.AuditEvents.Add(Audit(tenantId, subject, "approval.requested", approval.Id.ToString(), approval.CreatedAtUtc));
        await db.SaveChangesAsync(token);
        return Results.Created($"/api/approvals/{approval.Id}", ToResponse(approval));
    }

    private static async Task<IResult> DecideAsync(Guid approvalId, DecideApprovalRequest request, ClaimsPrincipal principal, PlatformDbContext db, CancellationToken token)
    {
        if (!TryContext(principal, out var tenantId, out var subject)) return Results.Unauthorized();
        var approval = await db.Approvals.SingleOrDefaultAsync(x => x.Id == approvalId && x.TenantId == tenantId, token);
        if (approval is null) return Results.NotFound();
        if (approval.Status != "pending") return Results.Conflict(new { error = "This approval has already been decided." });
        if (string.Equals(approval.RequestedBySubjectId, subject, StringComparison.Ordinal))
            return Results.Forbid();
        var decision = request.Decision?.Trim().ToLowerInvariant();
        var reason = request.Reason?.Trim();
        if (decision is not ("approved" or "rejected") || string.IsNullOrWhiteSpace(reason) || reason.Length > 1000)
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["decision"] = ["Decision must be approved or rejected and include a reason (up to 1000 characters)."] });
        var now = DateTimeOffset.UtcNow;
        approval.Status = decision;
        approval.DecidedBySubjectId = subject;
        approval.DecisionReason = reason;
        approval.DecidedAtUtc = now;
        db.Notifications.Add(new PlatformNotification
        {
            Id = Guid.NewGuid(), TenantId = tenantId, RecipientSubjectId = approval.RequestedBySubjectId,
            Title = $"Approval {decision}", Message = $"Your request for {approval.Action} on {approval.Resource} was {decision}.",
            CreatedAtUtc = now
        });
        db.AuditEvents.Add(Audit(tenantId, subject, $"approval.{decision}", approval.Id.ToString(), now));
        await db.SaveChangesAsync(token);
        return Results.Ok(ToResponse(approval));
    }


    private static async Task<IResult> EvaluatePolicyAsync(PolicyEvaluationRequest request, ClaimsPrincipal principal, PlatformDbContext db, CancellationToken token)
    {
        if (!TryContext(principal, out var tenantId, out var subject)) return Results.Unauthorized();
        var result = PlatformPolicyEvaluator.Evaluate(request);
        db.AuditEvents.Add(Audit(tenantId, subject, "policy.evaluated", $"{request.Action}:{request.Resource}", DateTimeOffset.UtcNow));
        await db.SaveChangesAsync(token);
        return Results.Ok(result);
    }

    private static PlatformAuditEvent Audit(Guid tenantId, string subject, string action, string target, DateTimeOffset now) => new()
    {
        Id = Guid.NewGuid(), TenantId = tenantId,
        ActorUserId = Guid.TryParse(subject, out var actor) ? actor : null,
        Action = action, Target = target.Length > 160 ? target[..160] : target, Outcome = "succeeded", CreatedAtUtc = now
    };

    private static ApprovalResponse ToResponse(PlatformApprovalRequest x) =>
        new(x.Id, x.Action, x.Resource, x.Reason, x.Status, x.RequestedBySubjectId, x.DecidedBySubjectId, x.CreatedAtUtc, x.DecidedAtUtc);

    private static bool TryContext(ClaimsPrincipal principal, out Guid tenantId, out string subject)
    {
        subject = principal.FindFirstValue("sub") ?? string.Empty;
        return Guid.TryParse(principal.FindFirstValue("tenant_id"), out tenantId) && !string.IsNullOrWhiteSpace(subject);
    }
}