import assert from "node:assert/strict";
import { createHash, randomBytes } from "node:crypto";
import { readFile, stat } from "node:fs/promises";
import { basename, join } from "node:path";
import { chromium, expect } from "@playwright/test";

const [origin, directory, inventoryPath] = process.argv.slice(2);
assert.match(origin, /^http:\/\/127\.0\.0\.1:[0-9]{1,5}$/);
assert.match(basename(directory), /^epp-package-preview\./);
assert((await stat(join(directory, ".package-preview"))).isFile());
assert.equal(origin, "http://127.0.0.1:" + (await readFile(join(directory, "web-port"), "utf8")).trim());
const products = JSON.parse(await readFile(inventoryPath, "utf8"));
assert.equal(products.length, 10);
assert.equal(new Set(products.map(({ slug }) => slug)).size, 10);
const browser = await chromium.launch(process.env.EPP_CHROMIUM ? { executablePath: process.env.EPP_CHROMIUM } : {});
try {
  const page = await browser.newPage({ acceptDownloads: true });
  const email = `launch-${randomBytes(8).toString("hex")}@example.test`;
  const password = randomBytes(24).toString("base64url") + "A7!";
  await page.goto(origin + "/products");
  await expect(page.getByRole("heading", { level: 1 })).toBeVisible();
  await page.goto(origin + "/account");
  await page.getByRole("group", { name: "Account action" }).getByRole("button", { name: "Create account" }).click();
  await page.getByLabel("Email").fill(email);
  await page.getByLabel("Your name").fill("Isolated browser buyer");
  await page.getByLabel("Workspace name").fill("Browser acceptance");
  await page.getByLabel("Password").fill(password);
  await page.getByRole("button", { name: "Create account", exact: true }).last().click();
  await expect(page.getByRole("heading", { name: "Your account" })).toBeVisible({ timeout: 20000 });
  await page.getByRole("button", { name: "Sign out" }).click();
  await expect(page.getByRole("button", { name: "Sign in securely" })).toBeVisible();
  await page.getByLabel("Email").fill(email);
  await page.getByLabel("Password").fill(password);
  await page.getByRole("button", { name: "Sign in securely" }).click();
  await expect(page.getByRole("heading", { name: "Your account" })).toBeVisible();
  const checks = [];
  for (const { slug, sha256, version } of products) {
    assert.match(slug, /^[a-z0-9]+(?:-[a-z0-9]+)*$/);
    const access = `${origin}/api/commerce/downloads/${slug}`;
    assert.equal((await page.request.get(access)).status(), 404);
    await page.goto(`${origin}/products/${slug}`);
    await expect(page.getByText(`v${version}`, { exact: true })).toBeVisible();
    await expect(page.getByText(sha256, { exact: true })).toBeVisible();
    await page.getByRole("button", { name: "Create simulated purchase" }).click();
    const link = page.getByRole("link", { name: /Download entitled release/ });
    await expect(link).toBeVisible();
    const [download] = await Promise.all([page.waitForEvent("download"), link.click()]);
    const stream = await download.createReadStream();
    const hash = createHash("sha256");
    for await (const chunk of stream) hash.update(chunk);
    assert.equal(hash.digest("hex"), sha256);
    assert.equal((await page.request.post(`${origin}/api/commerce/purchases/${slug}`, { data: {} })).status(), 409);
    checks.push({ slug, version, verifiedDownload: true });
  }
  await page.goto(origin + "/account#purchase-history");
  await expect(page.locator("#purchase-history").getByRole("link", { name: /Download/ })).toHaveCount(products.length);
  await page.getByRole("button", { name: "Sign out" }).click();
  await expect(page.getByRole("button", { name: "Sign in securely" })).toBeVisible();
  assert.equal((await page.request.get(`${origin}/api/commerce/downloads/${products[0].slug}`)).status(), 401);
  console.log(JSON.stringify({ mode: "isolated-playwright-browser", passed: true, products: checks }, null, 2));
} finally {
  await browser.close();
}
