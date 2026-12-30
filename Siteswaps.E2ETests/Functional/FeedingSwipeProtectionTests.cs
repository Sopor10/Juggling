using Microsoft.Playwright;
using NUnit.Framework;
using Siteswaps.E2ETests.Ux;

namespace Siteswaps.E2ETests.Functional;

[TestFixture]
[Category("Ui")]
public sealed class FeedingSwipeProtectionTests : E2ETestBase
{
    [Test]
    public async Task Swiping_Interactive_Controls_Does_Not_Change_Any_Lab_Step()
    {
        await using var session = await WizardBrowserSession.CreateAsync(Host.Fixture);
        var page = session.Page;
        await WizardUxGeometry.EnsureMobileViewportAsync(page);
        await page.GotoAsync(
            new Uri(E2EBaseUrl.FromFixture(Host.Fixture), "siteswap-lab").AbsoluteUri
        );
        await page.Locator(".wizard-period-value-input")
            .First.WaitForAsync(new() { State = WaitForSelectorState.Visible, Timeout = 30000 });

        await CheckSwipeAsync(page, page.Locator(".wizard-period-value-input").First, 0, -160);
        await page.GetByRole(AriaRole.Button, new() { Name = "Weiter", Exact = true }).ClickAsync();
        await CheckSwipeAsync(page, page.Locator(".lab-search-limit input").First, 1, -160);
        await page.Locator(".lab-search-limit input").First.FillAsync("1");
        await page.Locator(".lab-search-limit input").First.PressAsync("Tab");
        await page.GetByRole(AriaRole.Button, new() { Name = "Generieren", Exact = true })
            .ClickAsync();

        await CheckSwipeAsync(page, page.Locator(".lab-variant-preview").First, 2, -160);
        await page.GetByRole(AriaRole.Button, new() { Name = "Weiter", Exact = true }).ClickAsync();
        await page.Locator(".hand-order-editor summary").ClickAsync();
        await CheckSwipeAsync(page, page.Locator(".hand-drag").First, 3, 160);
        await CheckSwipeAsync(page, page.Locator(".lab-passing-overview").First, 3, 160);
        await page.Locator(".lab-visualization-toggle").Nth(1).ClickAsync();
        await CheckSwipeAsync(page, page.Locator(".diagram-canvas").First, 3, 160);
    }

    private static async Task CheckSwipeAsync(IPage page, ILocator target, int step, int distance)
    {
        await Assertions.Expect(target).ToBeVisibleAsync();
        await WizardUxGeometry.SwipeHorizontallyAsync(target, distance);
        await Assertions
            .Expect(page.Locator($"#wizard-step-tab-{step}"))
            .ToHaveAttributeAsync("aria-selected", "true");
    }
}
