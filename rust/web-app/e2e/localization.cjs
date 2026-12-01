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
    page.on("console", (message) => {
      if (message.type() === "error") errors.push(message.text());
    });
    const baseUrl = process.env.BASE_URL || "http://127.0.0.1:8088";
    await page.goto(`${baseUrl}/Settings`, { waitUntil: "domcontentloaded" });
    await page.getByRole("heading", { name: "Settings" }).waitFor();
    await page.getByLabel("Language").selectOption("de");
    await page.getByRole("button", { name: "Einstellungen speichern" }).tap();
    await page.getByRole("status").getByText("Einstellungen wurden auf diesem Gerät gespeichert.").waitFor();
    assert.equal(await page.locator("html").getAttribute("lang"), "de");

    await page.getByRole("button", { name: "Navigation umschalten" }).tap();
    await page.getByRole("link", { name: "Generator", exact: true }).tap();
    await page.getByRole("heading", { name: "Siteswap-Generator" }).waitFor();
    await page.getByLabel("Anzahl der Jongleure").waitFor();
    await page.getByRole("button", { name: "Navigation umschalten" }).tap();
    await page.getByRole("link", { name: "Übergangsgraph" }).waitFor();

    await page.getByRole("link", { name: "Einstellungen" }).tap();
    await page.getByLabel("Sprache").selectOption("en");
    await page.getByRole("button", { name: "Save settings" }).tap();
    await page.getByRole("status").getByText("Settings saved on this device.").waitFor();
    assert.equal(await page.locator("html").getAttribute("lang"), "en");
    assert.deepEqual(errors, []);
    console.log(JSON.stringify({ viewport: "390x844", germanWizardHeading: "Siteswap-Generator", languagePersisted: true, errors }, null, 2));
  } finally {
    await browser.close();
  }
}

main().catch((error) => {
  console.error(error);
  process.exitCode = 1;
});
