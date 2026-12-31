using Microsoft.Playwright;
using NUnit.Framework;

namespace Siteswaps.E2ETests.Functional;

[TestFixture]
[Category("Ui")]
public sealed class FilterSheetViewportTests : E2ETestBase
{
    [TestCase(320)]
    [TestCase(360)]
    [TestCase(800)]
    public async Task Number_Filter_And_Throw_Menu_Fit_The_Viewport(int width)
    {
        var browser = Host.Fixture.Context?.Browser ?? throw new InvalidOperationException();
        var options = E2ECulture.NewContextOptions();
        options.ViewportSize = new() { Width = width, Height = 800 };
        options.HasTouch = width <= 480;
        await using var context = await browser.NewContextAsync(options);
        await BlazorTestServerProxy.InstallAsync(context, Host.Fixture);
        await E2ECulture.InstallAsync(context);
        var page = await context.NewPageAsync();
        await page.GotoAsync(
            new Uri(E2EBaseUrl.FromFixture(Host.Fixture), "siteswap-lab").AbsoluteUri
        );
        await page.GetByRole(AriaRole.Button, new() { Name = "Weiter", Exact = true }).ClickAsync();
        await page.Locator(".wizard-add-filter-btn").ClickAsync();

        var sheet = page.GetByRole(AriaRole.Dialog);
        await Assertions.Expect(sheet).ToBeVisibleAsync();
        foreach (
            var selector in new[]
            {
                "#numScope-trigger",
                "#numComparison-trigger",
                "#numAmount",
                "#numThrow-trigger",
            }
        )
        {
            var box = await page.Locator(selector).BoundingBoxAsync();
            Assert.That(box, Is.Not.Null);
            Assert.That(box!.X, Is.GreaterThanOrEqualTo(0));
            Assert.That(box.X + box.Width, Is.LessThanOrEqualTo(width));
        }

        if (width <= 480)
            await page.Locator("#numThrow-trigger").TapAsync();
        else
            await page.Locator("#numThrow-trigger").ClickAsync();
        var menu = page.Locator("#numThrow-listbox");
        await Assertions.Expect(menu).ToBeVisibleAsync();
        var menuBox = await menu.BoundingBoxAsync();
        Assert.That(menuBox, Is.Not.Null);
        Assert.That(menuBox!.X, Is.GreaterThanOrEqualTo(0));
        Assert.That(menuBox.X + menuBox.Width, Is.LessThanOrEqualTo(width));
        var lastOption = menu.GetByRole(AriaRole.Option).Last;
        if (width <= 480)
            await lastOption.TapAsync();
        else
            await lastOption.ClickAsync();
        if (
            width == 360
            && Environment.GetEnvironmentVariable("FILTER_SHEET_SCREENSHOT") is { } path
        )
            await page.ScreenshotAsync(new() { Path = path });
    }
}
