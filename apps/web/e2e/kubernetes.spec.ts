import { expect, test } from "@playwright/test";

test("Kubernetes workspace registers, rotates and inspects a cluster through the same-origin API", async ({ page }) => {
  const cluster = {
    id: "aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa",
    name: "test-cluster",
    endpoint: "https://cluster.example.test:6443",
    status: "configured",
    kubernetesVersion: null,
    lastConnectedAtUtc: null
  };
  let registered = false;
  const projectId = "bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb";
  await page.route("**/api/workspaces/projects", route => route.fulfill({
    json: [{ id: projectId, name: "Platform Project", slug: "platform-project" }]
  }));

  await page.route("**/api/kubernetes/clusters", async route => {
    if (route.request().method() === "POST") {
      const body = await route.request().postDataJSON();
      expect(body.bearerToken).toBe("initial-test-token");
      expect(body.projectId).toBe(projectId);
      registered = true;
      return route.fulfill({ status: 201, json: cluster });
    }
    return route.fulfill({ json: registered ? [cluster] : [] });
  });
  await page.route("**/api/kubernetes/clusters/*/credentials", async route => {
    expect((await route.request().postDataJSON()).bearerToken).toBe("rotated-test-token");
    return route.fulfill({ json: { ...cluster, status: "configured" } });
  });
  await page.route("**/api/kubernetes/clusters/*/connection-test", route => route.fulfill({
    json: { clusterId: cluster.id, status: "connected", version: { gitVersion: "v1.31.4", platform: "linux/amd64" } }
  }));
  await page.route("**/api/kubernetes/clusters/*/inventory", route => route.fulfill({
    json: {
      version: { gitVersion: "v1.31.4", platform: "linux/amd64" },
      namespaces: [{ name: "default", status: "Active" }],
      nodes: [{ name: "node-1", ready: true, kubeletVersion: "v1.31.4" }],
      pods: [{ namespace: "default", name: "api-1", phase: "Running" }],
      deployments: [{ namespace: "default", name: "api", replicas: 2, readyReplicas: 2 }],
      capturedAtUtc: new Date().toISOString()
    }
  }));

  await page.goto("/console/products/kubernetes");
  await expect(page.getByText("READ-ONLY OPERATIONS")).toBeVisible();
  await page.getByLabel("Cluster name").fill("test-cluster");
  await page.getByLabel("Project (optional)").selectOption(projectId);
  await page.getByLabel("Kubernetes API endpoint").fill("https://cluster.example.test:6443");
  await page.getByLabel("Service-account bearer token").fill("initial-test-token");
  await page.getByRole("button", { name: /Register cluster/ }).click();
  await expect(page.getByText("test-cluster", { exact: true })).toBeVisible();

  await page.getByLabel("Replace service-account token").fill("rotated-test-token");
  await page.getByRole("button", { name: "Rotate credential" }).click();
  await expect(page.getByRole("status")).toContainText("Credential rotated");

  await page.getByRole("button", { name: "Test connection" }).click();
  await expect(page.getByRole("status")).toContainText("v1.31.4");
  await page.getByRole("button", { name: "Read inventory" }).click();
  await expect(page.getByRole("heading", { name: "Cluster inventory" })).toBeVisible();
  await expect(page.getByText("node-1")).toBeVisible();
  await expect(page.getByText("default/api")).toBeVisible();
});
