namespace EngineeringProducts.Api.ProductFactory.Contracts;

public sealed record ResearchRequest(string Query, string Category, int Limit = 10);
public sealed record OpportunityScoreInput(int Score, string Rationale);
public sealed record ScoreOpportunityRequest(Dictionary<string, OpportunityScoreInput> Factors);
public sealed record CreateSolutionRequest(
    string Title,
    string Description,
    string Technology,
    string Architecture,
    IReadOnlyList<string> AcceptanceCriteria);
public sealed record CreateDraftRequest(Guid? ProblemId, string Name, string Description, string Category, string Version = "1.0.0");
public sealed record ProductFactorySolutionResponse(Guid Id, string Title, string Description, string Technology, string Architecture, IReadOnlyList<string> AcceptanceCriteria, string Status, string Authorship, DateTimeOffset CreatedAtUtc);

public sealed record FactoryEvidenceResponse(
    Guid Id,
    string Source,
    string SourceUrl,
    string SourceTitle,
    string Summary,
    string Repository,
    DateTimeOffset? PublishedAtUtc,
    DateTimeOffset RetrievedAtUtc);

public sealed record FactoryOpportunityResponse(
    Guid Id,
    string Title,
    string Category,
    string Description,
    string Status,
    string Confidence,
    int EvidenceCount,
    int IndependentRepositoryCount,
    string FrequencyAssessment,
    int? OpportunityScore,
    string Currency,
    int RecommendedPriceMinorUnits,
    DateTimeOffset FirstDiscoveredAtUtc,
    DateTimeOffset LastResearchedAtUtc,
    IReadOnlyList<FactoryEvidenceResponse> Evidence);

public sealed record AgentExecutionResponse(
    Guid Id,
    string Agent,
    string Status,
    string Provider,
    int TokenCount,
    decimal EstimatedCostUsd,
    string? FailureCode,
    DateTimeOffset StartedAtUtc,
    DateTimeOffset? CompletedAtUtc,
    string? OutputJson);

public sealed record ProductDraftResponse(
    Guid Id,
    string Slug,
    string Name,
    string Description,
    string Category,
    string Version,
    int PriceMinorUnits,
    string Currency,
    string Status,
    string ArtifactSha256,
    string TestReportJson,
    DateTimeOffset CreatedAtUtc);

public sealed record ProductFactoryDashboardResponse(
    int ProblemsDiscovered,
    int ProblemsValidated,
    int OpportunitiesScored,
    int ProductsInDevelopment,
    int ProductsUnderTesting,
    int ProductsReadyForApproval,
    int ProductsPublished,
    int FailedAgentExecutions,
    bool AiProviderConfigured,
    bool ScheduledResearchEnabled,
    IReadOnlyList<AgentExecutionResponse> RecentExecutions,
    IReadOnlyList<FactoryOpportunityResponse> TopOpportunities,
    IReadOnlyList<ProductDraftResponse> RecentDrafts);

public sealed record ResearchRunResponse(
    AgentExecutionResponse Execution,
    IReadOnlyList<FactoryOpportunityResponse> DiscoveredProblems);

public sealed record ValidateOpportunityResponse(
    FactoryOpportunityResponse Opportunity,
    string ValidationDecision,
    IReadOnlyList<string> Reasons);

public sealed record ScoreWeightsResponse(IReadOnlyDictionary<string, int> Weights);
