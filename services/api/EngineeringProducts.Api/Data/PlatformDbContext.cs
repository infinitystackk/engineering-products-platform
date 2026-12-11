using EngineeringProducts.Api.Catalogue.Domain;
using EngineeringProducts.Api.Identity.Domain;
using EngineeringProducts.Api.Products.Domain;
using EngineeringProducts.Api.Workspaces.Domain;
using EngineeringProducts.Api.ProductFactory.Domain;
using EngineeringProducts.Api.Commerce.Domain;
using Microsoft.EntityFrameworkCore;

namespace EngineeringProducts.Api.Data;

public sealed class PlatformDbContext(DbContextOptions<PlatformDbContext> options) : DbContext(options)
{
    public DbSet<ProductRecord> Products => Set<ProductRecord>();
    public DbSet<ProductRelease> ProductReleases => Set<ProductRelease>();
    public DbSet<ProductReviewDecision> ProductReviewDecisions => Set<ProductReviewDecision>();
    public DbSet<CatalogueListing> CatalogueListings => Set<CatalogueListing>();
    public DbSet<PlatformTenant> Tenants => Set<PlatformTenant>();
    public DbSet<PlatformUser> Users => Set<PlatformUser>();
    public DbSet<PlatformAuditEvent> AuditEvents => Set<PlatformAuditEvent>();
    public DbSet<PlatformProject> Projects => Set<PlatformProject>();
    public DbSet<PlatformEnvironment> Environments => Set<PlatformEnvironment>();
    public DbSet<ProductFactoryProblem> ProductFactoryProblems => Set<ProductFactoryProblem>();
    public DbSet<ProductFactoryEvidence> ProductFactoryEvidence => Set<ProductFactoryEvidence>();
    public DbSet<ProductFactoryAgentExecution> ProductFactoryAgentExecutions => Set<ProductFactoryAgentExecution>();
    public DbSet<ProductFactorySolution> ProductFactorySolutions => Set<ProductFactorySolution>();
    public DbSet<ProductFactoryProductDraft> ProductFactoryProductDrafts => Set<ProductFactoryProductDraft>();
    public DbSet<CommercePurchase> CommercePurchases => Set<CommercePurchase>();
    public DbSet<SandboxWebhookReceipt> SandboxWebhookReceipts => Set<SandboxWebhookReceipt>();
    public DbSet<SandboxFeeEntry> SandboxFeeEntries => Set<SandboxFeeEntry>();
    public DbSet<CommerceEntitlement> CommerceEntitlements => Set<CommerceEntitlement>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("product_registry");

        modelBuilder.Entity<ProductRecord>(entity =>
        {
            entity.ToTable("products", "product_registry");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Slug).HasMaxLength(120).IsRequired();
            entity.Property(x => x.Name).HasMaxLength(160).IsRequired();
            entity.Property(x => x.Description).HasMaxLength(4000).IsRequired();
            entity.HasIndex(x => x.OwnerTenantId).HasFilter("\"OwnerTenantId\" IS NOT NULL");
            entity.ToTable(table => table.HasCheckConstraint("CK_products_OwnerAssociation",
                "(\"OwnerTenantId\" IS NULL AND \"OwnerUserId\" IS NULL) OR (\"OwnerTenantId\" IS NOT NULL AND \"OwnerUserId\" IS NOT NULL)"));
            entity.HasOne<PlatformTenant>().WithMany().HasForeignKey(x => x.OwnerTenantId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<PlatformUser>().WithMany().HasForeignKey(x => x.OwnerUserId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => x.Slug).IsUnique();
        });

