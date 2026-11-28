import { expect, test } from "@playwright/test";

const workspaces = [
  ["ai-data", /AI & Data/],
  ["dbops", /DBOps/],
  ["devops", /DevOps/],
  ["argocd", /ArgoCD/],
  ["helm", /Helm/],
  ["monitoring", /Monitoring/],
  ["iac", /Infrastructure as Code/]
] as const;

test("truthful status overview and product capability pages render", async ({ page }) => {
  await page.route("**/api/platform/status", async (route) => route.fulfill({ json: {
    checkedAt: "2026-11-25T00:00:00Z",
    live: { status: "available", httpStatus: 200 },
    ready: { status: "unavailable", httpStatus: 503 },
    catalogue: { status: "available", httpStatus: 200 },
    publishedProductCount: 2,
  } }));
  await page.goto("/console");
  await expect(page.getByRole("heading", { name: /Engineering control plane/ })).toBeVisible();
  await expect(page.getByText("2 published products returned by the API.")).toBeVisible();
  await expect(page.getByText("HTTP 503")).toBeVisible();

  for (const [slug, heading] of workspaces) {
    await page.goto(`/console/products/${slug}`);
    await expect(page.getByRole("heading", { name: heading }).first()).toBeVisible();
    if (slug === "iac") {
      await expect(page.getByText("Safe generation mode")).toBeVisible();
      await expect(page.getByRole("heading", { name: "Network baseline" })).toBeVisible();
    } else {
      await expect(page.getByText(slug === "devops" ? "Limited foundation" : slug === "ai-data" ? "Partial foundation" : "Not implemented", { exact: true })).toBeVisible();
      if (slug === "ai-data") {
        await expect(page.getByText(/No solution release is currently approved for public listing/)).toBeVisible();
        await expect(page.getByText(/offline AIOps signal-analyzer CLI candidate/)).toHaveCount(0);
      }
      await expect(page.getByText("No sample telemetry, external integrations, or operational results are displayed here.")).toBeVisible();
    }
  }
});

test("unavailable backend checks are reported as unavailable", async ({ page }) => {
  await page.route("**/api/platform/status", async (route) => route.fulfill({ status: 503, json: { error: "unavailable" } }));
  await page.goto("/console");
  await expect(page.getByText("The status endpoint could not be reached.")).toBeVisible();
  await expect(page.getByText("API status unavailable")).toBeVisible();
});

test("every storefront route carries baseline browser security headers", async ({ page }) => {
  const response = await page.goto("/console");
  expect(response?.headers()["x-content-type-options"]).toBe("nosniff");
  expect(response?.headers()["x-frame-options"]).toBe("DENY");
  expect(response?.headers()["referrer-policy"]).toBe("strict-origin-when-cross-origin");
  expect(response?.headers()["content-security-policy"]).toContain("frame-ancestors 'none'");
});

test("AI and Data public page hides private candidate details", async ({ page }) => {
  await page.goto("/ai-data");
  await expect(page.getByRole("heading", { name: /One product\. Four domains\./ })).toBeVisible();
  await expect(page.getByRole("heading", { name: "AIOps" })).toBeVisible();
  await expect(page.getByRole("heading", { name: "MLOps" })).toBeVisible();
  await expect(page.getByRole("heading", { name: "LLMOps" })).toBeVisible();
  await expect(page.getByRole("heading", { name: "DataOps" })).toBeVisible();
  await expect(page.getByText(/No AI & Data solution is currently available in the published catalogue/)).toBeVisible();
  await expect(page.getByRole("heading", { name: "AIOps Signal Analyzer" })).toHaveCount(0);
  await expect(page.getByText("src/aiops_signal_analyzer.py")).toHaveCount(0);
});

test("private DevOps candidate has no public product detail route", async ({ page }) => {
  await page.goto("/products");
  const devops = page.locator(".module-card").filter({ has: page.getByRole("heading", { name: "DevOps", exact: true }) });
  await expect(devops).toContainText("No DevOps solution release is currently listed publicly.");
  await expect(devops.getByRole("link")).toHaveCount(0);
  await page.goto("/devops");
  await expect(page).toHaveURL(/\/catalogue$/);
  await expect(page.getByText("Azure DevOps Pipeline Variable Search")).toHaveCount(0);
  await expect(page.getByText("Search-AdoPipelineVariables.ps1")).toHaveCount(0);
});

