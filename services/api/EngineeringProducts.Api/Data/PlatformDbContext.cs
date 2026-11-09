using EngineeringProducts.Api.Catalogue.Domain;
using EngineeringProducts.Api.Products.Domain;
using EngineeringProducts.Api.Identity.Domain;
using EngineeringProducts.Api.Workspaces.Domain;
using EngineeringProducts.Api.Secrets.Domain;
using EngineeringProducts.Api.Integrations.Domain;
using EngineeringProducts.Api.Workflows.Domain;
using EngineeringProducts.Api.Jobs.Domain;
using EngineeringProducts.Api.Approvals.Domain;
using EngineeringProducts.Api.Notifications.Domain;
using EngineeringProducts.Api.Artifacts.Domain;
using EngineeringProducts.Api.Kubernetes.Domain;
using EngineeringProducts.Api.IaC.Domain;
using EngineeringProducts.Api.DataOps.Domain;
using EngineeringProducts.Api.MLOps.Domain;
using EngineeringProducts.Api.MLOps.Domain;
using Microsoft.EntityFrameworkCore;

namespace EngineeringProducts.Api.Data;

public sealed class PlatformDbContext(DbContextOptions<PlatformDbContext> options) : DbContext(options)
{
    public DbSet<ProductRecord> Products => Set<ProductRecord>();
    public DbSet<ProductRelease> ProductReleases => Set<ProductRelease>();
    public DbSet<CatalogueListing> CatalogueListings => Set<CatalogueListing>();
    public DbSet<VendorProfile> VendorProfiles => Set<VendorProfile>();
    public DbSet<PlatformTenant> Tenants => Set<PlatformTenant>();
    public DbSet<PlatformUser> Users => Set<PlatformUser>();
    public DbSet<PlatformAuditEvent> AuditEvents => Set<PlatformAuditEvent>();
    public DbSet<PlatformProject> Projects => Set<PlatformProject>();
    public DbSet<PlatformEnvironment> Environments => Set<PlatformEnvironment>();
    public DbSet<PlatformSecret> Secrets => Set<PlatformSecret>();
    public DbSet<PlatformIntegration> Integrations => Set<PlatformIntegration>();
    public DbSet<PlatformWorkflowDefinition> Workflows => Set<PlatformWorkflowDefinition>();
    public DbSet<PlatformJob> Jobs => Set<PlatformJob>();
    public DbSet<PlatformApprovalRequest> Approvals => Set<PlatformApprovalRequest>();
    public DbSet<PlatformNotification> Notifications => Set<PlatformNotification>();
    public DbSet<PlatformArtifact> Artifacts => Set<PlatformArtifact>();
    public DbSet<PlatformKubernetesCluster> KubernetesClusters => Set<PlatformKubernetesCluster>();
    public DbSet<PlatformKubernetesInventorySnapshot> KubernetesInventorySnapshots => Set<PlatformKubernetesInventorySnapshot>();
    public DbSet<InfrastructureWorkspace> InfrastructureWorkspaces => Set<InfrastructureWorkspace>();
    public DbSet<InfrastructureExecutionJob> InfrastructureExecutionJobs => Set<InfrastructureExecutionJob>();
    public DbSet<DataOpsPipelineVersion> DataOpsPipelineVersions => Set<DataOpsPipelineVersion>();
    public DbSet<DataOpsDeploymentTarget> DataOpsDeploymentTargets => Set<DataOpsDeploymentTarget>();
    public DbSet<DataOpsPipelineRun> DataOpsPipelineRuns => Set<DataOpsPipelineRun>();
    public DbSet<MLOpsModelVersion> MLOpsModelVersions => Set<MLOpsModelVersion>();
    public DbSet<MLOpsEvaluation> MLOpsEvaluations => Set<MLOpsEvaluation>();
    public DbSet<MLOpsPromotion> MLOpsPromotions => Set<MLOpsPromotion>();
    public DbSet<MLOpsModelVersion> MLOpsModelVersions => Set<MLOpsModelVersion>();
    public DbSet<MLOpsEvaluation> MLOpsEvaluations => Set<MLOpsEvaluation>();
    public DbSet<MLOpsPromotion> MLOpsPromotions => Set<MLOpsPromotion>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("product_registry");

