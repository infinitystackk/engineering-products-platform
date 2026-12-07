import assert from "node:assert/strict";
import { execFileSync } from "node:child_process";
import { createHash, randomBytes } from "node:crypto";
import { readFile, stat, writeFile } from "node:fs/promises";
import { basename, dirname, join } from "node:path";
import { fileURLToPath } from "node:url";
import { chromium, expect } from "@playwright/test";

const [origin, directory, zip, credentialsFile] = process.argv.slice(2);
assert.match(origin, /^http:\/\/127\.0\.0\.1:[0-9]{1,5}$/);
assert.match(basename(directory), /^epp-package-preview\./);
assert((await stat(join(directory, ".package-preview"))).isFile());
assert.equal(origin, "http://127.0.0.1:" + (await readFile(join(directory, "web-port"), "utf8")).trim());
const credentials = JSON.parse(await readFile(credentialsFile, "utf8"));
assert.equal(new Set(Object.values(credentials).map(actor => actor.email)).size, 4);
const reviewedPackage = process.env.EPP_REVIEWED_INFRASTRUCTURE_ZIP;
const listing = reviewedPackage
  ? JSON.parse(await readFile(join(dirname(reviewedPackage), "marketplace-listing.json"), "utf8"))
  : null;
const digest = createHash("sha256").update(await readFile(zip)).digest("hex");
if (listing) {
  assert.equal(listing.file, basename(reviewedPackage));
  assert.equal(listing.sha256, digest);
  assert.match(listing.version, /^\d+\.\d+\.\d+$/);
}
const browser = await chromium.launch(process.env.EPP_CHROMIUM ? { executablePath: process.env.EPP_CHROMIUM } : {});
try {
  async function login(role) {
    const page = await browser.newPage({ acceptDownloads: true });
    await page.goto(origin + "/account");
    await page.getByLabel("Email").fill(credentials[role].email);
    await page.getByLabel("Password").fill(credentials[role].password);
    await page.getByRole("button", { name: "Sign in securely" }).click();
    await expect(page.getByRole("heading", { name: "Your account" })).toBeVisible();
    return page;
  }
  const seller = await login("seller");
  const reviewer = await login("reviewer");
  const publisher = await login("publisher");
  const buyer = await login("buyer");
  const reviews = origin + "/api/marketplace/reviews";

  async function submit(label) {
    const isInfrastructure = Boolean(reviewedPackage) && label === "approved";
    const slug = isInfrastructure ? "azure-infrastructure-automation" : "preview-" + randomBytes(6).toString("hex");
    const name = isInfrastructure ? "Azure Infrastructure Automation" : `Isolated publication ${label} ${slug}`;
    await seller.goto(origin + "/console/marketplace/products");
    await seller.getByRole("button", { name: "New product" }).click();
    for (const [field, value] of [["Slug", slug], ["Name", name], ["Category", "devops"],
      ["Summary", isInfrastructure ? listing.summary : "Reviewed documentation fixture"],
      ["Description", isInfrastructure ? listing.limitations : "Local reviewed ZIP acceptance."],
      ["Price (USD)", "12.99"], ["Currency", "USD"]]) {
      await seller.getByLabel(field, { exact: true }).fill(value);
    }
    await seller.getByRole("button", { name: "Create private draft" }).click();
    await expect(seller.getByRole("heading", { name: "Upload a version" })).toBeVisible();
    await seller.getByLabel("Semantic version").fill(isInfrastructure ? listing.version : "1.0.0");
    await seller.getByLabel("Product ZIP").setInputFiles(zip);
    await seller.getByRole("button", { name: "Validate and upload" }).click();
    await seller.getByRole("button", { name: "Submit for review" }).click();
    await expect(seller.getByText(/submitted to private review/)).toBeVisible();
    const queue = await reviewer.request.get(reviews);
    assert.equal(queue.status(), 200);
    const candidate = (await queue.json()).find(item => item.slug === slug);
    assert.equal(candidate.sha256, digest);
    assert.equal((await buyer.request.get(origin + "/api/catalogue/products/" + slug)).status(), 404);
    assert.equal((await seller.request.post(`${reviews}/${candidate.releaseId}/approve`, { data: {} })).status(), 403);
    assert.equal((await publisher.request.post(`${reviews}/${candidate.releaseId}/publish`, { data: {} })).status(), 409);
    return { ...candidate, slug, name };
  }

  const accepted = await submit("approved");
  const rejected = await submit("rejected");
  execFileSync("python3", [fileURLToPath(new URL("../../../scripts/demo/record-release-evidence.py", import.meta.url)),
    directory, accepted.releaseId, ...(reviewedPackage ? ["--reviewed-package", reviewedPackage] : [])], { stdio: "pipe" });
  async function review(item, decision) {
    await reviewer.goto(origin + "/console/marketplace/reviews");
    await reviewer.getByRole("button", { name: new RegExp(item.slug) }).click();
    if (decision === "Approve") await expect(reviewer.getByText("Passed", { exact: true }).first()).toBeVisible();
    await reviewer.getByLabel("Review note").fill("Independent browser acceptance review.");
    const response = reviewer.waitForResponse(res => res.url().endsWith("/" + decision.toLowerCase()) && res.request().method() === "POST");
    await reviewer.getByRole("button", { name: decision, exact: true }).click();
    assert.equal((await response).status(), 200);
  }
  await review(rejected, "Reject");
  await review(accepted, "Approve");
  assert.equal((await publisher.request.post(`${reviews}/${rejected.releaseId}/publish`, { data: {} })).status(), 409);
  assert.match(accepted.releaseId, /^[a-f0-9-]{36}$/);
  const stagedPath = join(directory, "validated", accepted.releaseId.replaceAll("-", "") + ".zip");
  const stagedBytes = await readFile(stagedPath);
  assert.equal(createHash("sha256").update(stagedBytes).digest("hex"), digest);
  try {
    await writeFile(stagedPath, Buffer.concat([stagedBytes, Buffer.from("tampered")]));
    assert.equal((await publisher.request.post(`${reviews}/${accepted.releaseId}/publish`, { data: {} })).status(), 409);
  } finally {
    await writeFile(stagedPath, stagedBytes);
  }
  await publisher.goto(origin + "/console/marketplace/publication");
  const entry = publisher.locator("li").filter({ has: publisher.getByRole("heading", { name: new RegExp(accepted.name) }) });
  await expect(entry.getByText(digest, { exact: true })).toBeVisible();
  publisher.once("dialog", dialog => dialog.accept());
  await entry.getByRole("button", { name: "Publish approved release" }).click();
  await expect(publisher.getByText("Release published.", { exact: true })).toBeVisible();
  const history = await reviewer.request.get(`${reviews}/${accepted.releaseId}/history`);
  assert.equal(history.status(), 200);
  assert.deepEqual((await history.json()).map(item => item.action).sort(), ["approved", "published"]);
  assert.equal((await buyer.request.get(origin + "/api/catalogue/products/" + rejected.slug)).status(), 404);
  assert.equal((await buyer.request.get(origin + "/api/commerce/downloads/" + accepted.slug)).status(), 404);
  await buyer.goto(origin + "/products/" + accepted.slug);
  await expect(buyer.getByText("v" + (listing?.version ?? "1.0.0"), { exact: true })).toBeVisible();
  await expect(buyer.getByText(digest, { exact: true })).toBeVisible();
  if (reviewedPackage) {
    await expect(buyer.getByText("Cloud provider", { exact: true })).toBeVisible();
    await expect(buyer.getByText("Azure", { exact: true })).toBeVisible();
  }
  await buyer.getByRole("button", { name: "Create simulated purchase" }).click();
  const [download] = await Promise.all([buyer.waitForEvent("download"), buyer.getByRole("link", { name: /Download entitled release/ }).click()]);
  assert.equal(createHash("sha256").update(await readFile(await download.path())).digest("hex"), digest);
  console.log(JSON.stringify({ passed: true, mode: "isolated-browser", scan: "ClamAV", changedArtifactDenied: true, actions: ["submit", "reject", "approve", "publish", "purchase", "download"], sha256: digest }));
} finally {
  await browser.close();
}