test("Product Factory approval and reviewer queues remain private when signed out", async ({ page }) => {
  await page.goto("/console/product-factory");
  await expect(page.getByText(/Sign in as a tenant administrator/)).toBeVisible();
  await page.goto("/console/marketplace/reviews");
  await expect(page.getByText("Sign in to inspect the review queue.")).toBeVisible();
});

test("an unpublished sample has no public product detail and stays out of the catalogue", async ({ page }) => {
  await page.goto("/products/sample-cloud-foundation");
  await expect(page.getByRole("heading", { name: "Product not found" })).toBeVisible();
  await expect(page.getByText(/not currently available in the published catalogue/)).toBeVisible();
  const download = await page.request.get("/api/commerce/downloads/sample-cloud-foundation");
  expect(download.status()).toBe(401);
});

test("former AI domain routes lead to the consolidated product catalogue", async ({ page }) => {
  for (const domain of ["aiops", "mlops", "llmops"]) {
    await page.goto(`/console/products/${domain}`);
    await expect(page).toHaveURL(/\/ai-data$/);
  }
});

test("account sign-in uses the same-origin session API and keeps tokens out of local storage", async ({ page }) => {
  const account = {
    userId: "user-1", tenantId: "tenant-1", email: "person@example.test",
    displayName: "Platform User", tenantRole: "tenant-admin", createdAtUtc: "2026-11-07T00:00:00Z",
  };
  await page.route("**/api/identity/me", async (route) => route.fulfill({ status: 401, contentType: "application/json", body: "{}" }));
  await page.route("**/api/identity/login", async (route) => {
    const body = route.request().postDataJSON() as { email: string; password: string };
    expect(body.email).toBe("person@example.test");
    expect(body.password).toBe("Correct-Horse7!Battery");
    await route.fulfill({ status: 200, contentType: "application/json", body: JSON.stringify({ user: account, expiresAtUtc: "2026-11-07T00:15:00Z" }) });
  });
  await page.goto("/account");
  await page.getByLabel("Email").fill("person@example.test");
  await page.getByLabel("Password").fill("Correct-Horse7!Battery");
  await page.getByRole("button", { name: "Sign in securely" }).click();
  await expect(page.getByRole("heading", { name: "Your account" })).toBeVisible();
  await expect(page.getByText("tenant-admin")).toBeVisible();
  const stored = await page.evaluate(() => JSON.stringify(Object.values(localStorage)));
  expect(stored).not.toContain("Correct-Horse7!Battery");
  expect(stored).not.toContain("engineering_platform_session");
});

test("account registration collects a workspace and password policy inputs", async ({ page }) => {
  await page.route("**/api/identity/me", async (route) => route.fulfill({ status: 401, contentType: "application/json", body: "{}" }));
  await page.goto("/account");
  await page.getByRole("button", { name: "Create account" }).first().click();
  await expect(page.getByLabel("Your name")).toBeVisible();
  await expect(page.getByLabel("Workspace name")).toBeVisible();
  await expect(page.getByLabel("Password")).toHaveAttribute("minlength", "12");
  await expect(page.getByText(/12 or more characters/)).toBeVisible();
});

test("catalogue and product detail show a clear service error when the API is unavailable", async ({ page }) => {
  test.skip(process.env.PLAYWRIGHT_OFFLINE_API !== "1", "Run this case in the isolated unavailable-API pass.");
  const status = await page.request.get("/api/platform/status");
  expect(status.status()).toBe(503);
  await expect(status.json()).resolves.toEqual({ error: "Platform API is unavailable." });
  await page.goto("/catalogue");
  await expect(page.getByRole("heading", { name: "Find your next foundation." })).toBeVisible();
  await expect(page.getByRole("search")).toBeVisible();
  await expect(page.locator('[role="alert"]').filter({ hasText: "Catalogue search is temporarily unavailable." })).toBeVisible();

  await page.goto("/products/missing-product");
  await expect(page.locator('[role="alert"]').filter({ hasText: "Product details are temporarily unavailable." })).toBeVisible();
});

test("About experience presents the journey and links back to the catalogue", async ({ page }) => {
  await page.goto("/about");
  await expect(page.getByRole("heading", { name: /Engineering the future\. Intelligently\./ })).toBeVisible();
  await expect(page.getByText("May 2023", { exact: true })).toBeVisible();
  await expect(page.getByText("1M+", { exact: true })).toBeVisible();
  await expect(page.getByText("100+", { exact: true })).toBeVisible();
  await expect(page.getByRole("link", { name: "Explore Engineering Products" }).first()).toHaveAttribute("href", "/catalogue");
  await page.setViewportSize({ width: 390, height: 844 });
  await expect(page.getByRole("heading", { name: /The future of engineering starts here\./ })).toBeVisible();
});

