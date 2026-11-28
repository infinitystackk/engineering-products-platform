namespace EngineeringProducts.Api.ProductFactory.Domain;

public sealed class ProductFactoryProblem
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public required string Fingerprint { get; set; }
    public required string Title { get; set; }
    public required string Category { get; set; }
    public required string Description { get; set; }
    public required string Status { get; set; }
    public required string Confidence { get; set; }
    public string FrequencyAssessment { get; set; } = "Not established";
    public string CurrentWorkarounds { get; set; } = "Not established";
    public string ExistingSolutionsJson { get; set; } = "[]";
    public string SolutionGap { get; set; } = "Not assessed";
    public string AutomationPotential { get; set; } = "Not assessed";
    public string SecurityImplications { get; set; } = "Requires review";
    public string AffectedRolesJson { get; set; } = "[]";
    public int? OpportunityScore { get; set; }
    public string? ScoreFactorsJson { get; set; }
    public string? ScoringRationale { get; set; }
    public string? Complexity { get; set; }
    public int RecommendedPriceMinorUnits { get; set; } = 500;
    public string Currency { get; set; } = "USD";
    public DateTimeOffset FirstDiscoveredAtUtc { get; set; }
    public DateTimeOffset LastResearchedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public List<ProductFactoryEvidence> Evidence { get; set; } = [];
}

public sealed class ProductFactoryEvidence
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid ProblemId { get; set; }
    public required string Source { get; set; }
    public required string ExternalId { get; set; }
    public required string SourceUrl { get; set; }
    public required string SourceTitle { get; set; }
    public required string Summary { get; set; }
    public required string Repository { get; set; }
    public DateTimeOffset? PublishedAtUtc { get; set; }
    public DateTimeOffset RetrievedAtUtc { get; set; }
    public ProductFactoryProblem? Problem { get; set; }
}

public sealed class ProductFactoryAgentExecution
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public required string Agent { get; set; }
    public required string Status { get; set; }
    public required string Provider { get; set; }
    public required string InputJson { get; set; }
    public string? OutputJson { get; set; }
    public string? FailureCode { get; set; }
    public int Attempt { get; set; } = 1;
    public int TokenCount { get; set; }
    public decimal EstimatedCostUsd { get; set; }
    public DateTimeOffset StartedAtUtc { get; set; }
    public DateTimeOffset? CompletedAtUtc { get; set; }
}

public sealed class ProductFactorySolution
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid ProblemId { get; set; }
    public required string Title { get; set; }
    public required string Description { get; set; }
    public required string Technology { get; set; }
    public required string Architecture { get; set; }
    public required string AcceptanceCriteriaJson { get; set; }
    public required string Status { get; set; }
    public required string Authorship { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public ProductFactoryProblem? Problem { get; set; }
}

public sealed class ProductFactoryProductDraft
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid? ProblemId { get; set; }
    public required string Slug { get; set; }
    public required string Name { get; set; }
    public required string Description { get; set; }
    public required string Category { get; set; }
    public required string Version { get; set; }
    public int PriceMinorUnits { get; set; } = 500;
    public string Currency { get; set; } = "USD";
    public required string Status { get; set; }
    public required string ArtifactRelativePath { get; set; }
    public required string ArtifactSha256 { get; set; }
    public required string TestReportJson { get; set; }
    public required string ManifestJson { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}
