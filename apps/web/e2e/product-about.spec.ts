import { expect, test } from "@playwright/test";
import { getProductAboutContent } from "../components/product-about";

test("shared About content binds metadata and treats empty fields as absent", async () => {
  expect(getProductAboutContent("This description comes from solution metadata.")).toBe("This description comes from solution metadata.");
  expect(getProductAboutContent("  ")).toBeNull();
  expect(getProductAboutContent()).toBeNull();
});
