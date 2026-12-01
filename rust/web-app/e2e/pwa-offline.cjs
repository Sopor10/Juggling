const assert = require("node:assert/strict");
const { chromium } = require("playwright");

async function main() {
  const browser = await chromium.launch({
    ...(process.env.CHROMIUM_PATH ? { executablePath: process.env.CHROMIUM_PATH } : {}),
    headless: true,
    args: ["--no-sandbox"],
  });
  try {
    const context = await browser.newContext({
      viewport: { width: 390, height: 844 },
      deviceScaleFactor: 1,
      isMobile: true,
      hasTouch: true,
    });
    const page = await context.newPage();
    const errors = [];
    page.on("pageerror", (error) => errors.push(error.message));
    page.on("console", (message) => {
      if (message.type() === "error") errors.push(message.text());
    });

    const baseUrl = process.env.BASE_URL || "http://127.0.0.1:8088";
    await page.goto(`${baseUrl}/`, { waitUntil: "domcontentloaded", timeout: 30000 });
    await page.getByRole("heading", { name: "Siteswap Generator" }).waitFor({ timeout: 15000 });
    await page.waitForFunction(async () => {
      if (!("serviceWorker" in navigator)) return false;
      const registration = await navigator.serviceWorker.ready;
      return registration.active !== null && navigator.serviceWorker.controller !== null;
    }, null, { timeout: 15000 });

    // Reload once under service-worker control so the app shell and all Rust
    // runtime assets are fetched through the worker's cacheable fetch handler.
    await page.reload({ waitUntil: "domcontentloaded" });
    await page.getByRole("heading", { name: "Siteswap Generator" }).waitFor({ timeout: 15000 });
    await page.getByRole("button", { name: "Generate siteswaps" }).tap();
    await page.waitForFunction(
      () => document.querySelector(".result-count")?.textContent?.endsWith(" patterns"),
      null,
      { timeout: 30000 },
    );
    const onlinePatternCount = await page.locator(".pattern-card").count();
    assert.ok(onlinePatternCount > 0, "online generator should warm the Rust worker assets");

    const cachedPaths = await page.evaluate(async () => {
      const cache = await caches.open("siteswap-rust-shell-v1");
      return (await cache.keys()).map((request) => new URL(request.url).pathname);
    });
    assert.ok(cachedPaths.includes("/index.html"), "offline navigation fallback should be cached");
    assert.ok(cachedPaths.some((path) => path.endsWith("siteswaps_generator_bg.wasm")), "Rust generator WASM should be cached after online generation");
    assert.ok(cachedPaths.some((path) => path.endsWith("rustWorker.js")), "Rust worker entry should be cached after online generation");

    await context.setOffline(true);
    await page.goto(`${baseUrl}/details?s=531`, { waitUntil: "domcontentloaded", timeout: 15000 });
    await page.getByRole("heading", { name: "Siteswap details" }).waitFor({ timeout: 15000 });
    const offlineDetailsRows = await page.locator(".details-table tbody tr").count();
    assert.ok(offlineDetailsRows > 0, "deep-link navigation should render from the cached shell while offline");

    await page.goto(`${baseUrl}/`, { waitUntil: "domcontentloaded", timeout: 15000 });
    await page.getByRole("heading", { name: "Siteswap Generator" }).waitFor({ timeout: 15000 });
    await page.getByRole("button", { name: "Generate siteswaps" }).tap();
    await page.waitForFunction(
      () => document.querySelector(".result-count")?.textContent?.endsWith(" patterns"),
      null,
      { timeout: 30000 },
    );
    const offlinePatternCount = await page.locator(".pattern-card").count();
    assert.ok(offlinePatternCount > 0, "Rust siteswap generation should work offline after warmup");
    assert.deepEqual(errors, [], "offline route and generation should not produce browser errors");

    console.log(JSON.stringify({
      viewport: "390x844",
      cachedRuntime: cachedPaths.filter((path) => path.endsWith(".wasm") || path.endsWith("rustWorker.js")),
      offlineDetailsRows,
      onlinePatternCount,
      offlinePatternCount,
      errors,
    }, null, 2));
  } finally {
    await browser.close();
  }
}

main().catch((error) => {
  console.error(error);
  process.exitCode = 1;
});
