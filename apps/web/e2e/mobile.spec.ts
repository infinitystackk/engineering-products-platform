import { expect, test } from "@playwright/test";

test("mobile product discovery keeps navigation, search, and filters usable", async ({ page }) => {
  await page.goto("/console/products");
  await expect(page.getByRole("textbox", { name: "Search products and capabilities" })).toBeVisible();
  await page.getByRole("textbox", { name: "Search products and capabilities" }).fill("MLOps");
  await expect(page.getByRole("heading", { name: "AI & Data" })).toBeVisible();
  await expect(page.getByRole("heading", { name: "LLMOps" })).toHaveCount(0);
  await page.getByRole("textbox", { name: "Search products and capabilities" }).fill("");
  await page.getByRole("combobox", { name: "Category" }).selectOption("Delivery");
  await expect(page.getByRole("heading", { name: "DevOps" })).toBeVisible();
  await expect.poll(() => page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth)).toBe(true);

  await page.goto("/catalogue");
  await expect(page.getByRole("navigation", { name: "Main navigation" }).getByRole("link", { name: "Catalogue" })).toBeVisible();
  await expect.poll(() => page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth)).toBe(true);
});
