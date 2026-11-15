using EngineeringProducts.Api.Catalogue.Domain;
using EngineeringProducts.Api.Data;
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
using EngineeringProducts.Api.Marketplace.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

#nullable disable

namespace EngineeringProducts.Api.Migrations;

[DbContext(typeof(PlatformDbContext))]
public sealed class PlatformDbContextModelSnapshot : ModelSnapshot
{
    protected override void BuildModel(ModelBuilder modelBuilder)
    {
        modelBuilder
            .HasAnnotation("ProductVersion", "10.0.13")
            .HasAnnotation("Relational:MaxIdentifierLength", 63)
            .HasAnnotation("Relational:DefaultSchema", "product_registry");

        modelBuilder.Entity<ProductRecord>(entity =>
        {
            entity.ToTable("products", "product_registry", table =>
                table.HasCheckConstraint("CK_products_LifecycleStatus", "\"LifecycleStatus\" IN ('draft', 'published')"));
            entity.Property(x => x.Id).ValueGeneratedOnAdd().HasColumnType("uuid");
            entity.Property(x => x.Slug).IsRequired().HasMaxLength(120).HasColumnType("character varying(120)");
            entity.Property(x => x.Name).IsRequired().HasMaxLength(160).HasColumnType("character varying(160)");
            entity.Property(x => x.Description).IsRequired().HasMaxLength(4000).HasColumnType("character varying(4000)");
            entity.Property(x => x.OwnerSubjectId).HasMaxLength(200).HasColumnType("character varying(200)");
            entity.Property(x => x.LifecycleStatus).IsRequired().HasMaxLength(24).HasDefaultValue("published").HasColumnType("character varying(24)");
            entity.Property(x => x.CreatedAtUtc).HasColumnType("timestamp with time zone");
            entity.Property(x => x.UpdatedAtUtc).HasColumnType("timestamp with time zone");
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => x.Slug).IsUnique();
            entity.HasIndex(x => x.OwnerSubjectId);
        });

