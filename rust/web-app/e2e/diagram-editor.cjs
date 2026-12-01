const assert = require("node:assert/strict");
const { chromium } = require("playwright");

async function main() {
  const browser = await chromium.launch({
    ...(process.env.CHROMIUM_PATH ? { executablePath: process.env.CHROMIUM_PATH } : {}),
    headless: true,
    args: ["--no-sandbox"],
  });
  try {
    const page = await browser.newPage({
      viewport: { width: 390, height: 844 },
      deviceScaleFactor: 1,
      isMobile: true,
      hasTouch: true,
    });
    const errors = [];
    page.on("pageerror", (error) => errors.push(error.message));
    await page.goto(`${process.env.BASE_URL || "http://127.0.0.1:8088"}/causal-diagram-editor`, {
      waitUntil: "domcontentloaded",
    });
    await page.getByRole("heading", { name: "Causal diagram editor" }).waitFor();
    const status = page.locator(".diagram-validation");
    assert.match(await status.innerText(), /Valid siteswap · 531/);
    assert.equal(await page.locator(".causal-diagram-svg .diagram-throw-node").count(), 6);
    assert.ok(await page.locator(".causal-diagram-svg .diagram-causal-edge").count() > 0);

    const increase = page.getByRole("button", { name: "Increase throw at beat 1" });
    await increase.scrollIntoViewIfNeeded();
    const target = await increase.boundingBox();
    assert.ok(target && target.width >= 44 && target.height >= 44, "throw edit target should be 44×44 CSS px");
    await increase.tap();
    assert.match(await status.innerText(), /Valid siteswap · 831/);

    const directHeight = page.getByRole("textbox", { name: "Direct throw height" });
    await page.getByRole("combobox", { name: "Select beat to edit" }).selectOption("1");
    await directHeight.fill("6");
    await page.getByRole("button", { name: "Apply" }).tap();
    assert.match(await status.innerText(), /Valid siteswap · 861/);
    await page.getByRole("combobox", { name: "Select beat to edit" }).selectOption("2");
    await directHeight.fill("a");
    await page.getByRole("button", { name: "Apply" }).tap();
    assert.match(await status.innerText(), /Valid siteswap · 86a/);
    await page.getByRole("combobox", { name: "Select beat to edit" }).selectOption("0");
    await directHeight.fill("3");
    await page.getByRole("button", { name: "Apply" }).tap();
    assert.match(await status.innerText(), /Valid siteswap · 86a/);
    assert.match(await page.locator(".diagram-edit-message").last().innerText(), /left unchanged/);

    await page.getByRole("textbox", { name: "Siteswap pattern" }).fill("63");
    assert.match(await status.innerText(), /Invalid siteswap/);
    await page.getByRole("textbox", { name: "Siteswap pattern" }).fill("441");
    assert.match(await status.innerText(), /Valid siteswap · 441/);
    await page.locator("#diagram-juggler-count").selectOption("3");
    const exportUrl = await page.locator('a[download="siteswap.jif"]').getAttribute("href");
    assert.ok(exportUrl?.startsWith("data:application/json;charset=utf-8,"));
    const exported = JSON.parse(decodeURIComponent(exportUrl.split(",", 2)[1]));
    assert.equal(exported.jugglers.length, 3);
    assert.equal(exported.highLevelDescription.description, "441");
    await page.getByRole("textbox", { name: "JIF JSON to import" }).fill(JSON.stringify(exported));
    await page.getByRole("textbox", { name: "Siteswap pattern" }).fill("531");
    await page.getByRole("button", { name: "Import vanilla JIF" }).tap();
    await page.locator(".diagram-jif-tools .diagram-edit-message").getByText("Imported JIF: 441.").waitFor();
    assert.match(await status.innerText(), /Valid siteswap · 441/);
    assert.deepEqual(errors, []);
    console.log(JSON.stringify({ viewport: "390x844", initialThrows: 6, initialEdges: await page.locator(".diagram-causal-edge").count(), updatedPattern: "831", touchTarget: target, invalidInputFeedback: true, jifJugglers: exported.jugglers.length, importedPattern: "441", errors }, null, 2));
  } finally {
    await browser.close();
  }
}

main().catch((error) => {
  console.error(error);
  process.exitCode = 1;
});
