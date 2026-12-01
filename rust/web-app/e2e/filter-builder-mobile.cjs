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
    await page.getByLabel("First filter predicate").selectOption("exactOcc");
    await page.getByLabel("Arguments for first predicate").fill("3,1");
    await page.getByLabel("Add a second predicate").check();
    await page.getByLabel("Second filter predicate").selectOption("hasZeros");
    await page.getByLabel("Negate second predicate").check();
    const expression = await page.getByLabel("Nested filter expression").inputValue();
    assert.equal(expression, "(exactOcc(3,1)) AND (NOT hasZeros)");
    const addConditionLabel = page.locator("label.filter-builder-check").filter({ has: page.getByLabel("Add a second predicate") });
    const target = await addConditionLabel.boundingBox();
    assert.ok(target && target.width >= 40 && target.height >= 40, "builder checkbox should have a phone-sized hit target");
    await page.getByLabel("Add a second predicate").uncheck();
    await page.touchscreen.tap(target.x + target.width / 2, target.y + target.height / 2);
    assert.equal(await page.getByLabel("Add a second predicate").isChecked(), true, "label hit area should toggle by touch");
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