test("workspace controls are not exposed until the user signs in", async ({ page }) => {
  await page.goto("/console");
  await expect(page.getByRole("button", { name: "Manage" })).toHaveCount(0);
  await expect(page.getByText("Owner-scoped features require sign in")).toBeVisible();
});



test("product overview links to the real IaC foundation", async ({ page }) => {
  await page.goto("/console/products");
  await page.getByRole("link", { name: "Open foundation ↗" }).click();
  await expect(page.getByRole("heading", { name: /Infrastructure as Code/ })).toBeVisible();
  await expect(page.getByText(/does not run Terraform, contact a cloud provider/)).toBeVisible();
});

test("IaC factory generates a reviewable package and keeps apply disabled", async ({ page }) => {
  await page.route("**/api/iac/catalogue", async (route) => route.fulfill({
    status: 200,
    contentType: "application/json",
    body: JSON.stringify({ providers: [
      { id: "azure", name: "Microsoft Azure", backend: "Azure Storage · Entra ID/OIDC", supportedRegions: ["eastus"], modules: [{ id: "network-baseline", name: "Network baseline", category: "Network", maturity: "implemented-validation-only" }] },
      { id: "aws", name: "Amazon Web Services", backend: "S3 · encryption · native lockfile", supportedRegions: ["us-east-1"], modules: [] },
      { id: "gcp", name: "Google Cloud Platform", backend: "GCS · object versioning · backend locking", supportedRegions: ["us-central1"], modules: [] },
    ] }),
  }));
  await page.route("**/api/iac/configurations/generate", async (route) => route.fulfill({
    status: 200,
    contentType: "application/json",
    body: JSON.stringify({ configurationId: "platform-network-dev-azure-network", provider: "azure", environment: "dev", moduleId: "network-baseline", packageSha256: "abc123", packageBytes: 128, files: { "main.tf": "module \\\"network_baseline\\\" {}", "README.md": "Review before use" }, packageBase64: "UEsDBA==", terraformValidation: "not-run", planStatus: "not-run", applyStatus: "not-deployed", applyEnabled: false }),
  }));
  await page.goto("/console/products/iac");
  await page.getByRole("button", { name: "Generate Terraform package" }).click();
  await expect(page.getByRole("heading", { name: "platform-network-dev-azure-network" })).toBeVisible();
  await expect(page.getByText("Terraform CLI validation", { exact: false }).last()).toBeVisible();
  await expect(page.getByRole("button", { name: /Download ZIP/ })).toBeVisible();
  await expect(page.locator(".iac-package-meta")).toContainText(/Apply\s+Disabled/);
});

test("product search and category filters narrow the catalogue", async ({ page }) => {
  await page.goto("/console/products");
  await page.getByRole("textbox", { name: "Search products and capabilities" }).fill("MLOps");
  await expect(page.getByRole("heading", { name: "AI & Data" })).toBeVisible();
  await expect(page.getByRole("heading", { name: "LLMOps" })).toHaveCount(0);
  await page.getByRole("textbox", { name: "Search products and capabilities" }).fill("");
  await page.locator(".ep-toolbar select").selectOption("Delivery");
  await expect(page.getByRole("heading", { name: "DevOps" })).toBeVisible();
  await expect(page.getByRole("heading", { name: "AI & Data" })).toHaveCount(0);
});

test("console remains usable on a narrow viewport", async ({ page }) => {
  await page.setViewportSize({ width: 390, height: 844 });
  await page.goto("/console");
  await expect(page.getByRole("heading", { name: /Engineering control plane/ })).toBeVisible();
  await page.goto("/console/products/monitoring");
  await expect(page.getByRole("heading", { name: /Monitoring/ })).toBeVisible();
  await expect(page.getByText("Not implemented", { exact: true })).toBeVisible();
});

test("overview links open the protected marketplace routes", async ({ page }) => {
  for (const [label, path] of [
    ["Product Factory workflow ↗", "/console/product-factory"],
    ["Marketplace owner product management ↗", "/console/marketplace/products"],
    ["Marketplace release review ↗", "/console/marketplace/reviews"],
  ]) {
    await page.goto("/console");
    await page.getByRole("link", { name: label }).click();
    await expect(page).toHaveURL(new RegExp(path.replaceAll("/", "\\/") + "$"));
  }
});
