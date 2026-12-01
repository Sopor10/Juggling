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
    page.on("console", (message) => {
      if (message.type() === "error") errors.push(message.text());
    });

    const baseUrl = process.env.BASE_URL || "http://127.0.0.1:8088";
    await page.goto(`${baseUrl}/details?s=531`, { waitUntil: "domcontentloaded", timeout: 30000 });
    await page.getByRole("heading", { name: "Siteswap details" }).waitFor({ timeout: 15000 });

    const preview = page.getByRole("region", { name: "Siteswap animation" });
    await preview.waitFor();
    assert.equal(await preview.locator("svg[role=img]").getAttribute("aria-label"), "Siteswap animation for 531");
    assert.ok(await preview.locator(".details-animation-ball").count() > 0, "current frame should show airborne objects");

    const play = page.getByRole("button", { name: "Play animation" });
    const playBox = await play.boundingBox();
    assert.ok(playBox && playBox.width >= 44 && playBox.height >= 44, `play control was ${playBox?.width}x${playBox?.height}`);
    const initialTime = await preview.locator("[aria-live]").innerText();
    await play.tap();
    await page.getByRole("button", { name: "Pause animation" }).waitFor();
    await page.waitForFunction((initial) => {
      const current = document.querySelector(".details-animation-heading [aria-live]")?.textContent;
      return current && current !== initial;
    }, initialTime, { timeout: 3000 });
    await page.getByRole("button", { name: "Pause animation" }).tap();
    const pausedAt = await preview.locator("[aria-live]").innerText();
    await page.waitForTimeout(500);
    assert.equal(await preview.locator("[aria-live]").innerText(), pausedAt, "pause should hold the frame");

    await page.getByRole("button", { name: "Next animation step" }).tap();
    const steppedAt = await preview.locator("[aria-live]").innerText();
    assert.notEqual(steppedAt, pausedAt, "native next button should advance one animation step");
    await page.getByRole("button", { name: "Restart animation" }).tap();
    assert.match(await preview.locator("[aria-live]").innerText(), /^Beat 1 · quarter-step 1 of 4$/);

    const timeline = page.getByRole("slider", { name: "Animation timeline" });
    const timelineBox = await timeline.boundingBox();
    assert.ok(timelineBox && timelineBox.height >= 40, `timeline was ${timelineBox?.width}x${timelineBox?.height}`);
    await timeline.focus();
    await timeline.press("ArrowRight");
    assert.match(await preview.locator("[aria-live]").innerText(), /^Beat 1 · quarter-step 2 of 4$/);
    assert.deepEqual(errors, [], "page should have no console or runtime errors");

    console.log(JSON.stringify({ viewport: "390x844", notation: "531", playPause: true, restart: true, keyboardTimeline: true, playControl: playBox, errors }, null, 2));
  } finally {
    await browser.close();
  }
}

main().catch((error) => {
  console.error(error);
  process.exitCode = 1;
});
