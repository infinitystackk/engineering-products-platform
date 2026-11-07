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
