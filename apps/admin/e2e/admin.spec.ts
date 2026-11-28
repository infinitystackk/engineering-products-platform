import { expect, test } from "@playwright/test";

test("finance administrator receives only the permitted administration navigation", async ({ page }) => {
  let authenticated = false;
  await page.route("**/api/identity/login", route => { authenticated = true; return route.fulfill({ status: 200, json: { user: { userId: "22222222-2222-4222-8222-222222222222" } } }); });
  await page.route("**/api/identity/me", route => authenticated
    ? route.fulfill({ status: 200, json: { userId: "22222222-2222-4222-8222-222222222222", email: "finance@example.test", displayName: "Finance Operator", tenantRole: "tenant-admin" } })
    : route.fulfill({ status: 401, json: { title: "Unauthorized" } }));
  await page.route("**/api/admin/me", route => route.fulfill({ status: authenticated ? 200 : 401, json: { subjectId: "22222222-2222-4222-8222-222222222222", roles: ["finance-admin"] } }));
  await page.route("**/api/admin/dashboard", route => route.fulfill({ status: 200, json: { users: 17, tenants: 4, pendingVendorApplications: 2, publishedProducts: 9, suspendedUsers: 1, generatedAtUtc: new Date().toISOString() } }));

  await page.goto("/");
  await page.getByLabel("Email address").fill("finance@example.test");
  await page.getByLabel("Password").fill("not-a-real-password");
  await page.getByRole("button", { name: "Sign in to Admin Portal" }).click();

  await expect(page.getByRole("heading", { name: "Platform at a glance." })).toBeVisible();
  await expect(page.getByText("17", { exact: true })).toBeVisible();
  await expect(page.getByRole("button", { name: "Overview" })).toBeVisible();
  await expect(page.getByRole("button", { name: "Users & tenants" })).toHaveCount(0);
  await expect(page.getByRole("button", { name: "Vendor review" })).toHaveCount(0);
  await expect(page.getByRole("button", { name: "Audit trail" })).toHaveCount(0);
});

test("ordinary customer account cannot enter the admin portal", async ({ page }) => {
  await page.route("**/api/identity/login", route => route.fulfill({ status: 200, json: { user: { userId: "22222222-2222-4222-8222-222222222222" } } }));
  await page.route("**/api/identity/me", route => route.fulfill({ status: 200, json: { userId: "22222222-2222-4222-8222-222222222222", email: "customer@example.test", displayName: "Customer", tenantRole: "tenant-admin" } }));
  await page.route("**/api/admin/me", route => route.fulfill({ status: 403, json: { title: "Forbidden" } }));

  await page.goto("/");
  await page.getByLabel("Email address").fill("customer@example.test");
  await page.getByLabel("Password").fill("not-a-real-password");
  await page.getByRole("button", { name: "Sign in to Admin Portal" }).click();
  await expect(page.locator(".error[role=alert]")).toContainText("Forbidden");
  await expect(page.getByRole("heading", { name: "Secure sign in" })).toBeVisible();
  await expect(page.getByRole("heading", { name: "Platform at a glance." })).toHaveCount(0);
});


test("platform administrator can inspect read-only operational inventory", async ({ page }) => {
  let authenticated = false;
  await page.route("**/api/identity/login", route => { authenticated = true; return route.fulfill({ status: 200, json: { user: { userId: "22222222-2222-4222-8222-222222222222" } } }); });
  await page.route("**/api/identity/me", route => authenticated
    ? route.fulfill({ status: 200, json: { userId: "22222222-2222-4222-8222-222222222222", email: "admin@example.test", displayName: "Platform Operator", tenantRole: "tenant-admin" } })
    : route.fulfill({ status: 401, json: { title: "Unauthorized" } }));
  await page.route("**/api/admin/me", route => route.fulfill({ status: 200, json: { subjectId: "22222222-2222-4222-8222-222222222222", roles: ["platform-admin"] } }));
  await page.route("**/api/admin/dashboard", route => route.fulfill({ status: 200, json: { users: 17, tenants: 4, pendingVendorApplications: 2, pendingProductListings: 1, publishedProducts: 9, suspendedUsers: 1, generatedAtUtc: new Date().toISOString() } }));
  await page.route("**/api/admin/operations/", route => route.fulfill({ status: 200, json: { apiStatus: "running", databaseStatus: "connected", pendingJobs: 3, runningJobs: 1, failedJobs: 2, configuredIntegrations: 4, storedArtifacts: 12, backupStatus: "unknown", generatedAtUtc: new Date().toISOString() } }));
  await page.route("**/api/admin/operations/jobs**", route => route.fulfill({ status: 200, json: [{ id: "job-1", tenantId: "tenant-1", workflowDefinitionId: "workflow-1", status: "failed", attempts: 2, error: "Workflow execution failed.", createdAtUtc: new Date().toISOString(), startedAtUtc: null, completedAtUtc: null }] }));
  await page.route("**/api/admin/operations/integrations**", route => route.fulfill({ status: 200, json: [{ id: "integration-1", tenantId: "tenant-1", name: "Build repository", provider: "github", status: "configured", credentialReferencePresent: true, createdAtUtc: new Date().toISOString(), updatedAtUtc: new Date().toISOString() }] }));

  await page.goto("/");
  await page.getByLabel("Email address").fill("admin@example.test");
  await page.getByLabel("Password").fill("not-a-real-password");
  await page.getByRole("button", { name: "Sign in to Admin Portal" }).click();
  await page.getByRole("button", { name: "Operations" }).click();

  await expect(page.getByRole("heading", { name: "Operational control." })).toBeVisible();
  await expect(page.getByText("connected", { exact: true })).toBeVisible();
  await expect(page.getByRole("heading", { name: "Worker jobs" })).toBeVisible();
  await expect(page.getByText("Build repository")).toBeVisible();
  await expect(page.getByText("Backup verification is not integrated", { exact: false })).toBeVisible();
});


