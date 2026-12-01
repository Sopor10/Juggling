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
    await page.goto(`${baseUrl}/`, { waitUntil: "domcontentloaded", timeout: 30000 });
    await page.getByRole("heading", { name: "Siteswap Generator" }).waitFor({ timeout: 15000 });

    const helpButton = page.getByRole("button", { name: "About the generator" });
    assert.equal(await helpButton.getAttribute("aria-expanded"), "false");
    await helpButton.tap();
    assert.equal(await helpButton.getAttribute("aria-expanded"), "true");
    await page.getByText("Choose a period, club range, and allowed throw heights.").waitFor();
    await helpButton.tap();
    assert.equal(await helpButton.getAttribute("aria-expanded"), "false");

    const chip = page.getByRole("button", { name: "Allow throw 0" });
    const initialPressed = await chip.getAttribute("aria-pressed");
    const box = await chip.boundingBox();
    assert.ok(box, "throw chip should be visible");
    await page.touchscreen.tap(box.x + box.width / 2, box.y + box.height / 2);
    const afterTap = await chip.getAttribute("aria-pressed");
    await page.touchscreen.tap(box.x + box.width / 2, box.y + box.height / 2);
    const restored = await chip.getAttribute("aria-pressed");

    await page.getByLabel("Required throw height").selectOption("3");
    await page.getByLabel("Minimum throw occurrences").fill("1");
    await page.getByRole("button", { name: "Generate siteswaps" }).tap();
    await page.waitForFunction(() => document.querySelector(".result-count")?.textContent?.endsWith(" patterns"), null, { timeout: 30000 });
    const summary = await page.locator(".results-header").innerText();
    const resultRows = await page.locator(".pattern-card").count();

    assert.equal(initialPressed, "false");
    assert.equal(afterTap, "true");
    assert.equal(restored, "false");
    assert.ok(box.width >= 40 && box.height >= 40, `chip was ${box.width}x${box.height}`);
    assert.ok(resultRows > 0, "Rust worker should return generated patterns");
    assert.ok((await page.locator(".pattern-card").allInnerTexts()).every((row) => row.includes("3")), "min occurrence filter should require throw 3");
    assert.match(await page.evaluate(() => location.search), /jugglers=2/);
    assert.match(await page.evaluate(() => location.search), /requiredThrow=3/);

    const filterExpression = "exactOcc(3,1) AND NOT hasZeros";
    await page.getByLabel("Nested filter expression").fill(filterExpression);
    await page.getByRole("button", { name: "Generate siteswaps" }).tap();
    await page.waitForFunction(() => document.querySelector(".result-count")?.textContent?.endsWith(" patterns"), null, { timeout: 30000 });
    const advancedRows = await page.locator(".pattern-card").allInnerTexts();
    assert.ok(advancedRows.length > 0, "nested filter expression should produce matching patterns");
    assert.ok(advancedRows.every((row) => {
      const notation = row.split("\n")[0];
      return [...notation].filter((digit) => digit === "3").length === 1 && !notation.includes("0");
    }), "nested AND/NOT filter should be applied to every result");
    assert.equal(await page.evaluate(() => new URL(location.href).searchParams.get("filter")), filterExpression);
    await page.getByLabel("Nested filter expression").fill("unknownFilter(2)");
    await page.getByRole("button", { name: "Generate siteswaps" }).tap();
    await page.getByRole("alert").waitFor();
    await page.locator(".pattern-card a").first().tap();
    await page.getByRole("heading", { name: "Siteswap details" }).waitFor({ timeout: 5000 });
    const detailRows = await page.locator(".details-table tbody tr").count();
    assert.ok(detailRows > 0, "generated detail link should render beat analysis");

    await page.evaluate(() => localStorage.setItem("settings", JSON.stringify({
      showThrowNames: true,
      maxHeight: 13,
      throwDisplayMode: "Global",
      showPassDestinations: false,
      showThrowingHands: true,
      culture: "en",
    })));
    await page.goto(`${baseUrl}/Settings`, { waitUntil: "domcontentloaded" });
    const maxHeight = page.getByLabel("Maximum throw height (1–50)");
    await maxHeight.fill("19");
    await page.getByLabel("Show throw names").uncheck();
    await page.getByRole("button", { name: "Save settings" }).tap();
    await page.getByRole("status").getByText("Settings saved on this device.").waitFor();
    await page.reload({ waitUntil: "networkidle" });
    assert.equal(await page.getByLabel("Maximum throw height (1–50)").inputValue(), "19");
    assert.equal(await page.getByLabel("Show throw names").isChecked(), false);
    assert.equal(await page.getByLabel("Show throwing hands").isChecked(), true);
    assert.equal(await page.evaluate(() => JSON.parse(localStorage.getItem("settings")).showThrowingHands), true);
    const settingsPersisted = {
      maxHeight: await page.getByLabel("Maximum throw height (1–50)").inputValue(),
      showThrowNames: await page.getByLabel("Show throw names").isChecked(),
      showThrowingHands: await page.evaluate(() => JSON.parse(localStorage.getItem("settings")).showThrowingHands),
    };

    await page.goto(`${baseUrl}/details?s=531`, { waitUntil: "domcontentloaded" });
    await page.getByRole("heading", { name: "Siteswap details" }).waitFor();
    assert.equal(await page.locator(".details-table thead").getByText("Hand").count(), 1);
    assert.deepEqual(await page.locator(".details-table tbody tr td:nth-child(3)").allInnerTexts(), ["Right", "Left", "Right"]);

    await page.goto(`${baseUrl}/siteswap-lab`, { waitUntil: "domcontentloaded" });
    await page.getByRole("heading", { name: "Siteswap Lab" }).waitFor();
    assert.equal(await page.getByRole("status").innerText(), "Valid siteswap");
    const increaseThrow = page.getByRole("button", { name: "Increase throw at beat 1" });
    const beatControl = await increaseThrow.boundingBox();
    assert.ok(beatControl && beatControl.width >= 44 && beatControl.height >= 44, "lab throw control should be at least 44x44 CSS px");
    await increaseThrow.tap();
    assert.equal(await page.getByRole("status").innerText(), "Landing collision");
    assert.equal(await page.locator(".lab-notation").innerText(), "631");
    await page.getByRole("button", { name: "Add beat" }).tap();
    assert.equal(await page.locator(".lab-beat-card").count(), 4);
    const labPattern = await page.locator(".lab-notation").innerText();
    const labBeats = await page.locator(".lab-beat-card").count();

    await page.goto(`${baseUrl}/feeding`, { waitUntil: "domcontentloaded" });
    await page.getByRole("heading", { name: "Feeding" }).waitFor();
    const passButton = page.getByRole("button", { name: "Assign beat 1 to Fedee B1" });
    await passButton.scrollIntoViewIfNeeded();
    const passTarget = await passButton.boundingBox();
    assert.ok(passTarget && passTarget.width >= 44 && passTarget.height >= 44, "feeding assignment target should be at least 44x44 CSS px");
    await page.getByRole("button", { name: "Assign beat 1 to Fedee B1" }).tap();
    await page.getByRole("button", { name: "Assign beat 2 to Fedee B2" }).tap();
    assert.match(await page.locator(".feeding-preview").innerText(), /Assignments complete: both fedees receive passes\./);
    await page.getByRole("button", { name: "Generate fedee patterns" }).tap();
    await page.getByText("Both fedee patterns satisfy the assigned feeder interface.").waitFor();
    const combinedDiagram = page.getByRole("heading", { name: "Combined passing diagram" });
    await combinedDiagram.waitFor();
    const diagramRegion = page.getByRole("region", { name: "Combined feed diagram, scroll horizontally" });
    const diagramRegionBox = await diagramRegion.boundingBox();
    assert.ok(diagramRegionBox && diagramRegionBox.width >= 300, "combined feed diagram should fit the phone viewport");
    const feedDiagram = page.locator(".feeding-diagram-svg");
    assert.ok(await feedDiagram.locator(".feeding-diagram-throw-node").count() > 0, "combined diagram should render throws");
    assert.ok(await feedDiagram.locator(".feeding-diagram-causal-edge").count() > 0, "combined diagram should render causal connections");
    const fedeeRows = await page.locator(".feeding-preview-row").allInnerTexts();
    assert.equal(fedeeRows.length, 3, "preview should show feeder A and both generated fedees");
    assert.ok(fedeeRows.some((row) => /^B1 \(fedee\)\n\S+/.test(row)));
    assert.ok(fedeeRows.some((row) => /^B2 \(fedee\)\n\S+/.test(row)));
    const startingClubs = page.locator(".feeding-starting-clubs");
    await startingClubs.getByRole("heading", { name: "Starting clubs (left / right)" }).waitFor();
    const startingClubRows = (await startingClubs.locator(".feeding-club-row").allInnerTexts()).map((row) => row.replace(/\s+/g, " "));
    assert.deepEqual(startingClubRows, ["A 1 / 2", "B1 1 / 1", "B2 2 / 1"]);
    const rotateForward = page.getByRole("button", { name: "Rotate feeder forward one beat" });
    const rotationTarget = await rotateForward.boundingBox();
    assert.ok(rotationTarget && rotationTarget.width >= 44 && rotationTarget.height >= 44);
    await rotateForward.tap();
    assert.equal(await page.getByLabel("Feeder siteswap").inputValue(), "567");
    assert.equal(await page.getByRole("button", { name: "Assign beat 1 to Fedee B2" }).getAttribute("aria-pressed"), "true");
    assert.equal(await page.getByRole("button", { name: "Assign beat 3 to Fedee B1" }).getAttribute("aria-pressed"), "true");
    assert.equal(await page.getByText("Both fedee patterns satisfy the assigned feeder interface.").count(), 0);
    await page.getByRole("button", { name: "Rotate feeder back one beat" }).tap();
    assert.equal(await page.getByLabel("Feeder siteswap").inputValue(), "756");
    assert.equal(await page.getByRole("button", { name: "Assign beat 1 to Fedee B1" }).getAttribute("aria-pressed"), "true");
    assert.equal(await page.getByRole("button", { name: "Assign beat 2 to Fedee B2" }).getAttribute("aria-pressed"), "true");
    await page.getByLabel("Feeder siteswap").fill("43");
    await page.getByRole("button", { name: "Load feeder pattern" }).tap();
    assert.match(await page.locator(".feeding-feedback").innerText(), /landing collision/);
    const feedingPreview = await page.locator(".feeding-preview").innerText();

    assert.deepEqual(errors, [], "page should have no console or runtime errors");
    console.log(JSON.stringify({ viewport: "390x844", chip: { width: box.width, height: box.height, initialPressed, afterTap, restored }, summary, resultRows, detailRows, settingsPersisted, labPattern, labBeats, beatControl, feedingPreview, passTarget, errors }, null, 2));
  } finally {
    await browser.close();
  }
}

main().catch((error) => {
  console.error(error);
  process.exitCode = 1;
});
