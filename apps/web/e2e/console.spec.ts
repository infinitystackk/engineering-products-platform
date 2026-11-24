import { expect, test } from "@playwright/test";

const workspaces = [
  ["mlops", /MLOps/],
  ["aiops", /AIOps/],
  ["dbops", /DBOps/],
  ["llmops", /LLMOps/],
  ["devops", /DevOps/],
  ["argocd", /ArgoCD/],
  ["helm", /Helm/],
  ["monitoring", /Monitoring/],
  ["iac", /Infrastructure as Code/]
] as const;

test("overview and all nine product workspaces render", async ({ page }) => {
  await page.goto("/console");
  await expect(page.getByRole("heading", { name: /Good afternoon/ })).toBeVisible();
  await expect(page.getByText("Operational pulse")).toBeVisible();

  for (const [slug, heading] of workspaces) {
    await page.goto(`/console/products/${slug}`);
    await expect(page.getByRole("heading", { name: heading }).first()).toBeVisible();
    if (slug === "iac") {
      await expect(page.getByText("Safe generation mode")).toBeVisible();
      await expect(page.getByRole("heading", { name: "Network baseline" })).toBeVisible();
    } else {
      await expect(page.getByText("Demo mode")).toBeVisible();
      await expect(page.getByText("Included in this workspace")).toBeVisible();
    }
  }
});

test("demo action is recorded and persists after refresh", async ({ page }) => {
  await page.goto("/console/products/mlops");
  await page.getByRole("button", { name: /Start training run/ }).first().click();
  await expect(page.locator(".ep-toast")).toContainText("Start training run", { timeout: 5000 });
  await page.waitForFunction(() => localStorage.getItem("engineering-platform-demo-v1")?.includes("Start training run") === true);
  await page.goto("/console");
  await expect(page.getByText("Start training run").first()).toBeVisible();
  await page.reload();
  await expect(page.getByText("Start training run").first()).toBeVisible();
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

test("catalogue discovery and product detail show a clear service error when the API is unavailable", async ({ page }) => {
  await page.goto("/catalogue");
  await expect(page.getByRole("heading", { name: "Find your next foundation." })).toBeVisible();
  await expect(page.getByRole("search")).toBeVisible();
  await expect(page.getByRole("alert")).toContainText("Catalogue search is temporarily unavailable.");

  await page.goto("/products/missing-product");
  await expect(page.getByRole("alert")).toContainText("Product details are temporarily unavailable.");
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

test("workspace manager creates persisted projects and environments through the same-origin API", async ({ page }) => {
  const projectId = "46a84773-92c5-4909-81ce-60067aa6d90b";
  const environmentId = "e42a282d-f7a6-4280-b64d-047d16be55de";
  let projects: Array<{ id: string; slug: string; name: string; description: string; status: string }> = [];
  let environments: Array<{ id: string; projectId: string; slug: string; name: string; tier: string; status: string }> = [];
  await page.route("**/api/workspaces/**", async route => {
    const request = route.request();
    const url = new URL(request.url());
    if (url.pathname === "/api/workspaces/projects" && request.method() === "GET")
      return route.fulfill({ json: projects });
    if (url.pathname === "/api/workspaces/projects" && request.method() === "POST") {
      const body = request.postDataJSON() as { name: string; slug?: string };
      const created = { id: projectId, slug: body.slug ?? "secure-catalog", name: body.name, description: "", status: "active" };
      projects = [created];
      return route.fulfill({ status: 201, json: created });
    }
    if (url.pathname === `/api/workspaces/projects/${projectId}/environments` && request.method() === "GET")
      return route.fulfill({ json: environments });
    if (url.pathname === `/api/workspaces/projects/${projectId}/environments` && request.method() === "POST") {
      const body = request.postDataJSON() as { name: string; tier: string };
      const created = { id: environmentId, projectId, slug: "production-eu", name: body.name, tier: body.tier, status: "active" };
      environments = [created];
      return route.fulfill({ status: 201, json: created });
    }
    return route.fulfill({ status: 404, json: { error: "Unexpected workspace route" } });
  });

  await page.goto("/console");
  await page.getByRole("button", { name: "Manage" }).waitFor();
  await page.getByRole("button", { name: "Manage" }).click();
  await page.getByLabel("Project name").fill("Secure Catalog");
  await page.getByPlaceholder("derived-from-name").fill("secure-catalog");
  await page.getByRole("button", { name: "Create project" }).click();
  await expect(page.getByRole("combobox", { name: "Project" })).toHaveValue(projectId);
  await page.getByLabel("Environment name").fill("Production EU");
  await page.getByLabel("Tier").selectOption("production");
  await page.getByRole("button", { name: "Create environment" }).click();
  await expect(page.getByRole("combobox", { name: "Environment" })).toHaveValue(environmentId);
  await expect(page.getByRole("combobox", { name: "Project" })).toContainText("Secure Catalog");
  await expect(page.getByRole("combobox", { name: "Environment" })).toContainText("Production EU");
});

test("command palette, theme and IaC provider controls work", async ({ page }) => {
  await page.goto("/console");
  await page.keyboard.press("Control+k");
  await expect(page.getByRole("dialog", { name: "Command palette" })).toBeVisible();
  await page.getByRole("textbox", { name: "Search command palette" }).fill("Infrastructure as Code");
  await page.keyboard.press("Enter");
  await expect(page.getByRole("heading", { name: /Infrastructure as Code/ })).toBeVisible();
  await page.getByRole("button", { name: /Amazon Web Services/ }).click();
  await expect(page.getByRole("button", { name: /Amazon Web Services/ })).toHaveClass(/selected/);
  await page.getByRole("button", { name: "Toggle theme" }).click();
  await expect(page.locator(".ep-app")).toHaveClass(/light/);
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
  await page.getByRole("textbox", { name: "Search products and capabilities" }).fill("prompt");
  await expect(page.getByRole("heading", { name: "LLMOps" })).toBeVisible();
  await expect(page.getByRole("heading", { name: "MLOps" })).toHaveCount(0);
  await page.getByRole("textbox", { name: "Search products and capabilities" }).fill("");
  await page.locator(".ep-toolbar select").selectOption("Delivery");
  await expect(page.getByRole("heading", { name: "DevOps" })).toBeVisible();
  await expect(page.getByRole("heading", { name: "MLOps" })).toHaveCount(0);
});

test("console remains usable on a narrow viewport", async ({ page }) => {
  await page.setViewportSize({ width: 390, height: 844 });
  await page.goto("/console");
  await expect(page.getByRole("heading", { name: /Good afternoon/ })).toBeVisible();
  await page.goto("/console/products/monitoring");
  await expect(page.getByRole("heading", { name: /Monitoring/ })).toBeVisible();
  await expect(page.getByText("Recent logs")).toBeVisible();
});

test("primary platform navigation opens its functional views", async ({ page }) => {
  await page.goto("/console");
  for (const section of ["Deployments", "Workflows", "Activity", "Integrations", "Settings"]) {
    await page.locator(".ep-side-nav").getByRole("button", { name: section }).click();
    await expect(page.getByRole("heading", { name: new RegExp(section) })).toBeVisible();
  }
});
