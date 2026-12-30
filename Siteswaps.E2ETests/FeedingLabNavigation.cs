using Microsoft.Playwright;

namespace Siteswaps.E2ETests;

internal static class FeedingLabNavigation
{
    public static async Task OpenEditorAsync(IPage page)
    {
        await page.GetByRole(AriaRole.Button, new() { Name = "Weiter", Exact = true }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Generieren", Exact = true })
            .ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Weiter", Exact = true })
            .ClickAsync(new() { Timeout = 60000 });
        await Assertions.Expect(page.Locator(".lab-passing-overview")).ToBeVisibleAsync();
    }
}
