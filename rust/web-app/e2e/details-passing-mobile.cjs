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
    await page.goto(`${process.env.BASE_URL || "http://127.0.0.1:8088"}/details?s=531&n=2`, {
      waitUntil: "domcontentloaded",
    });
    await page.getByRole("heading", { name: "Siteswap details" }).waitFor();
    assert.equal(await page.getByRole("group", { name: "Number of jugglers" }).innerText(), "2 jugglers\n−\n+");
    assert.equal(await page.getByRole("heading", { name: "Local pattern for each juggler" }).count(), 1);
    const rows = page.locator(".details-jugglers li");
    assert.equal(await rows.count(), 2);
    assert.match(await rows.nth(0).innerText(), /A\s+2\.5 0\.5 1\.5\s+1\.50 objects on average/);
    assert.match(await rows.nth(1).innerText(), /B\s+1\.5 2\.5 0\.5\s+1\.50 objects on average/);
    const fewer = page.getByRole("link", { name: "Fewer jugglers" });
    const more = page.getByRole("link", { name: "More jugglers" });
    const fewerBox = await fewer.boundingBox();
    const moreBox = await more.boundingBox();
    assert.ok(fewerBox && fewerBox.width >= 44 && fewerBox.height >= 44);
    assert.ok(moreBox && moreBox.width >= 44 && moreBox.height >= 44);
    await more.tap();
    await page.waitForURL(/details\?s=531&n=3/);
    assert.equal(await page.locator(".details-jugglers li").count(), 3);
    await page.getByRole("link", { name: "Fewer jugglers" }).tap();
    await page.waitForURL(/details\?s=531&n=2/);
    assert.deepEqual(errors, []);
    console.log(JSON.stringify({ viewport: "390x844", notation: "531", jugglers: 2, localPatterns: await rows.allInnerTexts(), touchTargets: [fewerBox, moreBox], errors }, null, 2));
  } finally {
    await browser.close();
  }
}

main().catch((error) => {
  console.error(error);
  process.exitCode = 1;
});