test("product moderator can disable and restore an approved catalogue listing", async ({ page }) => {
  let authenticated = false;
  let published = true;
  await page.route("**/api/identity/login", route => { authenticated = true; return route.fulfill({ status: 200, json: { user: { userId: "22222222-2222-4222-8222-222222222222" } } }); });
  await page.route("**/api/identity/me", route => authenticated
    ? route.fulfill({ status: 200, json: { userId: "22222222-2222-4222-8222-222222222222", email: "moderator@example.test", displayName: "Product Moderator", tenantRole: "tenant-admin" } })
    : route.fulfill({ status: 401, json: { title: "Unauthorized" } }));
  await page.route("**/api/admin/me", route => route.fulfill({ status: 200, json: { subjectId: "22222222-2222-4222-8222-222222222222", roles: ["product-moderator"] } }));
  await page.route("**/api/admin/dashboard", route => route.fulfill({ status: 200, json: { users: 1, tenants: 1, pendingVendorApplications: 0, pendingProductListings: 0, publishedProducts: 1, suspendedUsers: 0, generatedAtUtc: new Date().toISOString() } }));
  await page.route("**/api/admin/listings**", route => route.fulfill({ status: 200, json: [{ productId: "product-1", listingId: "listing-1", slug: "sample", name: "Sample Product", vendorName: "Sample Vendor", vendorSlug: "sample-vendor", category: "DevOps", summary: "Sample summary", status: "approved", tags: [], supportedPlatforms: ["Kubernetes"], prerequisites: ["Docker"], compatibility: ["Kubernetes 1.30+"], evidenceUrls: ["https://example.test/evidence"], requiredPermissions: ["Cluster admin"], thirdPartyDependencies: ["Helm"], deliverables: ["Chart"], exclusions: ["Hosting"], supportPolicy: "Community", testScope: "Unit tests", requiredCosts: "None", rollbackSteps: "Restore previous version", riskClassification: "configuration-changing", sellerRightsConfirmed: true, contentSafetyConfirmed: true, pricingModel: "free", priceAmount: null, currency: "USD", licenseName: "Apache-2.0", latestVersion: "1.0.0", artifactSha256: "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", artifactBytes: 1234, packageValidationStatus: "published", packageValidationEvidence: [], securityScanStatus: "not-run", isPublished: published, updatedAtUtc: new Date().toISOString() }] }));
  await page.route("**/api/admin/listings/product-1/visibility", async route => { published = (await route.request().postDataJSON()).isPublished; return route.fulfill({ status: 200, json: { productId: "product-1", isPublished: published, changed: true } }); });

  await page.goto("/");
  await page.getByLabel("Email address").fill("moderator@example.test");
  await page.getByLabel("Password").fill("not-a-real-password");
  await page.getByRole("button", { name: "Sign in to Admin Portal" }).click();
  await page.getByRole("button", { name: "Product review" }).click();
  await page.getByLabel("Product listing status").selectOption("approved");
  await expect(page.getByText("Sample Product")).toBeVisible();
  await page.getByRole("button", { name: "Disable listing" }).click();
  await expect(page.getByText("hidden", { exact: true })).toBeVisible();
  await page.getByRole("button", { name: "Restore visibility" }).click();
  await expect(page.getByText("public", { exact: true })).toBeVisible();
});
