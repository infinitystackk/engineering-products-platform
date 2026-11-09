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
  ["iac", /Infrastructure as Code/],
  ["kubernetes", /Kubernetes Management/]
] as const;

test("overview and all ten product workspaces render", async ({ page }) => {
  await page.goto("/console");
  await expect(page.getByRole("heading", { name: /Good afternoon/ })).toBeVisible();
  await expect(page.getByText("Operational pulse")).toBeVisible();

  for (const [slug, heading] of workspaces) {
    await page.goto(`/console/products/${slug}`);
    await expect(page.getByRole("heading", { name: heading }).first()).toBeVisible();
    if (slug === "kubernetes") {
      await expect(page.getByText("READ-ONLY OPERATIONS")).toBeVisible();
      await expect(page.getByRole("heading", { name: "Register a cluster" })).toBeVisible();
      continue;
    }
    if (slug === "iac") {
      await expect(page.getByText("Safe generation mode")).toBeVisible();
      await expect(page.getByRole("button", { name: "Generate Terraform package" })).toBeVisible();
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

test("command palette, theme and IaC factory workflow work", async ({ page }) => {
  await page.route("**/api/iac/catalogue", (route) => route.fulfill({
    status: 200,
    contentType: "application/json",
    body: JSON.stringify({
      schemaVersion: "1.0",
      environments: ["dev", "test", "staging", "production"],
      providers: [
        { id: "azure", name: "Microsoft Azure", backend: "Azure Storage", supportedRegions: ["eastus"], modules: [] },
        { id: "aws", name: "Amazon Web Services", backend: "S3", supportedRegions: ["us-east-1"], modules: [] },
        { id: "gcp", name: "Google Cloud Platform", backend: "GCS", supportedRegions: ["us-central1"], modules: [] }
      ]
    })
  }));
  await page.route("**/api/iac/configurations/generate", (route) => route.fulfill({
    status: 200,
    contentType: "application/json",
    body: JSON.stringify({
      configurationId: "platform-network-dev-aws-network",
      provider: "aws",
      environment: "dev",
      moduleId: "network-baseline",
      packageSha256: "a".repeat(64),
      packageBytes: 128,
      files: { "main.tf": "terraform {}", "variables.tf": "variable \"region\" { type = string }" },
      packageBase64: "UEsDBA==",
      terraformValidation: "not-run",
      planStatus: "not-run",
      applyStatus: "not-deployed",
      applyEnabled: false
    })
  }));
  await page.goto("/console");
  await expect(page.getByRole("heading", { name: /Good afternoon/ })).toBeVisible();
  await page.keyboard.press("Control+k");
  await expect(page.getByRole("dialog", { name: "Command palette" })).toBeVisible();
  await page.getByRole("textbox", { name: "Search command palette" }).fill("Infrastructure as Code");
  await page.keyboard.press("Enter");
  await expect(page.getByRole("heading", { name: /Infrastructure as Code/ })).toBeVisible();
  const aws = page.getByRole("button", { name: /Amazon Web Services/ });
  await aws.click();
  await expect(aws).toHaveClass(/selected/);
  await page.getByRole("button", { name: "Generate Terraform package" }).click();
  await expect(page.getByRole("heading", { name: "platform-network-dev-aws-network" })).toBeVisible();
  await expect(page.getByText("terraform {}", { exact: true })).toBeVisible();
  await page.getByRole("button", { name: "Toggle theme" }).click();
  await expect(page.locator(".ep-app")).toHaveClass(/light/);
  await expect(page.getByText(/does not run Terraform/)).toBeVisible();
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
  await expect(page.locator("html")).toHaveJSProperty("scrollWidth", 390);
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


test("user portal registration, profile, vendor request and session lifecycle work", async ({ page }) => {
  const email = `portal-${Date.now()}@example.test`;
  const password = "StrongPassword123!";
  const tenantId = "11111111-1111-4111-8111-111111111111";
  const userId = "22222222-2222-4222-8222-222222222222";
  let account = {
    userId, tenantId, email, displayName: "Portal Customer", tenantRole: "tenant-admin",
    createdAtUtc: new Date().toISOString()
  };
  let signedIn = false;
  let vendorApplication: null | {
    id: string; businessName: string; website: string | null; reason: string;
    status: "pending"; createdAtUtc: string; decidedAtUtc: null;
  } = null;

  await page.route("**/api/identity/**", async route => {
    const path = new URL(route.request().url()).pathname;
    const method = route.request().method();
    if (path.endsWith("/me") && method === "GET") {
      return signedIn ? route.fulfill({ json: account }) : route.fulfill({ status: 401, json: { error: "Unauthorized" } });
    }
    if ((path.endsWith("/register") || path.endsWith("/login")) && method === "POST") {
      signedIn = true;
      if (path.endsWith("/register")) account = { ...account, email: (await route.request().postDataJSON()).email };
      return route.fulfill({ status: path.endsWith("/register") ? 201 : 200, json: { user: account, expiresAtUtc: new Date(Date.now() + 3600000).toISOString() } });
    }
    if (path.endsWith("/profile") && method === "PUT") {
      account = { ...account, displayName: (await route.request().postDataJSON()).displayName };
      return route.fulfill({ json: account });
    }
    if (path.endsWith("/vendor-onboarding") && method === "GET") {
      return vendorApplication ? route.fulfill({ json: vendorApplication }) : route.fulfill({ status: 204 });
    }
    if (path.endsWith("/vendor-onboarding") && method === "POST") {
      const body = await route.request().postDataJSON();
      vendorApplication = {
        id: "33333333-3333-4333-8333-333333333333", businessName: body.businessName,
        website: body.website, reason: body.reason, status: "pending",
        createdAtUtc: new Date().toISOString(), decidedAtUtc: null
      };
      return route.fulfill({ status: 201, json: vendorApplication });
    }
    if (path.endsWith("/logout") && method === "POST") {
      signedIn = false;
      return route.fulfill({ status: 204, body: "" });
    }
    return route.fulfill({ status: 404, json: { error: "Unexpected identity route" } });
  });
  await page.route("**/api/workspaces/projects", route => route.fulfill({ json: [] }));

  await page.goto("/account");
  await expect(page.getByRole("heading", { name: "Welcome back" })).toBeVisible();
  await page.getByRole("button", { name: "Create account" }).first().click();
  await page.getByLabel("Email").fill(email);
  await page.getByLabel("Your name").fill("Portal Customer");
  await page.getByLabel("Workspace name").fill("Portal Workspace");
  await page.getByLabel("Password").fill(password);
  await page.locator(".account-form button[type=submit]").click();
  await expect(page.getByRole("heading", { name: "Welcome, Portal Customer" })).toBeVisible();

  await page.getByLabel("Display name").fill("Updated Portal Customer");
  await page.getByRole("button", { name: "Save profile" }).click();
  await expect(page.getByRole("heading", { name: "Welcome, Updated Portal Customer" })).toBeVisible();

  await page.getByLabel("Business or publisher name").fill("Portal Engineering");
  await page.getByLabel("Website (optional)").fill("https://example.test");
  await page.getByLabel("Why do you want to publish here?").fill("We publish reviewed engineering automation packages.");
  await page.getByRole("button", { name: "Request vendor onboarding" }).click();
  await expect(page.locator(".vendor-state")).toHaveText("pending");
  await expect(page.getByRole("status").filter({ hasText: "Vendor onboarding request submitted" })).toBeVisible();

  await page.getByRole("button", { name: "Sign out" }).click();
  await expect(page.getByRole("heading", { name: "Welcome back" })).toBeVisible();
  await page.getByLabel("Email").fill(email);
  await page.getByLabel("Password").fill(password);
  await page.locator(".account-form button[type=submit]").click();
  await expect(page.getByRole("heading", { name: "Welcome, Updated Portal Customer" })).toBeVisible();
  await expect(page.locator(".vendor-state")).toHaveText("pending");
});

test("user account page exposes responsive theme controls", async ({ page }) => {
  await page.setViewportSize({ width: 390, height: 844 });
  await page.goto("/account");
  await page.getByRole("button", { name: "Toggle account theme" }).click();
  await expect(page.locator(".account-page")).toHaveAttribute("data-theme", "dark");
  await expect(page.locator("html")).toHaveJSProperty("scrollWidth", 390);
});


test("Infrastructure Factory saves, reloads, updates and archives tenant workspaces", async ({ page }) => {
  let saved: null | {
    id: string; name: string; provider: "azure" | "aws" | "gcp"; environment: string;
    region: string; packageSha256: string; status: string;
    configuration: { projectName: string; networkCidr: string; subnetCidr: string; approvalRequired: boolean };
  } = null;

  await page.route("**/api/iac/catalogue", route => route.fulfill({
    status: 200,
    contentType: "application/json",
    body: JSON.stringify({
      schemaVersion: "1.0",
      environments: ["dev", "test", "staging", "production"],
      providers: [
        { id: "azure", name: "Microsoft Azure", backend: "Azure Storage", supportedRegions: ["eastus"], modules: [] },
        { id: "aws", name: "Amazon Web Services", backend: "S3", supportedRegions: ["us-east-1"], modules: [] },
        { id: "gcp", name: "Google Cloud Platform", backend: "GCS", supportedRegions: ["us-central1"], modules: [] }
      ]
    })
  }));
  await page.route("**/api/iac/workspaces**", async route => {
    const request = route.request();
    const path = new URL(request.url()).pathname;
    if (request.method() === "GET" && path === "/api/iac/workspaces")
      return route.fulfill({ status: 200, json: saved ? [saved] : [] });
    if (request.method() === "POST" && path === "/api/iac/workspaces") {
      const body = await request.postDataJSON();
      saved = {
        id: "44444444-4444-4444-8444-444444444444",
        name: body.name, provider: body.provider, environment: body.environment, region: body.region,
        packageSha256: "b".repeat(64), status: "active",
        configuration: {
          projectName: body.projectName, networkCidr: body.networkCidr,
          subnetCidr: body.subnetCidr, approvalRequired: body.approvalRequired
        }
      };
      return route.fulfill({ status: 201, json: saved });
    }
    if (request.method() === "PUT" && saved && path.endsWith(saved.id)) {
      const body = await request.postDataJSON();
      saved = { ...saved, name: body.name, region: body.region, configuration: {
        projectName: body.projectName, networkCidr: body.networkCidr,
        subnetCidr: body.subnetCidr, approvalRequired: body.approvalRequired
      }};
      return route.fulfill({ status: 200, json: saved });
    }
    if (request.method() === "POST" && saved && path.endsWith(`/${saved.id}/archive`)) {
      saved = null;
      return route.fulfill({ status: 204, body: "" });
    }
    if (request.method() === "POST" && saved && path.endsWith(`/${saved.id}/jobs/validate`))
      return route.fulfill({ status: 202, json: {
        id: "55555555-5555-4555-8555-555555555555", workspaceId: saved.id,
        operation: "validate", status: "pending", attempts: 0,
        resultJson: null, error: null, createdAtUtc: new Date().toISOString(), completedAtUtc: null
      }});
    if (request.method() === "GET" && path.endsWith("/jobs/55555555-5555-4555-8555-555555555555"))
      return route.fulfill({ status: 200, json: {
        id: "55555555-5555-4555-8555-555555555555", workspaceId: saved?.id,
        operation: "validate", status: "succeeded", attempts: 1,
        resultJson: JSON.stringify({ terraformFormat: "passed", terraformInit: "passed", terraformValidate: "passed" }),
        error: null, createdAtUtc: new Date().toISOString(), completedAtUtc: new Date().toISOString()
      }});
    return route.fulfill({ status: 404, json: { error: "Unexpected workspace route" } });
  });

  await page.goto("/console/products/iac");
  await expect(page.getByRole("heading", { name: /Infrastructure as Code/ })).toBeVisible();
  await page.getByLabel("Workspace name").fill("network-production-ready");
  await page.getByRole("button", { name: "Save workspace" }).click();
  await expect(page.getByText("network-production-ready", { exact: true })).toBeVisible();

  await page.getByRole("button", { name: "Validate" }).click();
  await expect(page.getByText("Terraform validation · succeeded")).toBeVisible({ timeout: 10000 });
  await page.getByRole("button", { name: "Load" }).click();
  await page.getByLabel("Network CIDR").fill("10.50.0.0/16");
  await page.getByRole("button", { name: "Update workspace" }).click();
  await expect(page.getByText("network-production-ready", { exact: true })).toBeVisible();

  await page.getByRole("button", { name: "Archive" }).click();
  await expect(page.getByText("No saved workspaces are available for this tenant.")).toBeVisible();
});
