using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Diagnostics;
using System.IO.Compression;
using EngineeringProducts.Api.Data;
using EngineeringProducts.Api.ProductFactory.Contracts;
using EngineeringProducts.Api.ProductFactory.Domain;
using EngineeringProducts.Api.Products.Contracts;
using EngineeringProducts.Api.Products.Factory;
using EngineeringProducts.Api.Identity.Domain;
using Microsoft.EntityFrameworkCore;

namespace EngineeringProducts.Api.ProductFactory.Application;

public sealed partial class ProductFactoryWorkflowService(
    PlatformDbContext db,
    IPublicIssueResearchSource researchSource,
    ProductPackageInspector packageInspector,
    IConfiguration configuration,
    IWebHostEnvironment environment)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly IReadOnlyDictionary<string, int> Weights = new Dictionary<string, int>
    {
        ["problemFrequency"] = 20,
        ["affectedUsers"] = 15,
        ["severity"] = 15,
        ["solutionGap"] = 15,
        ["automationPotential"] = 10,
        ["technicalFeasibility"] = 10,
        ["reusability"] = 10,
        ["maintenanceCost"] = 5
    };

    public async Task<ProductFactoryDashboardResponse> GetDashboardAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        var problemCount = await db.ProductFactoryProblems.CountAsync(x => x.TenantId == tenantId, cancellationToken);
        var validatedCount = await db.ProductFactoryProblems.CountAsync(x => x.TenantId == tenantId && x.Status == "Validated", cancellationToken);
        var scoredCount = await db.ProductFactoryProblems.CountAsync(x => x.TenantId == tenantId && x.OpportunityScore != null, cancellationToken);
        var drafts = (await db.ProductFactoryProductDrafts.AsNoTracking().Where(x => x.TenantId == tenantId).OrderByDescending(x => x.CreatedAtUtc)
            .Take(8).ToListAsync(cancellationToken)).Select(ToDraft).ToArray();
        var recentRuns = (await db.ProductFactoryAgentExecutions.AsNoTracking().Where(x => x.TenantId == tenantId)
            .OrderByDescending(x => x.StartedAtUtc).Take(12).ToListAsync(cancellationToken)).Select(ToExecution).ToArray();
        var top = await db.ProductFactoryProblems.AsNoTracking().Where(x => x.TenantId == tenantId).Include(x => x.Evidence)
            .OrderByDescending(x => x.OpportunityScore ?? 0).ThenByDescending(x => x.LastResearchedAtUtc)
            .Take(10).ToListAsync(cancellationToken);
        var failed = await db.ProductFactoryAgentExecutions.CountAsync(x => x.TenantId == tenantId && x.Status == "Failed", cancellationToken);

        return new ProductFactoryDashboardResponse(problemCount, validatedCount, scoredCount, 0, 0,
            drafts.Count(x => x.Status == "PendingApproval"),
            await db.ProductFactoryProductDrafts.CountAsync(x => x.TenantId == tenantId && x.Status == "Published", cancellationToken),
            failed, AiProviderConfigured: false,
            ScheduledResearchEnabled: string.Equals(Environment.GetEnvironmentVariable("PRODUCT_FACTORY_SCHEDULED_RESEARCH"), "true", StringComparison.OrdinalIgnoreCase),
            recentRuns, top.Select(ToOpportunity).ToArray(), drafts);
    }

    public async Task<IReadOnlyList<FactoryOpportunityResponse>> GetOpportunitiesAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        var problems = await db.ProductFactoryProblems.AsNoTracking().Where(x => x.TenantId == tenantId).Include(x => x.Evidence)
            .OrderByDescending(x => x.OpportunityScore ?? 0).ThenByDescending(x => x.LastResearchedAtUtc)
            .Take(100).ToListAsync(cancellationToken);
        return problems.Select(ToOpportunity).ToArray();
    }

    public async Task<ResearchRunResponse> ResearchAsync(Guid tenantId, ResearchRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Query) || string.IsNullOrWhiteSpace(request.Category))
            throw new ProductFactoryRequestException("query", "A research query and category are required.");
        var query = request.Query.Trim();
        var category = request.Category.Trim().ToLowerInvariant();
        if (query.Length is < 3 or > 120 || !ResearchQueryPattern().IsMatch(query))
            throw new ProductFactoryRequestException("query", "Use a 3-120 character GitHub search query with letters, numbers, spaces and basic search punctuation.");
        if (category.Length is < 2 or > 80 || !CategoryPattern().IsMatch(category))
            throw new ProductFactoryRequestException("category", "Category must be a lowercase slug between 2 and 80 characters.");
        if (request.Limit is < 1 or > 20)
            throw new ProductFactoryRequestException("limit", "Limit must be between 1 and 20.");

        var execution = new ProductFactoryAgentExecution
        {
            Id = Guid.NewGuid(), TenantId = tenantId, Agent = "IndustryResearch", Status = "Running", Provider = "GitHub public issue search",
            InputJson = JsonSerializer.Serialize(new { query, category, limit = request.Limit }, JsonOptions),
            StartedAtUtc = DateTimeOffset.UtcNow
        };
        db.ProductFactoryAgentExecutions.Add(execution);
        await db.SaveChangesAsync(cancellationToken);

        try
        {
            var issues = await researchSource.SearchAsync($"({query}) is:issue", request.Limit, cancellationToken);
            var now = DateTimeOffset.UtcNow;
            var affectedProblems = new HashSet<Guid>();
            foreach (var issue in issues)
            {
                var fingerprint = Fingerprint(category, issue.Title);
                var problem = await db.ProductFactoryProblems.Include(x => x.Evidence)
                    .SingleOrDefaultAsync(x => x.TenantId == tenantId && x.Fingerprint == fingerprint, cancellationToken);
                if (problem is null)
                {
                    problem = new ProductFactoryProblem
                    {
                        Id = Guid.NewGuid(), TenantId = tenantId, Fingerprint = fingerprint, Title = issue.Title,
                        Category = category, Description = FirstParagraph(issue.Summary), Status = "Discovered",
                        Confidence = "Low", AffectedRolesJson = "[]", FirstDiscoveredAtUtc = now,
                        LastResearchedAtUtc = now, UpdatedAtUtc = now,
                        Evidence = []
                    };
                    db.ProductFactoryProblems.Add(problem);
                }

                var alreadyStored = await db.ProductFactoryEvidence.AnyAsync(
                    x => x.TenantId == tenantId && x.Source == "github-issues" && x.ExternalId == issue.ExternalId, cancellationToken);
                if (!alreadyStored)
                {
                    problem.Evidence.Add(new ProductFactoryEvidence
                    {
                        Id = Guid.NewGuid(), TenantId = tenantId, ProblemId = problem.Id, Source = "github-issues",
                        ExternalId = issue.ExternalId, SourceUrl = issue.Url,
                        SourceTitle = issue.Title, Summary = issue.Summary, Repository = issue.Repository,
                        PublishedAtUtc = issue.CreatedAtUtc, RetrievedAtUtc = now
                    });
                }

                var repositories = problem.Evidence.Select(x => x.Repository).Distinct(StringComparer.OrdinalIgnoreCase).Count();
                problem.Confidence = repositories >= 3 ? "High" : repositories == 2 ? "Medium" : "Low";
                problem.Status = problem.Confidence == "High" ? "Validated" : "Discovered";
                problem.FrequencyAssessment = $"{repositories} independent public GitHub repositories with matching issue titles; this is not a population-wide frequency estimate.";
                problem.LastResearchedAtUtc = now;
                problem.UpdatedAtUtc = now;
                affectedProblems.Add(problem.Id);
            }

            await db.SaveChangesAsync(cancellationToken);
            execution.Status = "Succeeded";
            execution.CompletedAtUtc = DateTimeOffset.UtcNow;
            execution.OutputJson = JsonSerializer.Serialize(new
            {
                source = "GitHub public issue search",
                resultCount = issues.Count,
                createdOrUpdatedProblemCount = affectedProblems.Count,
                evidenceStored = issues.Count,
                aiUsed = false,
                note = "Public issue reports are evidence leads. No demand, severity, or market size is inferred from result counts."
            }, JsonOptions);
            await db.SaveChangesAsync(cancellationToken);

            var problems = await db.ProductFactoryProblems.AsNoTracking().Include(x => x.Evidence)
                .Where(x => x.TenantId == tenantId && affectedProblems.Contains(x.Id)).OrderBy(x => x.Title).ToListAsync(cancellationToken);
            return new ResearchRunResponse(ToExecution(execution), problems.Select(ToOpportunity).ToArray());
        }
        catch (PublicResearchException exception)
        {
            execution.Status = "Failed";
            execution.FailureCode = exception.Code;
            execution.OutputJson = JsonSerializer.Serialize(new { aiUsed = false, source = "GitHub public issue search" }, JsonOptions);
            execution.CompletedAtUtc = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync(cancellationToken);
            throw new ProductFactoryResearchException(exception.Code);
        }
        catch (HttpRequestException)
        {
            execution.Status = "Failed";
            execution.FailureCode = "source_network_unavailable";
            execution.CompletedAtUtc = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync(cancellationToken);
            throw new ProductFactoryResearchException("source_network_unavailable");
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            execution.Status = "Failed";
            execution.FailureCode = "source_timeout";
            execution.CompletedAtUtc = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync(cancellationToken);
            throw new ProductFactoryResearchException("source_timeout");
        }
    }

    public async Task<ValidateOpportunityResponse?> ValidateAsync(Guid tenantId, Guid id, CancellationToken cancellationToken)
    {
        var problem = await db.ProductFactoryProblems.Include(x => x.Evidence)
            .SingleOrDefaultAsync(x => x.TenantId == tenantId && x.Id == id, cancellationToken);
        if (problem is null) return null;

        var repositories = problem.Evidence.Select(x => x.Repository).Distinct(StringComparer.OrdinalIgnoreCase).Count();
        var reasons = new List<string>();
        if (repositories < 3)
            reasons.Add($"Only {repositories} independent public repositories match this normalized title; three are required for high-confidence validation.");
        if (problem.Evidence.Count < 3)
            reasons.Add($"Only {problem.Evidence.Count} source record(s) are stored; additional independent examples are required.");
        if (repositories >= 3 && problem.Evidence.Count >= 3)
        {
            problem.Confidence = "High";
            problem.Status = "Validated";
            reasons.Add("At least three distinct repositories and issue records support this exact normalized problem title.");
        }
        else
        {
            problem.Confidence = repositories >= 2 ? "Medium" : "Low";
            problem.Status = "Researching";
        }
        problem.UpdatedAtUtc = DateTimeOffset.UtcNow;

        var run = CreateLocalRun(tenantId, "ProblemValidation", problem.Id, new
        {
            evidenceCount = problem.Evidence.Count, independentRepositories = repositories,
            decision = problem.Status, thresholds = new { independentRepositories = 3, evidence = 3 }
        });
        db.ProductFactoryAgentExecutions.Add(run);
        await db.SaveChangesAsync(cancellationToken);
        return new ValidateOpportunityResponse(ToOpportunity(problem), problem.Status, reasons);
    }

    public async Task<FactoryOpportunityResponse?> ScoreAsync(Guid tenantId, Guid id, ScoreOpportunityRequest request, CancellationToken cancellationToken)
    {
        if (request.Factors is null || request.Factors.Count != Weights.Count || Weights.Keys.Any(key => !request.Factors.ContainsKey(key)))
            throw new ProductFactoryRequestException("factors", "Provide all eight scoring factors with no extras.");
        foreach (var (factor, input) in request.Factors)
        {
            if (input.Score is < 1 or > 5 || input.Rationale.Trim().Length is < 10 or > 500)
                throw new ProductFactoryRequestException(factor, "Each score must be 1-5 with a 10-500 character evidence-aware rationale.");
        }

        var problem = await db.ProductFactoryProblems.Include(x => x.Evidence)
            .SingleOrDefaultAsync(x => x.TenantId == tenantId && x.Id == id, cancellationToken);
        if (problem is null) return null;
        var score = (int)Math.Round(Weights.Sum(pair => pair.Value * request.Factors[pair.Key].Score / 5d), MidpointRounding.AwayFromZero);
        problem.OpportunityScore = score;
        problem.ScoreFactorsJson = JsonSerializer.Serialize(request.Factors, JsonOptions);
        problem.ScoringRationale = "Human-reviewed evidence ratings; the model does not infer market demand.";
        problem.Status = "Scored";
        problem.UpdatedAtUtc = DateTimeOffset.UtcNow;
        db.ProductFactoryAgentExecutions.Add(CreateLocalRun(tenantId, "OpportunityScoring", id, new { score, weights = Weights, inputSource = "human-reviewed" }));
        await db.SaveChangesAsync(cancellationToken);
        return ToOpportunity(problem);
    }

    public async Task<IReadOnlyList<ProductFactorySolutionResponse>?> GetSolutionsAsync(Guid tenantId, Guid id, CancellationToken cancellationToken)
    {
        var problemExists = await db.ProductFactoryProblems.AnyAsync(x => x.TenantId == tenantId && x.Id == id, cancellationToken);
        if (!problemExists) return null;
        var solutions = await db.ProductFactorySolutions.AsNoTracking().Where(x => x.TenantId == tenantId && x.ProblemId == id)
            .OrderByDescending(x => x.CreatedAtUtc).Take(20).ToListAsync(cancellationToken);
        return solutions.Select(ToSolution).ToArray();
    }

    public async Task<ProductFactorySolutionResponse?> CreateSolutionAsync(Guid tenantId, Guid id, CreateSolutionRequest request, CancellationToken cancellationToken)
    {
        var problem = await db.ProductFactoryProblems.SingleOrDefaultAsync(x => x.TenantId == tenantId && x.Id == id, cancellationToken);
        if (problem is null) return null;
        if (string.IsNullOrWhiteSpace(request.Title) || request.Title.Trim().Length > 160 ||
            string.IsNullOrWhiteSpace(request.Description) || request.Description.Trim().Length > 3000 ||
            string.IsNullOrWhiteSpace(request.Technology) || request.Technology.Trim().Length > 120 ||
            string.IsNullOrWhiteSpace(request.Architecture) || request.Architecture.Trim().Length > 5000 ||
            request.AcceptanceCriteria is null || request.AcceptanceCriteria.Count is < 1 or > 20 ||
            request.AcceptanceCriteria.Any(x => string.IsNullOrWhiteSpace(x) || x.Trim().Length > 500))
            throw new ProductFactoryRequestException("solution", "Provide a bounded solution description, technology, architecture and 1-20 acceptance criteria.");

        var solution = new ProductFactorySolution
        {
            Id = Guid.NewGuid(), TenantId = tenantId, ProblemId = id, Title = request.Title.Trim(),
            Description = request.Description.Trim(), Technology = request.Technology.Trim(),
            Architecture = request.Architecture.Trim(),
            AcceptanceCriteriaJson = JsonSerializer.Serialize(request.AcceptanceCriteria.Select(x => x.Trim()), JsonOptions),
            Status = "Proposed", Authorship = "human-authored", CreatedAtUtc = DateTimeOffset.UtcNow
        };
        db.ProductFactorySolutions.Add(solution);
        db.ProductFactoryAgentExecutions.Add(CreateLocalRun(tenantId, "SolutionArchitect", id, new
        {
            solutionId = solution.Id, authorship = solution.Authorship,
            note = "A human-authored solution proposal; no AI provider was configured or used."
        }));
        await db.SaveChangesAsync(cancellationToken);
        return ToSolution(solution);
    }

    public async Task<IReadOnlyList<ProductDraftResponse>> GetDraftsAsync(Guid tenantId, CancellationToken cancellationToken) =>
        (await db.ProductFactoryProductDrafts.AsNoTracking().Where(x => x.TenantId == tenantId).OrderByDescending(x => x.CreatedAtUtc)
            .Take(50).ToListAsync(cancellationToken)).Select(ToDraft).ToArray();

    public async Task<ProductDraftResponse> BuildDraftAsync(Guid tenantId, CreateDraftRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Trim().Length > 160 ||
            string.IsNullOrWhiteSpace(request.Description) || request.Description.Trim().Length > 4000 ||
            string.IsNullOrWhiteSpace(request.Category) || !CategoryPattern().IsMatch(request.Category) ||
            string.IsNullOrWhiteSpace(request.Version) || !VersionPattern().IsMatch(request.Version))
            throw new ProductFactoryRequestException("product", "Provide a product name, description, kebab-case category and semantic version.");

        ProductFactoryProblem? problem = null;
        if (request.ProblemId is Guid problemId)
        {
            problem = await db.ProductFactoryProblems.SingleOrDefaultAsync(x => x.TenantId == tenantId && x.Id == problemId, cancellationToken);
            if (problem is null) throw new ProductFactoryRequestException("problemId", "The selected opportunity was not found in this tenant.");
        }

        // This first builder deliberately accepts only the reviewed, repository-owned template.
        // It never executes research text, generated code, dependencies or tenant supplied files.
        var source = FindIssueTriageTemplate();
        var workspaceRoot = Path.Combine(Path.GetTempPath(), "engineering-products", "factory", tenantId.ToString("N"), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(workspaceRoot);
        var testFiles = new[] { "VERSION", "README.md", "INSTALLATION.md", "USAGE.md", "CONFIGURATION.md", "TROUBLESHOOTING.md", "SECURITY.md", "CHANGELOG.md", "LICENSE", "src/issue_triage.py", "tests/test_issue_triage.py" };
        try
        {
            foreach (var relative in testFiles)
            {
                var from = Path.Combine(source, relative);
                if (!File.Exists(from)) throw new InvalidOperationException($"Reviewed template file is missing: {relative}");
                var to = Path.Combine(workspaceRoot, relative);
                Directory.CreateDirectory(Path.GetDirectoryName(to)!);
                File.Copy(from, to);
            }

            var test = await RunTemplateTestsAsync(workspaceRoot, cancellationToken);
            if (test.ExitCode != 0)
            {
                db.ProductFactoryAgentExecutions.Add(CreateLocalRun(tenantId, "TestingSecurity", problem?.Id ?? Guid.Empty,
                    new { result = "failed", test.ExitCode, test.Output, template = "issue-triage-cli" }));
                await db.SaveChangesAsync(cancellationToken);
                throw new ProductFactoryRequestException("tests", "The reviewed product template failed its tests; no draft package was created.");
            }

            var slug = "issue-triage-cli";
            var artifactName = $"{slug}-{request.Version}.zip";
            var outputRoot = configuration["ProductFactory:ArtifactsPath"] ?? Path.Combine(environment.ContentRootPath, "App_Data", "factory-artifacts");
            Directory.CreateDirectory(outputRoot);
            var artifactPath = Path.Combine(outputRoot, $"{tenantId:N}-{Guid.NewGuid():N}-{artifactName}");
            await using (var output = new FileStream(artifactPath, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
            {
                using var archive = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true);
                foreach (var relative in testFiles.Order(StringComparer.Ordinal))
                {
                    var entry = archive.CreateEntry(relative.Replace('\\', '/'), CompressionLevel.Optimal);
                    entry.LastWriteTime = new DateTimeOffset(1980, 1, 1, 0, 0, 0, TimeSpan.Zero);
                    await using var entryStream = entry.Open();
                    await using var file = new FileStream(Path.Combine(workspaceRoot, relative), FileMode.Open, FileAccess.Read, FileShare.Read);
                    await file.CopyToAsync(entryStream, cancellationToken);
                }
            }

            await using var hashStream = File.OpenRead(artifactPath);
            var sha = Convert.ToHexString(await SHA256.HashDataAsync(hashStream, cancellationToken)).ToLowerInvariant();
            var manifest = new ProductManifest("1.0", slug, request.Version, request.Name.Trim(), request.Description.Trim(), request.Category,
                "zip", artifactName, sha);
            await using var package = File.OpenRead(artifactPath);
            var inspection = await packageInspector.InspectAsync(manifest, package, cancellationToken);
            if (!inspection.IsValid)
            {
                File.Delete(artifactPath);
                throw new ProductFactoryRequestException("package", "The generated package did not pass platform manifest and archive inspection.");
            }

            var draft = new ProductFactoryProductDraft
            {
                Id = Guid.NewGuid(), TenantId = tenantId, ProblemId = problem?.Id, Slug = slug,
                Name = request.Name.Trim(), Description = request.Description.Trim(), Category = request.Category,
                Version = request.Version, PriceMinorUnits = 500, Currency = "USD", Status = "Draft",
                ArtifactRelativePath = Path.GetFileName(artifactPath), ArtifactSha256 = sha,
                TestReportJson = JsonSerializer.Serialize(new { status = "passed", command = "python3 -I -B -m unittest discover -s tests -p test_*.py -v", test.Output, test.ExitCode, securityScan = "not run", template = "repository-owned reviewed template only" }, JsonOptions),
                ManifestJson = JsonSerializer.Serialize(manifest, JsonOptions), CreatedAtUtc = DateTimeOffset.UtcNow
            };
            db.ProductFactoryProductDrafts.Add(draft);
            db.ProductFactoryAgentExecutions.Add(CreateLocalRun(tenantId, "EngineeringDevelopment", problem?.Id ?? Guid.Empty,
                new { result = "built", template = slug, workspace = "temporary tenant-scoped workspace", customerCodeExecuted = false }));
            db.ProductFactoryAgentExecutions.Add(CreateLocalRun(tenantId, "TestingSecurity", problem?.Id ?? Guid.Empty,
                new { tests = "passed", packageInspection = "passed", securityScan = "not run", artifactSha256 = sha }));
            db.ProductFactoryAgentExecutions.Add(CreateLocalRun(tenantId, "DocumentationPackaging", problem?.Id ?? Guid.Empty,
                new { package = artifactName, version = request.Version, manifest = "Product Manifest 1.0", checksum = sha }));
            await db.SaveChangesAsync(cancellationToken);
            return ToDraft(draft);
        }
        finally
        {
            try { Directory.Delete(workspaceRoot, recursive: true); } catch (IOException) { }
        }
    }

    public async Task<(string Path, string Name)?> GetDraftArtifactAsync(Guid tenantId, Guid draftId, CancellationToken cancellationToken)
    {
        var draft = await db.ProductFactoryProductDrafts.AsNoTracking()
            .SingleOrDefaultAsync(x => x.TenantId == tenantId && x.Id == draftId, cancellationToken);
        if (draft is null) return null;
        var root = Path.GetFullPath(configuration["ProductFactory:ArtifactsPath"] ?? Path.Combine(environment.ContentRootPath, "App_Data", "factory-artifacts"));
        var path = Path.Combine(root, draft.ArtifactRelativePath);
        return File.Exists(path) ? (path, $"{draft.Slug}-{draft.Version}.zip") : null;
    }

    public async Task<ProductDraftResponse?> SubmitForApprovalAsync(Guid tenantId, Guid actorUserId, Guid draftId, CancellationToken cancellationToken)
    {
        var draft = await db.ProductFactoryProductDrafts.SingleOrDefaultAsync(
            x => x.TenantId == tenantId && x.Id == draftId, cancellationToken);
        if (draft is null) return null;
        if (draft.Status != "Draft")
            throw new ProductFactoryRequestException("status", "Only a Draft can be submitted to the approval queue.");

        using var testReport = JsonDocument.Parse(draft.TestReportJson);
        if (!testReport.RootElement.TryGetProperty("status", out var testStatus) || testStatus.GetString() != "passed")
            throw new ProductFactoryRequestException("tests", "A product without a passing test report cannot enter the approval queue.");
        var manifest = JsonSerializer.Deserialize<ProductManifest>(draft.ManifestJson, JsonOptions);
        if (manifest is null || ProductManifestValidator.Validate(manifest).Count != 0 ||
            !string.Equals(manifest.Sha256, draft.ArtifactSha256, StringComparison.OrdinalIgnoreCase))
            throw new ProductFactoryRequestException("manifest", "The stored product manifest or checksum is invalid.");
        var artifact = await GetDraftArtifactAsync(tenantId, draftId, cancellationToken);
        if (artifact is null) throw new ProductFactoryRequestException("artifact", "The private package is missing.");
        await using var package = File.OpenRead(artifact.Value.Path);
        var inspection = await packageInspector.InspectAsync(manifest, package, cancellationToken);
        if (!inspection.IsValid)
            throw new ProductFactoryRequestException("package", "The package did not pass the platform archive and checksum inspection.");

        draft.Status = "PendingApproval";
        db.AuditEvents.Add(new PlatformAuditEvent
        {
            Id = Guid.NewGuid(), TenantId = tenantId, ActorUserId = actorUserId,
            Action = "product-factory.draft-submitted", Target = draft.Id.ToString(),
            Outcome = "Succeeded", CreatedAtUtc = DateTimeOffset.UtcNow
        });
        db.ProductFactoryAgentExecutions.Add(CreateLocalRun(tenantId, "MarketplaceProductManager", draft.ProblemId ?? Guid.Empty,
            new { draftId, state = draft.Status, publication = "blocked-unavailable", authorizationRequired = true }));
        await db.SaveChangesAsync(cancellationToken);
        return ToDraft(draft);
    }

    private string FindIssueTriageTemplate()
    {
        var directory = new DirectoryInfo(environment.ContentRootPath);
        while (directory is not null)
        {
            var candidate = Path.Combine(directory.FullName, "products", "product-factory", "issue-triage-cli");
            if (Directory.Exists(candidate)) return candidate;
            directory = directory.Parent;
        }
        throw new InvalidOperationException("The reviewed issue-triage product template is unavailable in this checkout.");
    }

    private static async Task<(int ExitCode, string Output)> RunTemplateTestsAsync(string workspace, CancellationToken cancellationToken)
    {
        var start = new ProcessStartInfo("python3", "-I -B -m unittest discover -s tests -p test_*.py -v")
        {
            WorkingDirectory = workspace, RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false,
            CreateNoWindow = true
        };
        start.Environment.Clear();
        start.Environment["PATH"] = "/usr/bin:/bin:/usr/local/bin:/opt/homebrew/bin";
        start.Environment["HOME"] = workspace;
        start.Environment["TMPDIR"] = workspace;
        start.Environment["PYTHONDONTWRITEBYTECODE"] = "1";
        using var process = new Process { StartInfo = start, EnableRaisingEvents = true };
        if (!process.Start()) throw new InvalidOperationException("Could not start the fixed local template test command.");
        var stdout = ReadBoundedAsync(process.StandardOutput, 16_000, cancellationToken);
        var stderr = ReadBoundedAsync(process.StandardError, 16_000, cancellationToken);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));
        try { await process.WaitForExitAsync(timeout.Token); }
        catch (OperationCanceledException)
        {
            try { process.Kill(entireProcessTree: true); } catch (InvalidOperationException) { }
            if (!cancellationToken.IsCancellationRequested) throw new ProductFactoryRequestException("tests", "Template tests exceeded the 30 second limit.");
            throw;
        }
        return (process.ExitCode, (await stdout) + (await stderr));
    }

    private static async Task<string> ReadBoundedAsync(StreamReader reader, int maxChars, CancellationToken cancellationToken)
    {
        var buffer = new char[2048];
        var output = new StringBuilder();
        while (output.Length < maxChars)
        {
            var count = await reader.ReadAsync(buffer.AsMemory(0, Math.Min(buffer.Length, maxChars - output.Length)), cancellationToken);
            if (count == 0) break;
            output.Append(buffer, 0, count);
        }
        return output.ToString();
    }

    public static IReadOnlyDictionary<string, int> GetScoreWeights() => Weights;

    public static FactoryOpportunityResponse ToOpportunity(ProductFactoryProblem problem)
    {
        var evidence = problem.Evidence.OrderByDescending(x => x.PublishedAtUtc).ThenBy(x => x.SourceUrl).ToArray();
        return new FactoryOpportunityResponse(problem.Id, problem.Title, problem.Category, problem.Description,
            problem.Status, problem.Confidence, evidence.Length,
            evidence.Select(x => x.Repository).Distinct(StringComparer.OrdinalIgnoreCase).Count(),
            problem.FrequencyAssessment, problem.OpportunityScore, problem.Currency,
            problem.RecommendedPriceMinorUnits, problem.FirstDiscoveredAtUtc, problem.LastResearchedAtUtc,
            evidence.Select(x => new FactoryEvidenceResponse(x.Id, x.Source, x.SourceUrl, x.SourceTitle,
                x.Summary, x.Repository, x.PublishedAtUtc, x.RetrievedAtUtc)).ToArray());
    }

    public static AgentExecutionResponse ToExecution(ProductFactoryAgentExecution execution) =>
        new(execution.Id, execution.Agent, execution.Status, execution.Provider, execution.TokenCount,
            execution.EstimatedCostUsd, execution.FailureCode, execution.StartedAtUtc,
            execution.CompletedAtUtc, execution.OutputJson);

    public static ProductDraftResponse ToDraft(ProductFactoryProductDraft draft) =>
        new(draft.Id, draft.Slug, draft.Name, draft.Description, draft.Category, draft.Version,
            draft.PriceMinorUnits, draft.Currency, draft.Status, draft.ArtifactSha256,
            draft.TestReportJson, draft.CreatedAtUtc);

    private static ProductFactorySolutionResponse ToSolution(ProductFactorySolution solution) =>
        new(solution.Id, solution.Title, solution.Description, solution.Technology, solution.Architecture,
            JsonSerializer.Deserialize<string[]>(solution.AcceptanceCriteriaJson, JsonOptions) ?? [], solution.Status,
            solution.Authorship, solution.CreatedAtUtc);

    private static ProductFactoryAgentExecution CreateLocalRun(Guid tenantId, string agent, Guid problemId, object output)
    {
        var now = DateTimeOffset.UtcNow;
        return new ProductFactoryAgentExecution
        {
            Id = Guid.NewGuid(), TenantId = tenantId, Agent = agent, Status = "Succeeded", Provider = "local deterministic rules",
            InputJson = JsonSerializer.Serialize(new { problemId }, JsonOptions),
            OutputJson = JsonSerializer.Serialize(output, JsonOptions), StartedAtUtc = now, CompletedAtUtc = now,
            TokenCount = 0, EstimatedCostUsd = 0
        };
    }

    private static string Fingerprint(string category, string title)
    {
        var normalized = string.Join(' ', NonWordPattern().Replace(title.ToLowerInvariant(), " ").Split(' ', StringSplitOptions.RemoveEmptyEntries));
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes($"{category}:{normalized}"));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    private static string FirstParagraph(string text)
    {
        var first = text.Split("\n\n", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault() ?? string.Empty;
        return first.Length > 1200 ? first[..1200] : first;
    }

    [GeneratedRegex("^[\\p{L}\\p{N}\\s.+_#:\"'/-]+$", RegexOptions.CultureInvariant)]
    private static partial Regex ResearchQueryPattern();
    [GeneratedRegex("^[a-z0-9]+(?:-[a-z0-9]+)*$", RegexOptions.CultureInvariant)]
    private static partial Regex CategoryPattern();
    [GeneratedRegex("^[0-9]+\\.[0-9]+\\.[0-9]+(?:-[0-9A-Za-z.-]+)?(?:\\+[0-9A-Za-z.-]+)?$", RegexOptions.CultureInvariant)]
    private static partial Regex VersionPattern();
    [GeneratedRegex("[^\\p{L}\\p{N}]+", RegexOptions.CultureInvariant)]
    private static partial Regex NonWordPattern();
}

public sealed class ProductFactoryRequestException(string field, string message) : Exception(message)
{
    public string Field { get; } = field;
}

public sealed class ProductFactoryResearchException(string code) : Exception(code)
{
    public string Code { get; } = code;
}