        modelBuilder.Entity<ProductRelease>(entity =>
        {
            entity.ToTable("product_releases", "product_registry");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Version).HasMaxLength(80).IsRequired();
            entity.Property(x => x.ManifestJson).HasColumnType("jsonb").IsRequired();
            entity.Property(x => x.ArtifactSha256).HasMaxLength(64).IsRequired();
            entity.Property(x => x.ArtifactRelativePath).HasMaxLength(512);
            entity.Property(x => x.Status).HasMaxLength(24).IsRequired();
            entity.HasIndex(x => new { x.ProductId, x.Version }).IsUnique();
            entity.HasOne(x => x.Product)
                .WithMany()
                .HasForeignKey(x => x.ProductId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ProductReviewDecision>(entity =>
        {
            entity.ToTable("product_review_decisions", "product_registry");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Action).HasMaxLength(24).IsRequired();
            entity.Property(x => x.Comment).HasMaxLength(2000).IsRequired();
            entity.Property(x => x.CreatedAtUtc).IsRequired();
            entity.HasIndex(x => new { x.ProductReleaseId, x.CreatedAtUtc });
            entity.HasIndex(x => new { x.ReviewerUserId, x.CreatedAtUtc });
            entity.HasOne<ProductRelease>().WithMany().HasForeignKey(x => x.ProductReleaseId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<PlatformUser>().WithMany().HasForeignKey(x => x.ReviewerUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<CatalogueListing>(entity =>
        {
            entity.ToTable("listings", "catalogue", table =>
            {
                table.HasCheckConstraint("CK_listings_PriceMinorUnits_Range", "\"PriceMinorUnits\" BETWEEN 0 AND 1000000");
                table.HasCheckConstraint("CK_listings_Currency_Code", "\"Currency\" ~ '^[A-Z]{3}$'");
            });
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Category).HasMaxLength(120).IsRequired();
            entity.Property(x => x.Summary).HasMaxLength(1000).IsRequired();
            entity.Property(x => x.PriceMinorUnits).HasDefaultValue(0);
            entity.Property(x => x.Currency).HasMaxLength(3).HasDefaultValue("USD").IsRequired();
            entity.HasIndex(x => x.ProductId).IsUnique();
            entity.HasIndex(x => new { x.IsPublished, x.Category, x.SortOrder });
        });

        modelBuilder.Entity<PlatformTenant>(entity =>
        {
            entity.ToTable("tenants", "platform_identity");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Name).HasMaxLength(120).IsRequired();
            entity.Property(x => x.Slug).HasMaxLength(80).IsRequired();
            entity.Property(x => x.CreatedAtUtc).IsRequired();
            entity.HasIndex(x => x.Slug).IsUnique();
        });

        modelBuilder.Entity<PlatformUser>(entity =>
        {
            entity.ToTable("users", "platform_identity");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Email).HasMaxLength(254).IsRequired();
            entity.Property(x => x.NormalizedEmail).HasMaxLength(254).IsRequired();
            entity.Property(x => x.DisplayName).HasMaxLength(120).IsRequired();
            entity.Property(x => x.PasswordHash).HasMaxLength(512).IsRequired();
            entity.Property(x => x.TenantRole).HasMaxLength(32).IsRequired();
            entity.Property(x => x.ExternalIssuer).HasMaxLength(512);
            entity.Property(x => x.ExternalSubject).HasMaxLength(256);
            entity.HasIndex(x => new { x.ExternalIssuer, x.ExternalSubject })
                .IsUnique()
                .HasFilter("\"ExternalIssuer\" IS NOT NULL AND \"ExternalSubject\" IS NOT NULL");
            entity.Property(x => x.CreatedAtUtc).IsRequired();
            entity.Property(x => x.UpdatedAtUtc).IsRequired();
            entity.HasIndex(x => x.NormalizedEmail).IsUnique();
            entity.HasOne(x => x.Tenant).WithMany(x => x.Users).HasForeignKey(x => x.TenantId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<PlatformAuditEvent>(entity =>
        {
            entity.ToTable("audit_events", "platform_identity");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Action).HasMaxLength(80).IsRequired();
            entity.Property(x => x.Target).HasMaxLength(160).IsRequired();
            entity.Property(x => x.Outcome).HasMaxLength(24).IsRequired();
            entity.Property(x => x.CreatedAtUtc).IsRequired();
            entity.HasIndex(x => new { x.TenantId, x.CreatedAtUtc });
            entity.HasIndex(x => new { x.ActorUserId, x.CreatedAtUtc });
        });

        modelBuilder.Entity<PlatformProject>(entity =>
        {
            entity.ToTable("projects", "platform_workspace");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Slug).HasMaxLength(64).IsRequired();
            entity.Property(x => x.Name).HasMaxLength(120).IsRequired();
            entity.Property(x => x.Description).HasMaxLength(1000).IsRequired();
            entity.Property(x => x.Status).HasMaxLength(16).IsRequired();
            entity.HasIndex(x => new { x.TenantId, x.Slug }).IsUnique();
            entity.HasIndex(x => new { x.TenantId, x.Status, x.Name });
            entity.HasOne<PlatformTenant>().WithMany().HasForeignKey(x => x.TenantId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<PlatformEnvironment>(entity =>
        {
            entity.ToTable("environments", "platform_workspace");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Slug).HasMaxLength(64).IsRequired();
            entity.Property(x => x.Name).HasMaxLength(80).IsRequired();
            entity.Property(x => x.Tier).HasMaxLength(20).IsRequired();
            entity.Property(x => x.Status).HasMaxLength(16).IsRequired();
            entity.HasIndex(x => new { x.ProjectId, x.Slug }).IsUnique();
            entity.HasIndex(x => new { x.ProjectId, x.Status, x.Tier });
            entity.HasOne<PlatformProject>().WithMany().HasForeignKey(x => x.ProjectId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ProductFactoryProblem>(entity =>
        {
            entity.ToTable("problems", "product_factory", table =>
                table.HasCheckConstraint("CK_product_factory_problems_price", "\"RecommendedPriceMinorUnits\" BETWEEN 0 AND 1000000"));
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Fingerprint).HasMaxLength(64).IsRequired();
            entity.Property(x => x.Title).HasMaxLength(300).IsRequired();
            entity.Property(x => x.Category).HasMaxLength(80).IsRequired();
            entity.Property(x => x.Description).HasMaxLength(1200).IsRequired();
            entity.Property(x => x.Status).HasMaxLength(24).IsRequired();
            entity.Property(x => x.Confidence).HasMaxLength(16).IsRequired();
            entity.Property(x => x.FrequencyAssessment).HasMaxLength(300).IsRequired();
            entity.Property(x => x.CurrentWorkarounds).HasMaxLength(500).IsRequired();
            entity.Property(x => x.ExistingSolutionsJson).HasColumnType("jsonb").IsRequired();
            entity.Property(x => x.SolutionGap).HasMaxLength(1000).IsRequired();
            entity.Property(x => x.AutomationPotential).HasMaxLength(500).IsRequired();
            entity.Property(x => x.SecurityImplications).HasMaxLength(500).IsRequired();
            entity.Property(x => x.AffectedRolesJson).HasColumnType("jsonb").IsRequired();
            entity.Property(x => x.ScoreFactorsJson).HasColumnType("jsonb");
            entity.Property(x => x.ScoringRationale).HasMaxLength(1000);
            entity.Property(x => x.Complexity).HasMaxLength(24);
            entity.Property(x => x.Currency).HasMaxLength(3).IsRequired();
            entity.HasIndex(x => new { x.TenantId, x.Fingerprint }).IsUnique();
            entity.HasIndex(x => new { x.TenantId, x.Status, x.OpportunityScore });
        });

        modelBuilder.Entity<ProductFactoryEvidence>(entity =>
        {
            entity.ToTable("evidence", "product_factory");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Source).HasMaxLength(32).IsRequired();
            entity.Property(x => x.ExternalId).HasMaxLength(80).IsRequired();
            entity.Property(x => x.SourceUrl).HasMaxLength(1000).IsRequired();
            entity.Property(x => x.SourceTitle).HasMaxLength(300).IsRequired();
            entity.Property(x => x.Summary).HasMaxLength(1200).IsRequired();
            entity.Property(x => x.Repository).HasMaxLength(300).IsRequired();
            entity.HasIndex(x => new { x.TenantId, x.Source, x.ExternalId }).IsUnique();
            entity.HasIndex(x => new { x.ProblemId, x.Repository });
            entity.HasOne(x => x.Problem).WithMany(x => x.Evidence)
                .HasForeignKey(x => x.ProblemId).OnDelete(DeleteBehavior.Restrict).IsRequired();
        });

        modelBuilder.Entity<ProductFactoryAgentExecution>(entity =>
        {
            entity.ToTable("agent_executions", "product_factory", table =>
            {
                table.HasCheckConstraint("CK_product_factory_execution_tokens", "\"TokenCount\" >= 0");
                table.HasCheckConstraint("CK_product_factory_execution_cost", "\"EstimatedCostUsd\" >= 0");
            });
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Agent).HasMaxLength(64).IsRequired();
            entity.Property(x => x.Status).HasMaxLength(16).IsRequired();
            entity.Property(x => x.Provider).HasMaxLength(100).IsRequired();
            entity.Property(x => x.InputJson).HasColumnType("jsonb").IsRequired();
            entity.Property(x => x.OutputJson).HasColumnType("jsonb");
            entity.Property(x => x.FailureCode).HasMaxLength(100);
            entity.Property(x => x.EstimatedCostUsd).HasPrecision(12, 6);
            entity.HasIndex(x => new { x.TenantId, x.Agent, x.Status, x.StartedAtUtc });
        });

        modelBuilder.Entity<ProductFactorySolution>(entity =>
        {
            entity.ToTable("solutions", "product_factory");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Title).HasMaxLength(160).IsRequired();
            entity.Property(x => x.Description).HasMaxLength(3000).IsRequired();
            entity.Property(x => x.Technology).HasMaxLength(120).IsRequired();
            entity.Property(x => x.Architecture).HasMaxLength(5000).IsRequired();
            entity.Property(x => x.AcceptanceCriteriaJson).HasColumnType("jsonb").IsRequired();
            entity.Property(x => x.Status).HasMaxLength(24).IsRequired();
            entity.Property(x => x.Authorship).HasMaxLength(32).IsRequired();
            entity.HasIndex(x => new { x.ProblemId, x.CreatedAtUtc });
            entity.HasOne(x => x.Problem).WithMany().HasForeignKey(x => x.ProblemId)
                .OnDelete(DeleteBehavior.Restrict).IsRequired();
        });

        modelBuilder.Entity<ProductFactoryProductDraft>(entity =>
        {
            entity.ToTable("product_drafts", "product_factory", table =>
            {
                table.HasCheckConstraint("CK_product_factory_draft_price", "\"PriceMinorUnits\" BETWEEN 0 AND 1000000");
                table.HasCheckConstraint("CK_product_factory_draft_currency", "\"Currency\" ~ '^[A-Z]{3}$'");
            });
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Slug).HasMaxLength(120).IsRequired();
            entity.Property(x => x.Name).HasMaxLength(160).IsRequired();
            entity.Property(x => x.Description).HasMaxLength(4000).IsRequired();
            entity.Property(x => x.Category).HasMaxLength(120).IsRequired();
            entity.Property(x => x.Version).HasMaxLength(80).IsRequired();
            entity.Property(x => x.Currency).HasMaxLength(3).IsRequired();
            entity.Property(x => x.Status).HasMaxLength(24).IsRequired();
            entity.Property(x => x.ArtifactRelativePath).HasMaxLength(512).IsRequired();
            entity.Property(x => x.ArtifactSha256).HasMaxLength(64).IsRequired();
            entity.Property(x => x.TestReportJson).HasColumnType("jsonb").IsRequired();
            entity.Property(x => x.ManifestJson).HasColumnType("jsonb").IsRequired();
            entity.HasIndex(x => new { x.TenantId, x.Slug, x.Version }).IsUnique();
            entity.HasIndex(x => new { x.TenantId, x.Status, x.CreatedAtUtc });
            entity.HasOne<ProductFactoryProblem>().WithMany().HasForeignKey(x => x.ProblemId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<CommercePurchase>(entity =>
        {
            entity.ToTable("purchases", "commerce", table =>
            {
                table.HasCheckConstraint("CK_commerce_purchases_price", "\"PriceMinorUnits\" BETWEEN 0 AND 1000000");
                table.HasCheckConstraint("CK_commerce_purchases_currency", "\"Currency\" ~ '^[A-Z]{3}$'");
            });
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Currency).HasMaxLength(3).IsRequired();
            entity.Property(x => x.PaymentStatus).HasMaxLength(32).IsRequired();
            entity.Property(x => x.SandboxCheckoutId).HasMaxLength(128);
            entity.Property(x => x.SandboxPaymentIntentId).HasMaxLength(128);
            entity.Property(x => x.SandboxRefundId).HasMaxLength(128);
            entity.HasIndex(x => x.SandboxCheckoutId).IsUnique();
            entity.HasIndex(x => x.SandboxPaymentIntentId).IsUnique();
            entity.HasIndex(x => x.SandboxRefundId).IsUnique();
            entity.HasIndex(x => new { x.TenantId, x.UserId, x.ProductReleaseId }).IsUnique()
                .HasFilter("\"PaymentStatus\" IN ('sandbox-pending', 'sandbox-completed', 'sandbox-refund-pending')");
            entity.HasIndex(x => new { x.TenantId, x.UserId, x.CreatedAtUtc });
            entity.HasOne<PlatformTenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<PlatformUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ProductRecord>().WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ProductRelease>().WithMany().HasForeignKey(x => x.ProductReleaseId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<CommerceEntitlement>(entity =>
        {
            entity.ToTable("entitlements", "commerce");
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.TenantId, x.UserId, x.ProductReleaseId }).IsUnique();
            entity.HasIndex(x => new { x.TenantId, x.UserId, x.RevokedAtUtc, x.ExpiresAtUtc });
            entity.HasOne<PlatformTenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<PlatformUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ProductRelease>().WithMany().HasForeignKey(x => x.ProductReleaseId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<CommercePurchase>().WithMany().HasForeignKey(x => x.PurchaseId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<SandboxWebhookReceipt>(entity =>
        {
            entity.ToTable("sandbox_webhook_receipts", "commerce");
            entity.HasKey(x => x.EventId);
            entity.Property(x => x.EventId).HasMaxLength(128);
            entity.HasOne<CommercePurchase>().WithMany().HasForeignKey(x => x.PurchaseId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<SandboxFeeEntry>(entity =>
        {
            entity.ToTable("sandbox_fee_entries", "commerce");
            entity.HasKey(x => new { x.PurchaseId, x.Kind });
            entity.Property(x => x.Kind).HasMaxLength(32);
            entity.Property(x => x.Currency).HasMaxLength(3);
            entity.HasOne<CommercePurchase>().WithMany().HasForeignKey(x => x.PurchaseId).OnDelete(DeleteBehavior.Restrict);
        });

        base.OnModelCreating(modelBuilder);
    }
}