        modelBuilder.Entity<ProductRecord>(entity =>
        {
            entity.ToTable("products", "product_registry", table =>
                table.HasCheckConstraint("CK_products_LifecycleStatus", "\"LifecycleStatus\" IN ('draft', 'published')"));
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Slug).HasMaxLength(120).IsRequired();
            entity.Property(x => x.Name).HasMaxLength(160).IsRequired();
            entity.Property(x => x.Description).HasMaxLength(4000).IsRequired();
            entity.Property(x => x.OwnerSubjectId).HasMaxLength(200);
            entity.Property(x => x.LifecycleStatus).HasMaxLength(24).HasDefaultValue("published").IsRequired();
            entity.HasIndex(x => x.Slug).IsUnique();
            entity.HasIndex(x => x.OwnerSubjectId);
        });

        modelBuilder.Entity<ProductRelease>(entity =>
        {
            entity.ToTable("product_releases", "product_registry", table =>
            {
                table.HasCheckConstraint("CK_product_releases_Status", "\"Status\" IN ('quarantined', 'validated', 'rejected', 'published')");
                table.HasCheckConstraint("CK_product_releases_ArtifactBytes", "\"ArtifactBytes\" >= 0");
            });
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Version).HasMaxLength(80).IsRequired();
            entity.Property(x => x.ManifestJson).HasColumnType("jsonb").IsRequired();
            entity.Property(x => x.ArtifactSha256).HasMaxLength(64).IsRequired();
            entity.Property(x => x.Status).HasMaxLength(24).IsRequired();
            entity.Property(x => x.ArtifactStorageKey).HasMaxLength(240);
            entity.Property(x => x.ValidationEvidenceJson).HasColumnType("jsonb").HasDefaultValueSql("'[]'::jsonb").IsRequired();
            entity.Property(x => x.PublishedBySubjectId).HasMaxLength(200);
            entity.HasIndex(x => new { x.ProductId, x.Version }).IsUnique();
            entity.HasOne(x => x.Product)
                .WithMany()
                .HasForeignKey(x => x.ProductId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<CatalogueListing>(entity =>
        {
            entity.ToTable("listings", "catalogue", table =>
            {
                table.HasCheckConstraint("CK_catalogue_listings_ListingType", "\"ListingType\" IN ('official', 'third-party')");
                table.HasCheckConstraint("CK_catalogue_listings_SubmissionStatus", "\"SubmissionStatus\" IN ('draft', 'pending', 'approved', 'rejected', 'changes-requested')");
                table.HasCheckConstraint("CK_catalogue_listings_PricingModel", "\"PricingModel\" IN ('free', 'one-time', 'subscription', 'quote')");
                table.HasCheckConstraint("CK_catalogue_listings_PriceAmount", "\"PriceAmount\" IS NULL OR \"PriceAmount\" >= 0");
                table.HasCheckConstraint("CK_catalogue_listings_PublicApproval", "NOT \"IsPublished\" OR \"SubmissionStatus\" = 'approved'");
            });
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Category).HasMaxLength(120).IsRequired();
            entity.Property(x => x.Summary).HasMaxLength(1000).IsRequired();
            entity.Property(x => x.ListingType).HasMaxLength(24).HasDefaultValue("official").IsRequired();
            entity.Property(x => x.SubmissionStatus).HasMaxLength(24).HasDefaultValue("approved").IsRequired();
            entity.Property(x => x.VendorSubjectId).HasMaxLength(200);
            entity.Property(x => x.TagsJson).HasColumnType("jsonb").HasDefaultValueSql("'[]'::jsonb").IsRequired();
            entity.Property(x => x.ScreenshotsJson).HasColumnType("jsonb").HasDefaultValueSql("'[]'::jsonb").IsRequired();
            entity.Property(x => x.DocumentationUrlsJson).HasColumnType("jsonb").HasDefaultValueSql("'[]'::jsonb").IsRequired();
            entity.Property(x => x.SupportedPlatformsJson).HasColumnType("jsonb").HasDefaultValueSql("'[]'::jsonb").IsRequired();
            entity.Property(x => x.DependenciesJson).HasColumnType("jsonb").HasDefaultValueSql("'[]'::jsonb").IsRequired();
            entity.Property(x => x.PricingModel).HasMaxLength(24).HasDefaultValue("free").IsRequired();
            entity.Property(x => x.PriceAmount).HasPrecision(12, 2);
            entity.Property(x => x.Currency).HasMaxLength(3).HasDefaultValue("USD").IsRequired();
            entity.Property(x => x.LicenseName).HasMaxLength(120).HasDefaultValue("Not specified").IsRequired();
            entity.Property(x => x.LicenseTermsUrl).HasMaxLength(2000);
            entity.Property(x => x.ReleaseNotes).HasMaxLength(4000).HasDefaultValue("").IsRequired();
            entity.HasIndex(x => x.ProductId).IsUnique();
            entity.HasIndex(x => new { x.IsPublished, x.Category, x.SortOrder });
            entity.HasIndex(x => new { x.ListingType, x.SubmissionStatus, x.VendorSubjectId });
        });

        modelBuilder.Entity<VendorProfile>(entity =>
        {
            entity.ToTable("vendor_profiles", "catalogue");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.VendorSubjectId).HasMaxLength(200).IsRequired();
            entity.Property(x => x.Slug).HasMaxLength(140).IsRequired();
            entity.Property(x => x.BusinessName).HasMaxLength(160).IsRequired();
            entity.Property(x => x.Website).HasMaxLength(2000);
            entity.Property(x => x.Description).HasMaxLength(2000).IsRequired();
            entity.Property(x => x.IsPublic).HasDefaultValue(false).IsRequired();
            entity.HasIndex(x => x.VendorSubjectId).IsUnique();
            entity.HasIndex(x => x.Slug).IsUnique();
            entity.HasIndex(x => new { x.IsPublic, x.Slug });
        });


        modelBuilder.Entity<PlatformTenant>(entity =>
        {
            entity.ToTable("tenants", "platform_identity");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Name).HasMaxLength(120).IsRequired();
            entity.Property(x => x.Slug).HasMaxLength(80).IsRequired();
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
            entity.Property(x => x.IsSuspended).HasDefaultValue(false).IsRequired();
            entity.Property(x => x.IsVendor).HasDefaultValue(false).IsRequired();
            entity.Property(x => x.IsVendorSuspended).HasDefaultValue(false).IsRequired();
            entity.HasIndex(x => x.NormalizedEmail).IsUnique();
            entity.HasIndex(x => x.TenantId);
            entity.HasOne(x => x.Tenant).WithMany(x => x.Users)
                .HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<PlatformAuditEvent>(entity =>
        {
            entity.ToTable("audit_events", "platform_identity");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Action).HasMaxLength(80).IsRequired();
            entity.Property(x => x.Target).HasMaxLength(160).IsRequired();
            entity.Property(x => x.Outcome).HasMaxLength(24).IsRequired();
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
                .OnDelete(DeleteBehavior.Restrict).HasConstraintName("FK_iac_workspaces_tenants_TenantId");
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
                .OnDelete(DeleteBehavior.Restrict).HasConstraintName("FK_iac_workspaces_projects_ProjectId");
        });


        modelBuilder.Entity<PlatformSecret>(entity =>
        {
            entity.ToTable("secrets", "platform_secrets");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Name).HasMaxLength(120).IsRequired();
            entity.Property(x => x.Ciphertext).HasColumnType("text").IsRequired();
            entity.Property(x => x.Nonce).HasMaxLength(32).IsRequired();
            entity.Property(x => x.AuthenticationTag).HasMaxLength(32).IsRequired();
            entity.Property(x => x.KeyVersion).IsRequired();
            entity.HasIndex(x => new { x.TenantId, x.Name }).IsUnique();
            entity.HasOne<PlatformTenant>().WithMany().HasForeignKey(x => x.TenantId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<PlatformIntegration>(entity =>
        {
            entity.ToTable("integrations", "platform_integrations", table =>
                table.HasCheckConstraint("CK_integrations_Status", "\"Status\" IN ('configured', 'disabled')"));
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Name).HasMaxLength(120).IsRequired();
            entity.Property(x => x.Provider).HasMaxLength(40).IsRequired();
            entity.Property(x => x.ConfigurationJson).HasColumnType("jsonb").IsRequired();
            entity.Property(x => x.Status).HasMaxLength(24).IsRequired();
            entity.HasIndex(x => new { x.TenantId, x.Provider, x.Name }).IsUnique();
            entity.HasIndex(x => x.CredentialSecretId);
            entity.HasOne<PlatformTenant>().WithMany().HasForeignKey(x => x.TenantId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<PlatformSecret>().WithMany().HasForeignKey(x => x.CredentialSecretId)
                .OnDelete(DeleteBehavior.Restrict);
        });


        modelBuilder.Entity<PlatformWorkflowDefinition>(entity =>
        {
            entity.ToTable("workflow_definitions", "platform_workflows");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Name).HasMaxLength(120).IsRequired();
            entity.Property(x => x.Version).IsRequired();
            entity.Property(x => x.DefinitionJson).HasColumnType("jsonb").IsRequired();
            entity.Property(x => x.CreatedBySubjectId).HasMaxLength(200).IsRequired();
            entity.HasIndex(x => new { x.TenantId, x.Name, x.Version }).IsUnique();
            entity.HasOne<PlatformTenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict).HasConstraintName("FK_workflow_definitions_tenants_TenantId");
        });

        modelBuilder.Entity<PlatformJob>(entity =>
        {
            entity.ToTable("jobs", "platform_jobs", table =>
            {
                table.HasCheckConstraint("CK_jobs_Status", "\"Status\" IN ('pending', 'running', 'completed', 'failed')");
                table.HasCheckConstraint("CK_jobs_Attempts", "\"Attempts\" >= 0");
            });
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Status).HasMaxLength(20).IsRequired();
            entity.Property(x => x.InputJson).HasColumnType("jsonb").IsRequired();
            entity.Property(x => x.ResultJson).HasColumnType("jsonb");
            entity.Property(x => x.Error).HasMaxLength(1000);
            entity.HasIndex(x => new { x.TenantId, x.Status, x.CreatedAtUtc });
            entity.HasOne<PlatformTenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<PlatformWorkflowDefinition>().WithMany().HasForeignKey(x => x.WorkflowDefinitionId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<PlatformApprovalRequest>(entity =>
        {
            entity.ToTable("approval_requests", "platform_approvals", table =>
                table.HasCheckConstraint("CK_approval_requests_Status", "\"Status\" IN ('pending', 'approved', 'rejected', 'changes-requested')"));
            entity.HasKey(x => x.Id);
            entity.Property(x => x.RequestedBySubjectId).HasMaxLength(200).IsRequired();
            entity.Property(x => x.RequiredRole).HasMaxLength(80).IsRequired();
            entity.Property(x => x.Action).HasMaxLength(80).IsRequired();
            entity.Property(x => x.Resource).HasMaxLength(240).IsRequired();
            entity.Property(x => x.Reason).HasMaxLength(1000).IsRequired();
            entity.Property(x => x.Status).HasMaxLength(20).IsRequired();
            entity.Property(x => x.DecidedBySubjectId).HasMaxLength(200);
            entity.Property(x => x.DecisionReason).HasMaxLength(1000);
            entity.HasIndex(x => new { x.TenantId, x.Status, x.CreatedAtUtc });
            entity.HasOne<PlatformTenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<PlatformNotification>(entity =>
        {
            entity.ToTable("notifications", "platform_notifications");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.RecipientSubjectId).HasMaxLength(200).IsRequired();
            entity.Property(x => x.Title).HasMaxLength(120).IsRequired();
            entity.Property(x => x.Message).HasMaxLength(2000).IsRequired();
            entity.HasIndex(x => new { x.TenantId, x.RecipientSubjectId, x.CreatedAtUtc });
            entity.HasIndex(x => new { x.TenantId, x.RecipientSubjectId, x.IsRead });
            entity.HasOne<PlatformTenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        });


        modelBuilder.Entity<PlatformArtifact>(entity =>
        {
            entity.ToTable("artifacts", "platform_artifacts", table =>
                table.HasCheckConstraint("CK_artifacts_ByteLength", "\"ByteLength\" >= 0"));
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Name).HasMaxLength(160).IsRequired();
            entity.Property(x => x.Version).HasMaxLength(80).IsRequired();
            entity.Property(x => x.ContentType).HasMaxLength(200).IsRequired();
            entity.Property(x => x.Sha256).HasMaxLength(64).IsRequired();
            entity.Property(x => x.StorageKey).HasMaxLength(200).IsRequired();
            entity.Property(x => x.CreatedBySubjectId).HasMaxLength(200).IsRequired();
            entity.HasIndex(x => new { x.TenantId, x.Name, x.Version }).IsUnique();
            entity.HasOne<PlatformTenant>().WithMany().HasForeignKey(x => x.TenantId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<PlatformKubernetesCluster>(entity =>
        {
            entity.ToTable("clusters", "platform_kubernetes", table =>
                table.HasCheckConstraint("CK_kubernetes_clusters_Status",
                    "\"Status\" IN ('configured', 'connected', 'connection-failed', 'disabled')"));
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Name).HasMaxLength(120).IsRequired();
            entity.Property(x => x.Endpoint).HasMaxLength(500).IsRequired();
            entity.Property(x => x.Status).HasMaxLength(24).IsRequired();
            entity.Property(x => x.KubernetesVersion).HasMaxLength(80);
            entity.HasIndex(x => new { x.TenantId, x.Name }).IsUnique();
            entity.HasIndex(x => x.CredentialSecretId);
            entity.HasIndex(x => x.ProjectId);
            entity.HasOne<PlatformTenant>().WithMany().HasForeignKey(x => x.TenantId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<PlatformSecret>().WithMany().HasForeignKey(x => x.CredentialSecretId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<PlatformProject>().WithMany().HasForeignKey(x => x.ProjectId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<PlatformKubernetesInventorySnapshot>(entity =>
        {
            entity.ToTable("inventory_snapshots", "platform_kubernetes");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.InventoryJson).HasColumnType("jsonb").IsRequired();
            entity.Property(x => x.NamespaceCount).IsRequired();
            entity.Property(x => x.NodeCount).IsRequired();
            entity.Property(x => x.PodCount).IsRequired();
            entity.Property(x => x.DeploymentCount).IsRequired();
            entity.HasIndex(x => new { x.TenantId, x.ClusterId, x.CapturedAtUtc });
            entity.HasOne<PlatformTenant>().WithMany().HasForeignKey(x => x.TenantId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<PlatformKubernetesCluster>().WithMany().HasForeignKey(x => x.ClusterId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<InfrastructureExecutionJob>(entity =>
        {
            entity.ToTable("execution_jobs", "platform_iac", table =>
            {
                table.HasCheckConstraint("CK_iac_execution_jobs_Operation", "\"Operation\" IN ('validate')");
                table.HasCheckConstraint("CK_iac_execution_jobs_Status", "\"Status\" IN ('pending', 'running', 'succeeded', 'failed')");
                table.HasCheckConstraint("CK_iac_execution_jobs_Attempts", "\"Attempts\" >= 0");
            });
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Operation).HasMaxLength(24).IsRequired();
            entity.Property(x => x.Status).HasMaxLength(20).IsRequired();
            entity.Property(x => x.InputJson).HasColumnType("jsonb").IsRequired();
            entity.Property(x => x.ResultJson).HasColumnType("jsonb");
            entity.Property(x => x.Error).HasMaxLength(1000);
            entity.HasIndex(x => new { x.TenantId, x.CreatedAtUtc });
            entity.HasIndex(x => new { x.Status, x.CreatedAtUtc });
            entity.HasIndex(x => new { x.WorkspaceId, x.Operation }).IsUnique()
                .HasFilter("\"Status\" IN ('pending', 'running')");
            entity.HasIndex(x => x.WorkspaceId);
            entity.HasOne<PlatformTenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict).HasConstraintName("FK_iac_execution_jobs_tenants_TenantId");
            entity.HasOne<InfrastructureWorkspace>().WithMany().HasForeignKey(x => x.WorkspaceId).OnDelete(DeleteBehavior.Restrict).HasConstraintName("FK_iac_execution_jobs_workspaces_WorkspaceId");
        });

        modelBuilder.Entity<InfrastructureWorkspace>(entity =>
        {
            entity.ToTable("workspaces", "platform_iac", table =>
            {
                table.HasCheckConstraint("CK_iac_workspaces_Provider", "\"Provider\" IN ('azure', 'aws', 'gcp')");
                table.HasCheckConstraint("CK_iac_workspaces_Status", "\"Status\" IN ('active', 'archived')");
            });
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Name).HasMaxLength(120).IsRequired();
            entity.Property(x => x.Provider).HasMaxLength(16).IsRequired();
            entity.Property(x => x.Environment).HasMaxLength(24).IsRequired();
            entity.Property(x => x.Region).HasMaxLength(80).IsRequired();
            entity.Property(x => x.ConfigurationJson).HasColumnType("jsonb").IsRequired();
            entity.Property(x => x.PackageSha256).HasMaxLength(64).IsRequired();
            entity.Property(x => x.Status).HasMaxLength(16).IsRequired();
            entity.Property(x => x.CreatedBySubjectId).HasMaxLength(200).IsRequired();
            entity.HasIndex(x => new { x.TenantId, x.Name, x.Status }).IsUnique();
            entity.HasIndex(x => x.ProjectId);
            entity.HasOne<PlatformTenant>().WithMany().HasForeignKey(x => x.TenantId)
                .OnDelete(DeleteBehavior.Restrict).HasConstraintName("FK_iac_workspaces_tenants_TenantId");
            entity.HasOne<PlatformProject>().WithMany().HasForeignKey(x => x.ProjectId)
                .OnDelete(DeleteBehavior.Restrict).HasConstraintName("FK_iac_workspaces_projects_ProjectId");
        });

        modelBuilder.Entity<DataOpsPipelineVersion>(entity =>
        {
            entity.ToTable("pipeline_versions", "platform_dataops", table =>
            {
                table.HasCheckConstraint("CK_dataops_pipeline_versions_Provider", "\"Provider\" IN ('azure', 'aws', 'gcp')");
                table.HasCheckConstraint("CK_dataops_pipeline_versions_PipelineType", "\"PipelineType\" IN ('batch')");
                table.HasCheckConstraint("CK_dataops_pipeline_versions_Version", "\"Version\" > 0");
                table.HasCheckConstraint("CK_dataops_pipeline_versions_ValidationStatus", "\"ValidationStatus\" IN ('validated')");
            });
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Slug).HasMaxLength(64).IsRequired();
            entity.Property(x => x.Name).HasMaxLength(120).IsRequired();
            entity.Property(x => x.Provider).HasMaxLength(16).IsRequired();
            entity.Property(x => x.PipelineType).HasMaxLength(24).IsRequired();
            entity.Property(x => x.DefinitionJson).HasColumnType("jsonb").IsRequired();
            entity.Property(x => x.DefinitionSha256).HasMaxLength(64).IsRequired();
            entity.Property(x => x.ValidationStatus).HasMaxLength(24).IsRequired();
            entity.Property(x => x.CreatedBySubjectId).HasMaxLength(200).IsRequired();
            entity.HasIndex(x => new { x.TenantId, x.ProjectId, x.Slug, x.Version }).IsUnique();
            entity.HasIndex(x => new { x.ProjectId, x.Slug, x.Version });
            entity.HasOne<PlatformTenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict).HasConstraintName("FK_dataops_pipeline_versions_tenants_TenantId");
            entity.HasOne<PlatformProject>().WithMany().HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Restrict).HasConstraintName("FK_dataops_pipeline_versions_projects_ProjectId");
        });

        modelBuilder.Entity<DataOpsDeploymentTarget>(entity =>
        {
            entity.ToTable("deployment_targets", "platform_dataops", table =>
            {
                table.HasCheckConstraint("CK_dataops_deployment_targets_Provider", "\"Provider\" IN ('azure', 'aws', 'gcp')");
                table.HasCheckConstraint("CK_dataops_deployment_targets_CiProvider", "\"CiProvider\" IN ('github-actions', 'azure-devops')");
                table.HasCheckConstraint("CK_dataops_deployment_targets_StateBackend", "\"StateBackend\" IN ('s3', 'azure-blob', 'gcs')");
                table.HasCheckConstraint("CK_dataops_deployment_targets_Status", "\"Status\" IN ('active', 'disabled')");
            });
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Name).HasMaxLength(120).IsRequired();
            entity.Property(x => x.Provider).HasMaxLength(16).IsRequired();
            entity.Property(x => x.CiProvider).HasMaxLength(24).IsRequired();
            entity.Property(x => x.OidcIssuer).HasMaxLength(500).IsRequired();
            entity.Property(x => x.OidcSubject).HasMaxLength(500).IsRequired();
            entity.Property(x => x.OidcAudience).HasMaxLength(500).IsRequired();
            entity.Property(x => x.StateBackend).HasMaxLength(24).IsRequired();
            entity.Property(x => x.StateKey).HasMaxLength(500).IsRequired();
            entity.Property(x => x.Status).HasMaxLength(16).IsRequired();
            entity.HasIndex(x => new { x.TenantId, x.ProjectId, x.EnvironmentId, x.Name }).IsUnique();
            entity.HasIndex(x => new { x.ProjectId, x.EnvironmentId });
            entity.HasOne<PlatformTenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<PlatformProject>().WithMany().HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<PlatformEnvironment>().WithMany().HasForeignKey(x => x.EnvironmentId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<DataOpsPipelineRun>(entity =>
        {
            entity.ToTable("pipeline_runs", "platform_dataops", table =>
            {
                table.HasCheckConstraint("CK_dataops_pipeline_runs_Status", "\"Status\" IN ('queued', 'running', 'succeeded', 'failed', 'cancel_requested', 'cancelled')");
                table.HasCheckConstraint("CK_dataops_pipeline_runs_Attempts", "\"Attempts\" >= 0");
            });
            entity.HasKey(x => x.Id);
            entity.Property(x => x.IdempotencyKey).HasMaxLength(128).IsRequired();
            entity.Property(x => x.Status).HasMaxLength(24).IsRequired();
            entity.Property(x => x.QualityResultsJson).HasColumnType("jsonb").IsRequired();
            entity.Property(x => x.ResultJson).HasColumnType("jsonb");
            entity.Property(x => x.Error).HasMaxLength(1000);
            entity.Property(x => x.CreatedBySubjectId).HasMaxLength(200).IsRequired();
            entity.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique();
            entity.HasIndex(x => new { x.Status, x.NextAttemptAtUtc, x.CreatedAtUtc });
            entity.HasIndex(x => new { x.PipelineVersionId, x.CreatedAtUtc });
            entity.HasOne<PlatformTenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<PlatformProject>().WithMany().HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<DataOpsPipelineVersion>().WithMany().HasForeignKey(x => x.PipelineVersionId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<PlatformEnvironment>().WithMany().HasForeignKey(x => x.EnvironmentId).OnDelete(DeleteBehavior.Restrict);
        });


        modelBuilder.Entity<MLOpsModelVersion>(entity =>
        {
            entity.ToTable("model_versions", "platform_mlops", table =>
                table.HasCheckConstraint("CK_mlops_model_versions_Version", "\"Version\" > 0"));
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Slug).HasMaxLength(64).IsRequired();
            entity.Property(x => x.Name).HasMaxLength(120).IsRequired();
            entity.Property(x => x.Framework).HasMaxLength(24).IsRequired();
            entity.Property(x => x.Task).HasMaxLength(32).IsRequired();
            entity.Property(x => x.ModelFormat).HasMaxLength(32).IsRequired();
            entity.Property(x => x.ArtifactSha256).HasMaxLength(64).IsRequired();
            entity.Property(x => x.MetadataJson).HasColumnType("jsonb").IsRequired();
            entity.Property(x => x.CreatedBySubjectId).HasMaxLength(200).IsRequired();
            entity.HasIndex(x => new { x.TenantId, x.ProjectId, x.Slug, x.Version }).IsUnique();
            entity.HasIndex(x => new { x.ProjectId, x.Slug, x.Version });
            entity.HasOne<PlatformTenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<PlatformProject>().WithMany().HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<PlatformArtifact>().WithMany().HasForeignKey(x => x.ArtifactId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<MLOpsEvaluation>(entity =>
        {
            entity.ToTable("evaluations", "platform_mlops", table =>
                table.HasCheckConstraint("CK_mlops_evaluations_Status", "\"Status\" IN ('recorded')"));
            entity.HasKey(x => x.Id);
            entity.Property(x => x.DatasetFingerprint).HasMaxLength(64).IsRequired();
            entity.Property(x => x.Evaluator).HasMaxLength(120).IsRequired();
            entity.Property(x => x.MetricsJson).HasColumnType("jsonb").IsRequired();
            entity.Property(x => x.Status).HasMaxLength(16).IsRequired();
            entity.Property(x => x.CreatedBySubjectId).HasMaxLength(200).IsRequired();
            entity.HasIndex(x => new { x.TenantId, x.ModelVersionId, x.CreatedAtUtc });
            entity.HasOne<PlatformTenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<PlatformProject>().WithMany().HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<MLOpsModelVersion>().WithMany().HasForeignKey(x => x.ModelVersionId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<PlatformArtifact>().WithMany().HasForeignKey(x => x.ReportArtifactId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<MLOpsPromotion>(entity =>
        {
            entity.ToTable("promotions", "platform_mlops", table =>
            {
                table.HasCheckConstraint("CK_mlops_promotions_Stage", "\"Stage\" IN ('development', 'test', 'staging', 'production')");
                table.HasCheckConstraint("CK_mlops_promotions_Status", "\"Status\" IN ('promoted')");
            });
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Stage).HasMaxLength(24).IsRequired();
            entity.Property(x => x.Status).HasMaxLength(16).IsRequired();
            entity.Property(x => x.CreatedBySubjectId).HasMaxLength(200).IsRequired();
            entity.HasIndex(x => new { x.TenantId, x.ModelVersionId, x.CreatedAtUtc });
            entity.HasIndex(x => new { x.ProjectId, x.EnvironmentId, x.CreatedAtUtc });
            entity.HasOne<PlatformTenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<PlatformProject>().WithMany().HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<MLOpsModelVersion>().WithMany().HasForeignKey(x => x.ModelVersionId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<PlatformEnvironment>().WithMany().HasForeignKey(x => x.EnvironmentId).OnDelete(DeleteBehavior.Restrict);
        });


        modelBuilder.Entity<MLOpsModelVersion>(entity =>
        {
            entity.ToTable("model_versions", "platform_mlops", table => table.HasCheckConstraint("CK_mlops_model_versions_Version", "\"Version\" > 0"));
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Slug).HasMaxLength(64).IsRequired();
            entity.Property(x => x.Name).HasMaxLength(120).IsRequired();
            entity.Property(x => x.Framework).HasMaxLength(24).IsRequired();
            entity.Property(x => x.Task).HasMaxLength(32).IsRequired();
            entity.Property(x => x.ModelFormat).HasMaxLength(32).IsRequired();
            entity.Property(x => x.ArtifactSha256).HasMaxLength(64).IsRequired();
            entity.Property(x => x.MetadataJson).HasColumnType("jsonb").IsRequired();
            entity.Property(x => x.CreatedBySubjectId).HasMaxLength(200).IsRequired();
            entity.HasIndex(x => new { x.TenantId, x.ProjectId, x.Slug, x.Version }).IsUnique();
            entity.HasIndex(x => new { x.ProjectId, x.Slug, x.Version });
            entity.HasOne<PlatformTenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<PlatformProject>().WithMany().HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<PlatformArtifact>().WithMany().HasForeignKey(x => x.ArtifactId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<MLOpsEvaluation>(entity =>
        {
            entity.ToTable("evaluations", "platform_mlops", table => table.HasCheckConstraint("CK_mlops_evaluations_Status", "\"Status\" IN ('recorded')"));
            entity.HasKey(x => x.Id);
            entity.Property(x => x.DatasetFingerprint).HasMaxLength(64).IsRequired();
            entity.Property(x => x.Evaluator).HasMaxLength(120).IsRequired();
            entity.Property(x => x.MetricsJson).HasColumnType("jsonb").IsRequired();
            entity.Property(x => x.Status).HasMaxLength(16).IsRequired();
            entity.Property(x => x.CreatedBySubjectId).HasMaxLength(200).IsRequired();
            entity.HasIndex(x => new { x.TenantId, x.ModelVersionId, x.CreatedAtUtc });
            entity.HasOne<PlatformTenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<PlatformProject>().WithMany().HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<MLOpsModelVersion>().WithMany().HasForeignKey(x => x.ModelVersionId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<PlatformArtifact>().WithMany().HasForeignKey(x => x.ReportArtifactId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<MLOpsPromotion>(entity =>
        {
            entity.ToTable("promotions", "platform_mlops", table =>
            {
                table.HasCheckConstraint("CK_mlops_promotions_Stage", "\"Stage\" IN ('development', 'test', 'staging', 'production')");
                table.HasCheckConstraint("CK_mlops_promotions_Status", "\"Status\" IN ('promoted')");
            });
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Stage).HasMaxLength(24).IsRequired();
            entity.Property(x => x.Status).HasMaxLength(16).IsRequired();
            entity.Property(x => x.CreatedBySubjectId).HasMaxLength(200).IsRequired();
            entity.HasIndex(x => new { x.TenantId, x.ModelVersionId, x.CreatedAtUtc });
            entity.HasIndex(x => new { x.ProjectId, x.EnvironmentId, x.CreatedAtUtc });
            entity.HasOne<PlatformTenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<PlatformProject>().WithMany().HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<MLOpsModelVersion>().WithMany().HasForeignKey(x => x.ModelVersionId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<PlatformEnvironment>().WithMany().HasForeignKey(x => x.EnvironmentId).OnDelete(DeleteBehavior.Restrict);
        });

        base.OnModelCreating(modelBuilder);
    }
}