        modelBuilder.Entity<ProductRelease>(entity =>
        {
            entity.ToTable("product_releases", "product_registry", table =>
            {
                table.HasCheckConstraint("CK_product_releases_Status", "\"Status\" IN ('quarantined', 'validated', 'rejected', 'published', 'revoked')");
                table.HasCheckConstraint("CK_product_releases_ArtifactBytes", "\"ArtifactBytes\" >= 0");
            });
            entity.Property(x => x.Id).ValueGeneratedOnAdd().HasColumnType("uuid");
            entity.Property(x => x.ProductId).HasColumnType("uuid");
            entity.Property(x => x.Version).IsRequired().HasMaxLength(80).HasColumnType("character varying(80)");
            entity.Property(x => x.ManifestJson).IsRequired().HasColumnType("jsonb");
            entity.Property(x => x.ArtifactSha256).IsRequired().HasMaxLength(64).HasColumnType("character varying(64)");
            entity.Property(x => x.Status).IsRequired().HasMaxLength(24).HasColumnType("character varying(24)");
            entity.Property(x => x.ArtifactStorageKey).HasMaxLength(240).HasColumnType("character varying(240)");
            entity.Property(x => x.ValidationEvidenceJson).IsRequired().HasDefaultValueSql("'[]'::jsonb").HasColumnType("jsonb");
            entity.Property(x => x.ArtifactBytes).HasColumnType("bigint");
            entity.Property(x => x.PublishedBySubjectId).HasMaxLength(200).HasColumnType("character varying(200)");
            entity.Property(x => x.CreatedAtUtc).HasColumnType("timestamp with time zone");
            entity.Property(x => x.PublishedAtUtc).HasColumnType("timestamp with time zone");
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.ProductId, x.Version }).IsUnique();
            entity.HasOne(x => x.Product)
                .WithMany()
                .HasForeignKey(x => x.ProductId)
                .OnDelete(DeleteBehavior.Restrict)
                .IsRequired();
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
            entity.Property(x => x.Id).ValueGeneratedOnAdd().HasColumnType("uuid");
            entity.Property(x => x.ProductId).HasColumnType("uuid");
            entity.Property(x => x.Category).IsRequired().HasMaxLength(120).HasColumnType("character varying(120)");
            entity.Property(x => x.Summary).IsRequired().HasMaxLength(1000).HasColumnType("character varying(1000)");
            entity.Property(x => x.IsPublished).HasColumnType("boolean");
            entity.Property(x => x.SortOrder).HasColumnType("integer");
            entity.Property(x => x.ListingType).IsRequired().HasMaxLength(24).HasDefaultValue("official").HasColumnType("character varying(24)");
            entity.Property(x => x.SubmissionStatus).IsRequired().HasMaxLength(24).HasDefaultValue("approved").HasColumnType("character varying(24)");
            entity.Property(x => x.VendorSubjectId).HasMaxLength(200).HasColumnType("character varying(200)");
            entity.Property(x => x.TagsJson).IsRequired().HasDefaultValueSql("'[]'::jsonb").HasColumnType("jsonb");
            entity.Property(x => x.ScreenshotsJson).IsRequired().HasDefaultValueSql("'[]'::jsonb").HasColumnType("jsonb");
            entity.Property(x => x.DocumentationUrlsJson).IsRequired().HasDefaultValueSql("'[]'::jsonb").HasColumnType("jsonb");
            entity.Property(x => x.SupportedPlatformsJson).IsRequired().HasDefaultValueSql("'[]'::jsonb").HasColumnType("jsonb");
            entity.Property(x => x.DependenciesJson).IsRequired().HasDefaultValueSql("'[]'::jsonb").HasColumnType("jsonb");
            entity.Property(x => x.SellerRightsConfirmed).IsRequired().HasColumnType("boolean");
            entity.Property(x => x.ContentSafetyConfirmed).IsRequired().HasColumnType("boolean");
            entity.Property(x => x.PrerequisitesJson).IsRequired().HasDefaultValueSql("'[]'::jsonb").HasColumnType("jsonb");
            entity.Property(x => x.CompatibilityJson).IsRequired().HasDefaultValueSql("'[]'::jsonb").HasColumnType("jsonb");
            entity.Property(x => x.EvidenceUrlsJson).IsRequired().HasDefaultValueSql("'[]'::jsonb").HasColumnType("jsonb");
            entity.Property(x => x.RequiredPermissionsJson).IsRequired().HasDefaultValueSql("'[]'::jsonb").HasColumnType("jsonb");
            entity.Property(x => x.ThirdPartyDependenciesJson).IsRequired().HasDefaultValueSql("'[]'::jsonb").HasColumnType("jsonb");
            entity.Property(x => x.DeliverablesJson).IsRequired().HasDefaultValueSql("'[]'::jsonb").HasColumnType("jsonb");
            entity.Property(x => x.ExclusionsJson).IsRequired().HasDefaultValueSql("'[]'::jsonb").HasColumnType("jsonb");
            entity.Property(x => x.SupportPolicy).IsRequired().HasMaxLength(2000).HasDefaultValue("").HasColumnType("character varying(2000)");
            entity.Property(x => x.TestScope).IsRequired().HasMaxLength(2000).HasDefaultValue("").HasColumnType("character varying(2000)");
            entity.Property(x => x.RequiredCosts).IsRequired().HasMaxLength(2000).HasDefaultValue("").HasColumnType("character varying(2000)");
            entity.Property(x => x.RollbackSteps).IsRequired().HasMaxLength(4000).HasDefaultValue("").HasColumnType("character varying(4000)");
            entity.Property(x => x.RiskClassification).IsRequired().HasMaxLength(32).HasDefaultValue("").HasColumnType("character varying(32)");
            entity.Property(x => x.PricingModel).IsRequired().HasMaxLength(24).HasDefaultValue("free").HasColumnType("character varying(24)");
            entity.Property(x => x.PriceAmount).HasPrecision(12, 2).HasColumnType("numeric(12,2)");
            entity.Property(x => x.Currency).IsRequired().HasMaxLength(3).HasDefaultValue("USD").HasColumnType("character varying(3)");
            entity.Property(x => x.LicenseName).IsRequired().HasMaxLength(120).HasDefaultValue("Not specified").HasColumnType("character varying(120)");
            entity.Property(x => x.LicenseTermsUrl).HasMaxLength(2000).HasColumnType("character varying(2000)");
            entity.Property(x => x.ReleaseNotes).IsRequired().HasMaxLength(4000).HasDefaultValue("").HasColumnType("character varying(4000)");
            entity.Property(x => x.CreatedAtUtc).HasColumnType("timestamp with time zone");
            entity.Property(x => x.UpdatedAtUtc).HasColumnType("timestamp with time zone");
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => x.ProductId).IsUnique();
            entity.HasIndex(x => new { x.IsPublished, x.Category, x.SortOrder });
            entity.HasIndex(x => new { x.ListingType, x.SubmissionStatus, x.VendorSubjectId });
        });

        modelBuilder.Entity<VendorProfile>(entity =>
        {
            entity.ToTable("vendor_profiles", "catalogue");
            entity.Property(x => x.Id).ValueGeneratedOnAdd().HasColumnType("uuid");
            entity.Property(x => x.TenantId).HasColumnType("uuid");
            entity.Property(x => x.VendorSubjectId).IsRequired().HasMaxLength(200).HasColumnType("character varying(200)");
            entity.Property(x => x.Slug).IsRequired().HasMaxLength(140).HasColumnType("character varying(140)");
            entity.Property(x => x.BusinessName).IsRequired().HasMaxLength(160).HasColumnType("character varying(160)");
            entity.Property(x => x.Website).HasMaxLength(2000).HasColumnType("character varying(2000)");
            entity.Property(x => x.Description).IsRequired().HasMaxLength(2000).HasColumnType("character varying(2000)");
            entity.Property(x => x.IsPublic).IsRequired().HasDefaultValue(false).HasColumnType("boolean");
            entity.Property(x => x.CreatedAtUtc).HasColumnType("timestamp with time zone");
            entity.Property(x => x.UpdatedAtUtc).HasColumnType("timestamp with time zone");
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => x.VendorSubjectId).IsUnique();
            entity.HasIndex(x => x.Slug).IsUnique();
            entity.HasIndex(x => new { x.IsPublic, x.Slug });
        });

        modelBuilder.Entity<PlatformTenant>(entity =>
        {
            entity.ToTable("tenants", "platform_identity");
            entity.Property(x => x.Id).ValueGeneratedOnAdd().HasColumnType("uuid");
            entity.Property(x => x.Name).IsRequired().HasMaxLength(120).HasColumnType("character varying(120)");
            entity.Property(x => x.Slug).IsRequired().HasMaxLength(80).HasColumnType("character varying(80)");
            entity.Property(x => x.CreatedAtUtc).HasColumnType("timestamp with time zone");
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => x.Slug).IsUnique();
        });

        modelBuilder.Entity<PlatformUser>(entity =>
        {
            entity.ToTable("users", "platform_identity");
            entity.Property(x => x.Id).ValueGeneratedOnAdd().HasColumnType("uuid");
            entity.Property(x => x.TenantId).HasColumnType("uuid");
            entity.Property(x => x.Email).IsRequired().HasMaxLength(254).HasColumnType("character varying(254)");
            entity.Property(x => x.NormalizedEmail).IsRequired().HasMaxLength(254).HasColumnType("character varying(254)");
            entity.Property(x => x.DisplayName).IsRequired().HasMaxLength(120).HasColumnType("character varying(120)");
            entity.Property(x => x.PasswordHash).IsRequired().HasMaxLength(512).HasColumnType("character varying(512)");
            entity.Property(x => x.TenantRole).IsRequired().HasMaxLength(32).HasColumnType("character varying(32)");
            entity.Property(x => x.IsSuspended).IsRequired().HasDefaultValue(false).HasColumnType("boolean");
            entity.Property(x => x.IsVendor).IsRequired().HasDefaultValue(false).HasColumnType("boolean");
            entity.Property(x => x.IsVendorSuspended).IsRequired().HasDefaultValue(false).HasColumnType("boolean");
            entity.Property(x => x.CreatedAtUtc).HasColumnType("timestamp with time zone");
            entity.Property(x => x.UpdatedAtUtc).HasColumnType("timestamp with time zone");
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => x.NormalizedEmail).IsUnique();
            entity.HasIndex(x => x.TenantId);
            entity.HasOne(x => x.Tenant).WithMany(x => x.Users).HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict).IsRequired();
        });

        modelBuilder.Entity<PlatformAuditEvent>(entity =>
        {
            entity.ToTable("audit_events", "platform_identity");
            entity.Property(x => x.Id).ValueGeneratedOnAdd().HasColumnType("uuid");
            entity.Property(x => x.TenantId).HasColumnType("uuid");
            entity.Property(x => x.ActorUserId).HasColumnType("uuid");
            entity.Property(x => x.Action).IsRequired().HasMaxLength(80).HasColumnType("character varying(80)");
            entity.Property(x => x.Target).IsRequired().HasMaxLength(160).HasColumnType("character varying(160)");
            entity.Property(x => x.Outcome).IsRequired().HasMaxLength(24).HasColumnType("character varying(24)");
            entity.Property(x => x.CreatedAtUtc).HasColumnType("timestamp with time zone");
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.ActorUserId, x.CreatedAtUtc });
            entity.HasIndex(x => new { x.TenantId, x.CreatedAtUtc });
        });

        modelBuilder.Entity<PlatformProject>(entity =>
        {
            entity.ToTable("projects", "platform_workspace");
            entity.Property(x => x.Id).ValueGeneratedOnAdd().HasColumnType("uuid");
            entity.Property(x => x.TenantId).HasColumnType("uuid");
            entity.Property(x => x.Slug).IsRequired().HasMaxLength(64).HasColumnType("character varying(64)");
            entity.Property(x => x.Name).IsRequired().HasMaxLength(120).HasColumnType("character varying(120)");
            entity.Property(x => x.Description).IsRequired().HasMaxLength(1000).HasColumnType("character varying(1000)");
            entity.Property(x => x.Status).IsRequired().HasMaxLength(16).HasColumnType("character varying(16)");
            entity.Property(x => x.CreatedAtUtc).HasColumnType("timestamp with time zone");
            entity.Property(x => x.UpdatedAtUtc).HasColumnType("timestamp with time zone");
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.TenantId, x.Slug }).IsUnique();
            entity.HasIndex(x => new { x.TenantId, x.Status, x.Name });
            entity.HasOne<PlatformTenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict).IsRequired();
        });

        modelBuilder.Entity<PlatformEnvironment>(entity =>
        {
            entity.ToTable("environments", "platform_workspace");
            entity.Property(x => x.Id).ValueGeneratedOnAdd().HasColumnType("uuid");
            entity.Property(x => x.ProjectId).HasColumnType("uuid");
            entity.Property(x => x.Slug).IsRequired().HasMaxLength(64).HasColumnType("character varying(64)");
            entity.Property(x => x.Name).IsRequired().HasMaxLength(80).HasColumnType("character varying(80)");
            entity.Property(x => x.Tier).IsRequired().HasMaxLength(20).HasColumnType("character varying(20)");
            entity.Property(x => x.Status).IsRequired().HasMaxLength(16).HasColumnType("character varying(16)");
            entity.Property(x => x.CreatedAtUtc).HasColumnType("timestamp with time zone");
            entity.Property(x => x.UpdatedAtUtc).HasColumnType("timestamp with time zone");
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.ProjectId, x.Slug }).IsUnique();
            entity.HasIndex(x => new { x.ProjectId, x.Status, x.Tier });
            entity.HasOne<PlatformProject>().WithMany().HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Restrict).IsRequired();
        });

        modelBuilder.Entity<PlatformSecret>(entity =>
        {
            entity.ToTable("secrets", "platform_secrets");
            entity.Property(x => x.Id).ValueGeneratedOnAdd().HasColumnType("uuid");
            entity.Property(x => x.TenantId).HasColumnType("uuid");
            entity.Property(x => x.Name).IsRequired().HasMaxLength(120).HasColumnType("character varying(120)");
            entity.Property(x => x.Ciphertext).IsRequired().HasColumnType("text");
            entity.Property(x => x.Nonce).IsRequired().HasMaxLength(32).HasColumnType("character varying(32)");
            entity.Property(x => x.AuthenticationTag).IsRequired().HasMaxLength(32).HasColumnType("character varying(32)");
            entity.Property(x => x.KeyVersion).HasColumnType("integer");
            entity.Property(x => x.CreatedAtUtc).HasColumnType("timestamp with time zone");
            entity.Property(x => x.UpdatedAtUtc).HasColumnType("timestamp with time zone");
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.TenantId, x.Name }).IsUnique();
            entity.HasOne<PlatformTenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict).IsRequired();
        });

        modelBuilder.Entity<PlatformIntegration>(entity =>
        {
            entity.ToTable("integrations", "platform_integrations", table =>
                table.HasCheckConstraint("CK_integrations_Status", "\"Status\" IN ('configured', 'disabled')"));
            entity.Property(x => x.Id).ValueGeneratedOnAdd().HasColumnType("uuid");
            entity.Property(x => x.TenantId).HasColumnType("uuid");
            entity.Property(x => x.CredentialSecretId).HasColumnType("uuid");
            entity.Property(x => x.Name).IsRequired().HasMaxLength(120).HasColumnType("character varying(120)");
            entity.Property(x => x.Provider).IsRequired().HasMaxLength(40).HasColumnType("character varying(40)");
            entity.Property(x => x.ConfigurationJson).IsRequired().HasColumnType("jsonb");
            entity.Property(x => x.Status).IsRequired().HasMaxLength(24).HasColumnType("character varying(24)");
            entity.Property(x => x.CreatedAtUtc).HasColumnType("timestamp with time zone");
            entity.Property(x => x.UpdatedAtUtc).HasColumnType("timestamp with time zone");
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.TenantId, x.Provider, x.Name }).IsUnique();
            entity.HasIndex(x => x.CredentialSecretId);
            entity.HasOne<PlatformTenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict).IsRequired();
            entity.HasOne<PlatformSecret>().WithMany().HasForeignKey(x => x.CredentialSecretId).OnDelete(DeleteBehavior.Restrict).IsRequired();
        });

        modelBuilder.Entity<PlatformWorkflowDefinition>(entity =>
        {
            entity.ToTable("workflow_definitions", "platform_workflows");
            entity.Property(x => x.Id).ValueGeneratedOnAdd().HasColumnType("uuid");
            entity.Property(x => x.TenantId).HasColumnType("uuid");
            entity.Property(x => x.Name).IsRequired().HasMaxLength(120).HasColumnType("character varying(120)");
            entity.Property(x => x.Version).HasColumnType("integer");
            entity.Property(x => x.DefinitionJson).IsRequired().HasColumnType("jsonb");
            entity.Property(x => x.CreatedBySubjectId).IsRequired().HasMaxLength(200).HasColumnType("character varying(200)");
            entity.Property(x => x.CreatedAtUtc).HasColumnType("timestamp with time zone");
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.TenantId, x.Name, x.Version }).IsUnique();
            entity.HasOne<PlatformTenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict).HasConstraintName("FK_workflow_definitions_tenants_TenantId").IsRequired();
        });

        modelBuilder.Entity<PlatformJob>(entity =>
        {
            entity.ToTable("jobs", "platform_jobs", table =>
            {
                table.HasCheckConstraint("CK_jobs_Status", "\"Status\" IN ('pending', 'running', 'completed', 'failed')");
                table.HasCheckConstraint("CK_jobs_Attempts", "\"Attempts\" >= 0");
            });
            entity.Property(x => x.Id).ValueGeneratedOnAdd().HasColumnType("uuid");
            entity.Property(x => x.TenantId).HasColumnType("uuid");
            entity.Property(x => x.WorkflowDefinitionId).HasColumnType("uuid");
            entity.Property(x => x.Status).IsRequired().HasMaxLength(20).HasColumnType("character varying(20)");
            entity.Property(x => x.InputJson).IsRequired().HasColumnType("jsonb");
            entity.Property(x => x.ResultJson).HasColumnType("jsonb");
            entity.Property(x => x.Error).HasMaxLength(1000).HasColumnType("character varying(1000)");
            entity.Property(x => x.Attempts).HasColumnType("integer");
            entity.Property(x => x.CreatedAtUtc).HasColumnType("timestamp with time zone");
            entity.Property(x => x.StartedAtUtc).HasColumnType("timestamp with time zone");
            entity.Property(x => x.CompletedAtUtc).HasColumnType("timestamp with time zone");
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.TenantId, x.Status, x.CreatedAtUtc });
            entity.HasIndex(x => x.WorkflowDefinitionId);
            entity.HasOne<PlatformTenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict).IsRequired();
            entity.HasOne<PlatformWorkflowDefinition>().WithMany().HasForeignKey(x => x.WorkflowDefinitionId).OnDelete(DeleteBehavior.Restrict).IsRequired();
        });

        modelBuilder.Entity<PlatformApprovalRequest>(entity =>
        {
            entity.ToTable("approval_requests", "platform_approvals", table =>
                table.HasCheckConstraint("CK_approval_requests_Status", "\"Status\" IN ('pending', 'approved', 'rejected', 'changes-requested')"));
            entity.Property(x => x.Id).ValueGeneratedOnAdd().HasColumnType("uuid");
            entity.Property(x => x.TenantId).HasColumnType("uuid");
            entity.Property(x => x.RequestedBySubjectId).IsRequired().HasMaxLength(200).HasColumnType("character varying(200)");
            entity.Property(x => x.RequiredRole).IsRequired().HasMaxLength(80).HasColumnType("character varying(80)");
            entity.Property(x => x.Action).IsRequired().HasMaxLength(80).HasColumnType("character varying(80)");
            entity.Property(x => x.Resource).IsRequired().HasMaxLength(240).HasColumnType("character varying(240)");
            entity.Property(x => x.Reason).IsRequired().HasMaxLength(1000).HasColumnType("character varying(1000)");
            entity.Property(x => x.Status).IsRequired().HasMaxLength(20).HasColumnType("character varying(20)");
            entity.Property(x => x.DecidedBySubjectId).HasMaxLength(200).HasColumnType("character varying(200)");
            entity.Property(x => x.DecisionReason).HasMaxLength(1000).HasColumnType("character varying(1000)");
            entity.Property(x => x.CreatedAtUtc).HasColumnType("timestamp with time zone");
            entity.Property(x => x.DecidedAtUtc).HasColumnType("timestamp with time zone");
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.TenantId, x.Status, x.CreatedAtUtc });
            entity.HasOne<PlatformTenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict).IsRequired();
        });

        modelBuilder.Entity<PlatformNotification>(entity =>
        {
            entity.ToTable("notifications", "platform_notifications");
            entity.Property(x => x.Id).ValueGeneratedOnAdd().HasColumnType("uuid");
            entity.Property(x => x.TenantId).HasColumnType("uuid");
            entity.Property(x => x.RecipientSubjectId).IsRequired().HasMaxLength(200).HasColumnType("character varying(200)");
            entity.Property(x => x.Title).IsRequired().HasMaxLength(120).HasColumnType("character varying(120)");
            entity.Property(x => x.Message).IsRequired().HasMaxLength(2000).HasColumnType("character varying(2000)");
            entity.Property(x => x.IsRead).HasColumnType("boolean");
            entity.Property(x => x.CreatedAtUtc).HasColumnType("timestamp with time zone");
            entity.Property(x => x.ReadAtUtc).HasColumnType("timestamp with time zone");
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.TenantId, x.RecipientSubjectId, x.CreatedAtUtc });
            entity.HasIndex(x => new { x.TenantId, x.RecipientSubjectId, x.IsRead });
            entity.HasOne<PlatformTenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict).IsRequired();
        });

        modelBuilder.Entity<PlatformArtifact>(entity =>
        {
            entity.ToTable("artifacts", "platform_artifacts", table =>
                table.HasCheckConstraint("CK_artifacts_ByteLength", "\"ByteLength\" >= 0"));
            entity.Property(x => x.Id).ValueGeneratedOnAdd().HasColumnType("uuid");
            entity.Property(x => x.TenantId).HasColumnType("uuid");
            entity.Property(x => x.Name).IsRequired().HasMaxLength(160).HasColumnType("character varying(160)");
            entity.Property(x => x.Version).IsRequired().HasMaxLength(80).HasColumnType("character varying(80)");
            entity.Property(x => x.ContentType).IsRequired().HasMaxLength(200).HasColumnType("character varying(200)");
            entity.Property(x => x.Sha256).IsRequired().HasMaxLength(64).HasColumnType("character varying(64)");
            entity.Property(x => x.ByteLength).HasColumnType("bigint");
            entity.Property(x => x.StorageKey).IsRequired().HasMaxLength(200).HasColumnType("character varying(200)");
            entity.Property(x => x.CreatedBySubjectId).IsRequired().HasMaxLength(200).HasColumnType("character varying(200)");
            entity.Property(x => x.CreatedAtUtc).HasColumnType("timestamp with time zone");
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.TenantId, x.Name, x.Version }).IsUnique();
            entity.HasOne<PlatformTenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict).IsRequired();
        });
        modelBuilder.Entity<PlatformKubernetesCluster>(entity =>
        {
            entity.ToTable("clusters", "platform_kubernetes", table =>
                table.HasCheckConstraint("CK_kubernetes_clusters_Status",
                    "\"Status\" IN ('configured', 'connected', 'connection-failed', 'disabled')"));
            entity.Property(x => x.Id).ValueGeneratedOnAdd().HasColumnType("uuid");
            entity.Property(x => x.TenantId).HasColumnType("uuid");
            entity.Property(x => x.CredentialSecretId).HasColumnType("uuid");
            entity.Property(x => x.ProjectId).HasColumnType("uuid");
            entity.Property(x => x.Name).IsRequired().HasMaxLength(120).HasColumnType("character varying(120)");
            entity.Property(x => x.Endpoint).IsRequired().HasMaxLength(500).HasColumnType("character varying(500)");
            entity.Property(x => x.Status).IsRequired().HasMaxLength(24).HasColumnType("character varying(24)");
            entity.Property(x => x.KubernetesVersion).HasMaxLength(80).HasColumnType("character varying(80)");
            entity.Property(x => x.LastConnectedAtUtc).HasColumnType("timestamp with time zone");
            entity.Property(x => x.CreatedAtUtc).HasColumnType("timestamp with time zone");
            entity.Property(x => x.UpdatedAtUtc).HasColumnType("timestamp with time zone");
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.TenantId, x.Name }).IsUnique();
            entity.HasIndex(x => x.CredentialSecretId);
            entity.HasIndex(x => x.ProjectId);
            entity.HasOne<PlatformTenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict).IsRequired();
            entity.HasOne<PlatformSecret>().WithMany().HasForeignKey(x => x.CredentialSecretId).OnDelete(DeleteBehavior.Restrict).IsRequired();
            entity.HasOne<PlatformProject>().WithMany().HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<PlatformKubernetesInventorySnapshot>(entity =>
        {
            entity.ToTable("inventory_snapshots", "platform_kubernetes");
            entity.Property(x => x.Id).ValueGeneratedOnAdd().HasColumnType("uuid");
            entity.Property(x => x.TenantId).HasColumnType("uuid");
            entity.Property(x => x.ClusterId).HasColumnType("uuid");
            entity.Property(x => x.InventoryJson).IsRequired().HasColumnType("jsonb");
            entity.Property(x => x.NamespaceCount).HasColumnType("integer");
            entity.Property(x => x.NodeCount).HasColumnType("integer");
            entity.Property(x => x.PodCount).HasColumnType("integer");
            entity.Property(x => x.DeploymentCount).HasColumnType("integer");
            entity.Property(x => x.CapturedAtUtc).HasColumnType("timestamp with time zone");
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.TenantId, x.ClusterId, x.CapturedAtUtc });
            entity.HasIndex(x => x.ClusterId);
            entity.HasOne<PlatformTenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict).IsRequired();
            entity.HasOne<PlatformKubernetesCluster>().WithMany().HasForeignKey(x => x.ClusterId).OnDelete(DeleteBehavior.Restrict).IsRequired();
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
            entity.Property(x => x.Id).ValueGeneratedOnAdd().HasColumnType("uuid");
            entity.Property(x => x.TenantId).HasColumnType("uuid");
            entity.Property(x => x.ProjectId).HasColumnType("uuid");
            entity.Property(x => x.Slug).IsRequired().HasMaxLength(64).HasColumnType("character varying(64)");
            entity.Property(x => x.Name).IsRequired().HasMaxLength(120).HasColumnType("character varying(120)");
            entity.Property(x => x.Version).HasColumnType("integer");
            entity.Property(x => x.Provider).IsRequired().HasMaxLength(16).HasColumnType("character varying(16)");
            entity.Property(x => x.PipelineType).IsRequired().HasMaxLength(24).HasColumnType("character varying(24)");
            entity.Property(x => x.DefinitionJson).IsRequired().HasColumnType("jsonb");
            entity.Property(x => x.DefinitionSha256).IsRequired().HasMaxLength(64).HasColumnType("character varying(64)");
            entity.Property(x => x.ValidationStatus).IsRequired().HasMaxLength(24).HasColumnType("character varying(24)");
            entity.Property(x => x.CreatedBySubjectId).IsRequired().HasMaxLength(200).HasColumnType("character varying(200)");
            entity.Property(x => x.CreatedAtUtc).HasColumnType("timestamp with time zone");
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.TenantId, x.ProjectId, x.Slug, x.Version }).IsUnique();
            entity.HasIndex(x => new { x.ProjectId, x.Slug, x.Version });
            entity.HasOne<PlatformTenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict).HasConstraintName("FK_dataops_pipeline_versions_tenants_TenantId").IsRequired();
            entity.HasOne<PlatformProject>().WithMany().HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Restrict).HasConstraintName("FK_dataops_pipeline_versions_projects_ProjectId").IsRequired();
        });

        modelBuilder.Entity<InfrastructureExecutionJob>(entity =>
        {
            entity.ToTable("execution_jobs", "platform_iac", table =>
            {
                table.HasCheckConstraint("CK_iac_execution_jobs_Operation", "\"Operation\" IN ('validate')");
                table.HasCheckConstraint("CK_iac_execution_jobs_Status", "\"Status\" IN ('pending', 'running', 'succeeded', 'failed')");
                table.HasCheckConstraint("CK_iac_execution_jobs_Attempts", "\"Attempts\" >= 0");
            });
            entity.Property(x => x.Id).ValueGeneratedOnAdd().HasColumnType("uuid");
            entity.Property(x => x.TenantId).HasColumnType("uuid");
            entity.Property(x => x.WorkspaceId).HasColumnType("uuid");
            entity.Property(x => x.Operation).IsRequired().HasMaxLength(24).HasColumnType("character varying(24)");
            entity.Property(x => x.Status).IsRequired().HasMaxLength(20).HasColumnType("character varying(20)");
            entity.Property(x => x.InputJson).IsRequired().HasColumnType("jsonb");
            entity.Property(x => x.ResultJson).HasColumnType("jsonb");
            entity.Property(x => x.Error).HasMaxLength(1000).HasColumnType("character varying(1000)");
            entity.Property(x => x.Attempts).HasColumnType("integer");
            entity.Property(x => x.CreatedAtUtc).HasColumnType("timestamp with time zone");
            entity.Property(x => x.StartedAtUtc).HasColumnType("timestamp with time zone");
            entity.Property(x => x.CompletedAtUtc).HasColumnType("timestamp with time zone");
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.TenantId, x.CreatedAtUtc });
            entity.HasIndex(x => new { x.Status, x.CreatedAtUtc });
            entity.HasIndex(x => new { x.WorkspaceId, x.Operation }).IsUnique()
                .HasFilter("\"Status\" IN ('pending', 'running')");
            entity.HasIndex(x => x.WorkspaceId);
            entity.HasOne<PlatformTenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict).HasConstraintName("FK_iac_execution_jobs_tenants_TenantId").IsRequired();
            entity.HasOne<InfrastructureWorkspace>().WithMany().HasForeignKey(x => x.WorkspaceId).OnDelete(DeleteBehavior.Restrict).HasConstraintName("FK_iac_execution_jobs_workspaces_WorkspaceId").IsRequired();
        });

        modelBuilder.Entity<InfrastructureWorkspace>(entity =>
        {
            entity.ToTable("workspaces", "platform_iac", table =>
            {
                table.HasCheckConstraint("CK_iac_workspaces_Provider", "\"Provider\" IN ('azure', 'aws', 'gcp')");
                table.HasCheckConstraint("CK_iac_workspaces_Status", "\"Status\" IN ('active', 'archived')");
            });
            entity.Property(x => x.Id).ValueGeneratedOnAdd().HasColumnType("uuid");
            entity.Property(x => x.TenantId).HasColumnType("uuid");
            entity.Property(x => x.ProjectId).HasColumnType("uuid");
            entity.Property(x => x.Name).IsRequired().HasMaxLength(120).HasColumnType("character varying(120)");
            entity.Property(x => x.Provider).IsRequired().HasMaxLength(16).HasColumnType("character varying(16)");
            entity.Property(x => x.Environment).IsRequired().HasMaxLength(24).HasColumnType("character varying(24)");
            entity.Property(x => x.Region).IsRequired().HasMaxLength(80).HasColumnType("character varying(80)");
            entity.Property(x => x.ConfigurationJson).IsRequired().HasColumnType("jsonb");
            entity.Property(x => x.PackageSha256).IsRequired().HasMaxLength(64).HasColumnType("character varying(64)");
            entity.Property(x => x.Status).IsRequired().HasMaxLength(16).HasColumnType("character varying(16)");
            entity.Property(x => x.CreatedBySubjectId).IsRequired().HasMaxLength(200).HasColumnType("character varying(200)");
            entity.Property(x => x.CreatedAtUtc).HasColumnType("timestamp with time zone");
            entity.Property(x => x.UpdatedAtUtc).HasColumnType("timestamp with time zone");
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.TenantId, x.Name, x.Status }).IsUnique();
            entity.HasIndex(x => x.ProjectId);
            entity.HasOne<PlatformTenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict).HasConstraintName("FK_iac_workspaces_tenants_TenantId").IsRequired();
            entity.HasOne<PlatformProject>().WithMany().HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Restrict).HasConstraintName("FK_iac_workspaces_projects_ProjectId");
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

        modelBuilder.Entity<DataOpsPipelineRun>(entity =>
        {
            entity.ToTable("pipeline_runs", "platform_dataops", table =>
            {
                table.HasCheckConstraint("CK_dataops_pipeline_runs_Status", "\"Status\" IN ('queued', 'running', 'succeeded', 'failed', 'cancel_requested', 'cancelled')");
                table.HasCheckConstraint("CK_dataops_pipeline_runs_Attempts", "\"Attempts\" >= 0");
            });
            entity.Property(x => x.Id).ValueGeneratedOnAdd().HasColumnType("uuid");
            entity.Property(x => x.TenantId).HasColumnType("uuid");
            entity.Property(x => x.ProjectId).HasColumnType("uuid");
            entity.Property(x => x.PipelineVersionId).HasColumnType("uuid");
            entity.Property(x => x.EnvironmentId).HasColumnType("uuid");
            entity.Property(x => x.IdempotencyKey).IsRequired().HasMaxLength(128).HasColumnType("character varying(128)");
            entity.Property(x => x.Status).IsRequired().HasMaxLength(24).HasColumnType("character varying(24)");
            entity.Property(x => x.Attempts).HasColumnType("integer");
            entity.Property(x => x.RowsRead).HasColumnType("bigint");
            entity.Property(x => x.RowsWritten).HasColumnType("bigint");
            entity.Property(x => x.QualityResultsJson).IsRequired().HasColumnType("jsonb");
            entity.Property(x => x.ResultJson).HasColumnType("jsonb");
            entity.Property(x => x.Error).HasMaxLength(1000).HasColumnType("character varying(1000)");
            entity.Property(x => x.CreatedBySubjectId).IsRequired().HasMaxLength(200).HasColumnType("character varying(200)");
            entity.Property(x => x.CreatedAtUtc).HasColumnType("timestamp with time zone");
            entity.Property(x => x.StartedAtUtc).HasColumnType("timestamp with time zone");
            entity.Property(x => x.CompletedAtUtc).HasColumnType("timestamp with time zone");
            entity.Property(x => x.NextAttemptAtUtc).HasColumnType("timestamp with time zone");
            entity.HasKey(x => x.Id).HasName("PK_dataops_pipeline_runs");
            entity.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique().HasDatabaseName("IX_dataops_pipeline_runs_TenantId_IdempotencyKey");
            entity.HasIndex(x => new { x.Status, x.NextAttemptAtUtc, x.CreatedAtUtc }).HasDatabaseName("IX_dataops_pipeline_runs_Status_NextAttemptAtUtc_CreatedAtUtc");
            entity.HasIndex(x => new { x.PipelineVersionId, x.CreatedAtUtc }).HasDatabaseName("IX_dataops_pipeline_runs_PipelineVersionId_CreatedAtUtc");
            entity.HasOne<PlatformTenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict).HasConstraintName("FK_dataops_pipeline_runs_tenants_TenantId").IsRequired();
            entity.HasOne<PlatformProject>().WithMany().HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Restrict).HasConstraintName("FK_dataops_pipeline_runs_projects_ProjectId").IsRequired();
            entity.HasOne<DataOpsPipelineVersion>().WithMany().HasForeignKey(x => x.PipelineVersionId).OnDelete(DeleteBehavior.Restrict).HasConstraintName("FK_dataops_pipeline_runs_pipeline_versions_PipelineVersionId").IsRequired();
            entity.HasOne<PlatformEnvironment>().WithMany().HasForeignKey(x => x.EnvironmentId).OnDelete(DeleteBehavior.Restrict).HasConstraintName("FK_dataops_pipeline_runs_environments_EnvironmentId").IsRequired();
        });

        modelBuilder.Entity<MarketplaceListingReport>(entity =>
        {
            entity.ToTable("listing_reports", "marketplace", table =>
            {
                table.HasCheckConstraint("CK_marketplace_listing_reports_Category", "\"Category\" IN ('security', 'infringement', 'misleading', 'privacy', 'other')");
                table.HasCheckConstraint("CK_marketplace_listing_reports_Status", "\"Status\" IN ('pending', 'resolved', 'dismissed')");
            });
            entity.Property(x => x.Id).HasColumnType("uuid");
            entity.Property(x => x.ProductId).HasColumnType("uuid");
            entity.Property(x => x.ReporterSubjectId).IsRequired().HasMaxLength(200).HasColumnType("character varying(200)");
            entity.Property(x => x.Category).IsRequired().HasMaxLength(24).HasColumnType("character varying(24)");
            entity.Property(x => x.Details).IsRequired().HasMaxLength(2000).HasColumnType("character varying(2000)");
            entity.Property(x => x.Status).IsRequired().HasMaxLength(16).HasDefaultValue("pending").HasColumnType("character varying(16)");
            entity.Property(x => x.ResolutionNote).HasMaxLength(1000).HasColumnType("character varying(1000)");
            entity.Property(x => x.ResolvedBySubjectId).HasMaxLength(200).HasColumnType("character varying(200)");
            entity.Property(x => x.CreatedAtUtc).HasColumnType("timestamp with time zone");
            entity.Property(x => x.ResolvedAtUtc).HasColumnType("timestamp with time zone");
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.ProductId, x.Status });
            entity.HasIndex(x => new { x.ReporterSubjectId, x.ProductId }).IsUnique().HasFilter("\"Status\" = 'pending'");
            entity.HasIndex(x => new { x.ReporterSubjectId, x.ProductId, x.CreatedAtUtc });
            entity.HasOne<ProductRecord>().WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict).IsRequired();
        });

        modelBuilder.Entity<MarketplaceDownloadAudit>(entity =>
        {
            entity.ToTable("download_audits", "marketplace", table =>
            {
                table.HasCheckConstraint("CK_marketplace_download_audits_Outcome", "\"Outcome\" IN ('succeeded', 'denied')");
            });
            entity.Property(x => x.Id).ValueGeneratedOnAdd().HasColumnType("uuid");
            entity.Property(x => x.BuyerSubjectId).IsRequired().HasMaxLength(200).HasColumnType("character varying(200)");
            entity.Property(x => x.ProductReleaseId).HasColumnType("uuid");
            entity.Property(x => x.Outcome).IsRequired().HasMaxLength(16).HasColumnType("character varying(16)");
            entity.Property(x => x.OccurredAtUtc).HasColumnType("timestamp with time zone");
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.BuyerSubjectId, x.OccurredAtUtc });
            entity.HasIndex(x => x.ProductReleaseId);
            entity.HasOne<ProductRelease>().WithMany().HasForeignKey(x => x.ProductReleaseId).OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_download_audits_product_releases_ProductReleaseId").IsRequired();
        });

        modelBuilder.Entity<ProductEntitlement>(entity =>
        {
            entity.ToTable("entitlements", "marketplace", table =>
            {
                table.HasCheckConstraint("CK_marketplace_entitlements_Status", "\"Status\" IN ('active', 'revoked')");
            });
            entity.Property(x => x.Id).ValueGeneratedOnAdd().HasColumnType("uuid");
            entity.Property(x => x.BuyerSubjectId).IsRequired().HasMaxLength(200).HasColumnType("character varying(200)");
            entity.Property(x => x.ProductReleaseId).HasColumnType("uuid");
            entity.Property(x => x.Status).IsRequired().HasMaxLength(16).HasColumnType("character varying(16)");
            entity.Property(x => x.AcquiredAtUtc).HasColumnType("timestamp with time zone");
            entity.Property(x => x.RevokedAtUtc).HasColumnType("timestamp with time zone");
            entity.Property(x => x.RevocationReason).HasMaxLength(500).HasColumnType("character varying(500)");
            entity.HasKey(x => x.Id).HasName("PK_entitlements");
            entity.HasIndex(x => new { x.BuyerSubjectId, x.ProductReleaseId }).IsUnique().HasDatabaseName("IX_entitlements_BuyerSubjectId_ProductReleaseId");
            entity.HasIndex(x => x.ProductReleaseId).HasDatabaseName("IX_entitlements_ProductReleaseId");
            entity.HasIndex(x => new { x.BuyerSubjectId, x.AcquiredAtUtc }).HasDatabaseName("IX_entitlements_BuyerSubjectId_AcquiredAtUtc");
            entity.HasOne<ProductRelease>().WithMany().HasForeignKey(x => x.ProductReleaseId).OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_entitlements_product_releases_ProductReleaseId").IsRequired();
        });

    }
}
