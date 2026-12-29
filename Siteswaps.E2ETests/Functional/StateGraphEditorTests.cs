using Microsoft.Playwright;
using NUnit.Framework;

namespace Siteswaps.E2ETests.Functional;

[TestFixture]
[Category("Ui")]
public sealed class StateGraphEditorTests : E2ETestBase
{
    [Test]
    public async Task WalkCanBeClosedEditedAndOpenedOnPhone()
    {
        await using var session = await WizardBrowserSession.CreateAsync(Host.Fixture);
        var page = session.Page;
        await page.SetViewportSizeAsync(360, 800);
        await page.GotoAsync(
            new Uri(E2EBaseUrl.FromFixture(Host.Fixture), "state-graph-editor").AbsoluteUri
        );

        await Assertions
            .Expect(page.Locator(".state-edge"))
            .ToHaveCountAsync(3, new() { Timeout = 60000 });
        await page.Locator(".state-edge").Nth(1).ClickAsync();
        await Assertions.Expect(page.Locator(".state-edge")).ToHaveCountAsync(3);
        await Assertions.Expect(page.Locator(".graph-line.chosen")).ToHaveCountAsync(1);
        await page.GetByRole(AriaRole.Button, new() { Name = "Wurf 2 → 111" }).ClickAsync();
        await Assertions.Expect(page.Locator(".state-result strong")).ToHaveTextAsync("42");

        await page.GetByRole(AriaRole.Button, new() { Name = "Rückgängig" }).ClickAsync();
        await Assertions.Expect(page.Locator(".state-result")).ToHaveCountAsync(0);
        await page.GetByRole(AriaRole.Button, new() { Name = "Schritt 1 · 4" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Wurf 3 → 111" }).ClickAsync();
        await Assertions.Expect(page.Locator(".state-result strong")).ToHaveTextAsync("3");
        await page.GetByRole(AriaRole.Link, new() { Name = "Siteswap anzeigen" }).ClickAsync();
        await page.WaitForURLAsync("**/details?s=3");
    }
}
