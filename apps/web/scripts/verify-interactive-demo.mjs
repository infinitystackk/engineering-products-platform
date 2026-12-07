import { chromium, expect } from "@playwright/test";
import { randomBytes, createHash } from "node:crypto";
import { readFile, writeFile } from "node:fs/promises";
import { basename } from "node:path";

const [origin, zip, credentialsPath] = process.argv.slice(2);
if (!/^http:\/\/127\.0\.0\.1:\d+$/.test(origin ?? "") || !zip || !credentialsPath)
  throw new Error("Usage: node scripts/verify-interactive-demo.mjs LOCAL_ORIGIN SAMPLE_ZIP PRIVATE_CREDENTIALS_FILE");

const browser = await chromium.launch({ executablePath: chromium.executablePath() });
const accounts = {};
async function register(page, role) {
  const email = `${role}-${randomBytes(5).toString("hex")}@example.test`;
  const password = `Demo-${randomBytes(15).toString("hex")}A7!`;
  await page.goto(`${origin}/account`);
  await page.getByRole("button", { name: "Create account", exact: true }).first().click();
  await page.getByLabel("Email").fill(email);
  await page.getByLabel("Your name").fill(`Demo ${role}`);
  await page.getByLabel("Workspace name").fill(`Demo ${role} workspace`);
  await page.getByLabel("Password").fill(password);
  await page.locator("form").getByRole("button", { name: "Create account" }).click();
  await expect(page.getByRole("heading", { name: "Your account" })).toBeVisible();
  accounts[role] = { email, password };
}

try {
  const seller = await browser.newPage();
  const buyer = await browser.newPage({ viewport: { width: 390, height: 844 }, acceptDownloads: true });
  await register(seller, "seller");
  await register(buyer, "buyer");
  await writeFile(credentialsPath, JSON.stringify(accounts, null, 2), { mode: 0o600, flag: "wx" });

  await buyer.getByRole("button", { name: "Sign out" }).click();
  await buyer.getByLabel("Email").fill(accounts.buyer.email);
  await buyer.getByLabel("Password").fill(accounts.buyer.password);
  await buyer.getByRole("button", { name: "Sign in securely" }).click();
  await expect(buyer.getByRole("heading", { name: "Your account" })).toBeVisible();

  const slug = "terraform-review-kit";
  for (const page of [seller, buyer]) {
    await page.goto(`${origin}/products/${slug}`);
    await expect(page.getByRole("heading", { name: "Terraform Plan Review Kit" })).toBeVisible();
    await expect(page.getByRole("img", { name: /Terraform Plan Review Kit: State, Plan, Review/ })).toBeVisible();
  }
  await buyer.getByRole("button", { name: "Create simulated purchase" }).click();
  await expect(buyer.getByText(/No payment method was used and no money was collected/)).toBeVisible();
  const [download] = await Promise.all([
    buyer.waitForEvent("download"), buyer.getByRole("link", { name: /Download entitled release/ }).click(),
  ]);
  expect(createHash("sha256").update(await readFile(await download.path())).digest("hex"))
    .toBe(createHash("sha256").update(await readFile(zip)).digest("hex"));
  await buyer.goto(`${origin}/account`);
  await expect(buyer.getByText(/Development simulation · no payment collected/)).toBeVisible();
  expect((await seller.request.get(`${origin}/api/commerce/downloads/${slug}`)).status()).toBe(404);
  expect((await seller.request.get(`${origin}/api/marketplace/reviews`)).status()).toBe(403);
  await seller.goto(`${origin}/console/marketplace/products`);
  await seller.getByRole("button", { name: "New product" }).click();
  const draft = `seller-fixture-${randomBytes(4).toString("hex")}`;
  for (const [label, value] of [
    ["Slug", draft], ["Name", "Demo seller ZIP"], ["Category", "devops"],
    ["Summary", "A documentation-only ZIP"], ["Description", "Browser upload acceptance fixture."],
    ["Price (USD)", "12.99"], ["Currency", "USD"],
  ]) await seller.getByLabel(label, { exact: true }).fill(value);
  await seller.getByRole("button", { name: "Create private draft" }).click();
  await expect(seller.getByRole("heading", { name: "Upload a version" })).toBeVisible();
  await seller.getByLabel("Semantic version").fill("1.0.0");
  await seller.getByLabel("Product ZIP").setInputFiles(zip);
  await seller.getByRole("button", { name: "Validate and upload" }).click();
  await seller.getByRole("button", { name: "Submit for review" }).click();
  await expect(seller.getByText(/submitted to private review/)).toBeVisible();
  await buyer.goto(`${origin}/products/${draft}`);
  await expect(buyer.getByRole("heading", { name: "Product not found" })).toBeVisible();
  console.log(`Verified browser registration, login, checkout, history, digest and isolation for ${basename(zip)}`);
} finally {
  await browser.close();
}
