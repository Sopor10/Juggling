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
    await page.goto(`${baseUrl}/siteswap-lab`, { waitUntil: "domcontentloaded", timeout: 30000 });
    await page.getByRole("heading", { name: "Siteswap Lab" }).waitFor({ timeout: 15000 });
    await page.getByRole("button", { name: "Two-person passing" }).tap();

    const passingEditor = page.getByRole("region", { name: "Edit two-person passing pattern" });
    await passingEditor.waitFor();
    assert.equal(await passingEditor.locator(".lab-passing-person").count(), 2);
    assert.match(await page.getByRole("status").innerText(), /^Valid passing pattern/);
    assert.equal(await page.getByText("Lands on beat 1 with B").count(), 1);
    assert.equal(await page.getByText("Lands on beat 1 with A").count(), 1);

    const increase = page.getByRole("button", { name: "Increase A throw at beat 1" });
    const control = await increase.boundingBox();
    assert.ok(control && control.width >= 44 && control.height >= 44, `passing throw control was ${control?.width}x${control?.height}`);
    await increase.tap();
    await page.getByRole("alert").waitFor();
    assert.match(await page.getByRole("alert").innerText(), /collision/i);

    await page.getByRole("button", { name: "Decrease A throw at beat 1" }).tap();
    await page.getByRole("status").filter({ hasText: "Valid passing pattern" }).waitFor();

    await page.getByRole("button", { name: "Add beat" }).tap();
    assert.equal(await passingEditor.locator(".lab-passing-person").nth(0).locator(".lab-beat-card").count(), 4);
    assert.equal(await passingEditor.locator(".lab-passing-person").nth(1).locator(".lab-beat-card").count(), 4);
    await page.getByRole("button", { name: "Remove last beat" }).tap();
    assert.equal(await passingEditor.locator(".lab-passing-person").nth(0).locator(".lab-beat-card").count(), 3);

    assert.deepEqual(errors, [], "page should have no console or runtime errors");
    console.log(JSON.stringify({ viewport: "390x844", people: 2, initialValid: true, invalidLandingFeedback: true, periodAfterAddRemove: 3, control, errors }, null, 2));
  } finally {
    await browser.close();
  }
}

main().catch((error) => {
  console.error(error);
  process.exitCode = 1;
});
