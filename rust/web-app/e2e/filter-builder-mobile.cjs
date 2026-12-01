const assert = require("node:assert/strict");
const { chromium } = require("playwright");

async function main() {
  const browser = await chromium.launch({
    ...(process.env.CHROMIUM_PATH ? { executablePath: process.env.CHROMIUM_PATH } : {}),
    headless: true,
    args: ["--no-sandbox"],
  });
  try {
    const page = await browser.newPage({ viewport: { width: 390, height: 844 }, isMobile: true, hasTouch: true });
    await page.goto(process.env.BASE_URL || "http://127.0.0.1:8088", { waitUntil: "domcontentloaded" });
    await page.getByRole("heading", { name: "Siteswap Generator" }).waitFor();
    const root = page.locator(".filter-builder-root");
    await root.getByLabel("Filter predicate").first().selectOption("exactOcc");
    await root.getByLabel("Filter arguments").first().fill("3,1");
    await root.getByRole("button", { name: "Add nested group" }).tap();
    const nested = root.locator(":scope > .filter-builder-children > .filter-builder-child").nth(1).locator(".filter-builder-group").first();
    await nested.getByLabel("Group operator").selectOption("OR");
    await nested.getByLabel("Negate predicate").check();
    await nested.getByRole("button", { name: "Add predicate" }).tap();
    await nested.getByLabel("Filter predicate").nth(1).selectOption("noZeros");
    await nested.getByRole("button", { name: "Add nested group" }).tap();
    const deeper = nested.locator(":scope > .filter-builder-children > .filter-builder-child").nth(2).locator(".filter-builder-group");
    await deeper.getByLabel("Negate group").check();
    const expression = await page.getByLabel("Nested filter expression").inputValue();
    assert.equal(expression, "(exactOcc(3,1) AND (NOT hasZeros OR noZeros OR NOT (hasZeros)))");
    const addButton = nested.locator(".filter-builder-actions").last().getByRole("button", { name: "Add predicate" });
    await addButton.scrollIntoViewIfNeeded();
    const target = await addButton.boundingBox();
    assert.ok(target && target.width >= 40 && target.height >= 40, "builder action should have a phone-sized hit target");
    await addButton.tap();
    const nestedChildren = nested.locator(":scope > .filter-builder-children > .filter-builder-child");
    assert.equal(await nestedChildren.count(), 4, "touch target should add a condition");
    const fourthNestedCondition = nestedChildren.nth(3);
    assert.equal(await fourthNestedCondition.getByRole("button", { name: "Remove condition 4" }).count(), 1, "touch target should add a condition");
    await fourthNestedCondition.getByRole("button", { name: "Remove condition 4" }).tap();
    assert.equal(await page.getByLabel("Nested filter expression").inputValue(), expression);
    assert.ok(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth), "filter builder should fit phone width");
    await page.getByRole("button", { name: "Generate siteswaps" }).tap();
    await page.waitForFunction(() => document.querySelector(".result-count")?.textContent?.endsWith(" patterns"), null, { timeout: 30000 });
    const rows = await page.locator(".pattern-card").allInnerTexts();
    assert.ok(rows.length > 0);
    assert.ok(rows.every((row) => {
      const notation = row.split("\n")[0];
      return [...notation].filter((digit) => digit === "3").length === 1 && !notation.includes("0");
    }), "composed AND/NOT predicates should filter every result");
    assert.equal(await page.evaluate(() => new URL(location.href).searchParams.get("filter")), expression);
  } finally {
    await browser.close();
  }
}

main().catch((error) => { console.error(error); process.exitCode = 1; });
