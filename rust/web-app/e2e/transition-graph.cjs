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
      isMobile: true,
      hasTouch: true,
    });
    const errors = [];
    page.on("pageerror", (error) => errors.push(error.message));
    const baseUrl = process.env.BASE_URL || "http://127.0.0.1:8088";
    await page.goto(`${baseUrl}/transitionGraph`, { waitUntil: "domcontentloaded" });
    await page.getByRole("heading", { name: "Transition graph" }).waitFor();
    await page.getByLabel("Siteswaps, comma separated").fill("531,414");
    await page.getByLabel("Maximum transition length").selectOption("3");
    await page.getByRole("button", { name: "Generate graph" }).tap();
    await page.getByRole("heading", { name: "Generated graph" }).waitFor();

    assert.equal(await page.locator(".transition-node").count(), 2);
    const transitionCount = await page.locator(".transition-edge").count();
    assert.ok(transitionCount > 0);
    assert.ok(await page.getByRole("list", { name: "Transitions" }).getByRole("listitem").count() > 0);
    assert.ok(await page.getByRole("region", { name: "Transition graph visualization" }).getAttribute("tabindex"));
    assert.match(page.url(), /siteswaps=531,414&length=3/);
    assert.deepEqual(errors, []);

    await page.reload({ waitUntil: "domcontentloaded" });
    await page.getByRole("heading", { name: "Transition graph" }).waitFor();
    assert.equal(await page.getByLabel("Siteswaps, comma separated").inputValue(), "531,414");
    assert.equal(await page.getByLabel("Maximum transition length").inputValue(), "3");

    await page.getByLabel("Siteswaps, comma separated").fill("43");
    await page.getByRole("button", { name: "Generate graph" }).tap();
    await page.getByRole("status").getByText("not a valid siteswap").waitFor();
    assert.equal(await page.locator(".transition-node").count(), 0);
    console.log(JSON.stringify({ viewport: "390x844", nodes: 2, transitions: transitionCount, errors }, null, 2));
  } finally {
    await browser.close();
  }
}

main().catch((error) => {
  console.error(error);
  process.exitCode = 1;
});
