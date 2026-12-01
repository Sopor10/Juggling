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
    await page.addInitScript(() => {
      const waiting = { postMessage: (message) => { window.__pwaMessages.push(message); } };
      const registration = {
        waiting,
        installing: null,
        update: async () => {},
        addEventListener: () => {},
      };
      window.__pwaMessages = [];
      window.__pwaPromptCalls = 0;
      Object.defineProperty(navigator, "serviceWorker", {
        configurable: true,
        value: {
          controller: {},
          register: async () => registration,
          addEventListener: () => {},
        },
      });
    });

    const baseUrl = process.env.BASE_URL || "http://127.0.0.1:8088";
    await page.goto(`${baseUrl}/Settings`, { waitUntil: "domcontentloaded" });
    await page.getByRole("heading", { name: "Settings" }).waitFor();
    const status = page.locator(".settings-update-section [role=status]");
    const check = page.getByRole("button", { name: "Check for updates" });
    const checkBounds = await check.boundingBox();
    assert.ok(checkBounds && checkBounds.width >= 44 && checkBounds.height >= 44);
    await check.tap();
    await status.getByText("An update is ready to install.").waitFor();

    const installUpdate = page.getByRole("button", { name: "Install update and reload" });
    await installUpdate.tap();
    await status.getByText("Installing update; the app will reload.").waitFor();
    assert.deepEqual(await page.evaluate(() => window.__pwaMessages), [{ type: "SKIP_WAITING" }]);

    await page.evaluate(() => {
      const event = new Event("beforeinstallprompt", { cancelable: true });
      event.prompt = async () => { window.__pwaPromptCalls += 1; };
      window.dispatchEvent(event);
    });
    const installApp = page.getByRole("button", { name: "Install Siteswap Generator" });
    const installBounds = await installApp.boundingBox();
    assert.ok(installBounds && installBounds.width >= 44 && installBounds.height >= 44);
    await installApp.tap();
    await page.waitForFunction(() => window.__pwaPromptCalls === 1);
    await installApp.waitFor({ state: "detached" });
    assert.deepEqual(errors, []);
    console.log(JSON.stringify({ viewport: "390x844", updateAvailable: true, updateConfirmed: true, installPrompt: true, errors }, null, 2));
  } finally {
    await browser.close();
  }
}

main().catch((error) => {
  console.error(error);
  process.exitCode = 1;
});
