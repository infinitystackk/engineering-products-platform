namespace EngineeringProducts.Api.Approvals.Application;

public sealed record PolicyEvaluationRequest(string Action, string Environment, string Resource);
public sealed record PolicyEvaluationResult(string Decision, string Policy, string Reason, bool ApprovalRequired);

public static class PlatformPolicyEvaluator
{
    private static readonly HashSet<string> SupportedActions = new(StringComparer.OrdinalIgnoreCase)
    {
        "read", "plan", "validate", "deploy", "apply", "destroy", "delete", "publish", "rotate-secret"
    };

    public static PolicyEvaluationResult Evaluate(PolicyEvaluationRequest request)
    {
        var action = request.Action?.Trim().ToLowerInvariant() ?? string.Empty;
        var environment = request.Environment?.Trim().ToLowerInvariant() ?? string.Empty;
        if (!SupportedActions.Contains(action) || string.IsNullOrWhiteSpace(request.Resource) || request.Resource.Length > 240)
            return new("denied", "baseline-allowlist-v1", "Action or resource is not permitted by the baseline policy.", false);
        if (environment == "production" || action is "destroy" or "delete" or "apply" or "publish" or "rotate-secret")
            return new("approval_required", "baseline-production-protection-v1", "This operation requires an explicit approval before execution.", true);
        return new("allowed", "baseline-allowlist-v1", "The operation is permitted by the baseline policy.", false);
    }
}