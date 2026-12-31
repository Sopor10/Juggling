using Microsoft.Playwright;
using NUnit.Framework;

namespace Siteswaps.E2ETests.Functional;

[TestFixture]
[Category("Ui")]
public sealed class ThrowTableFilterTests : E2ETestBase
{
    [TestCase(320)]
    [TestCase(360)]
    public async Task Table_Filter_Can_Be_Set_By_Touch(int width)
    {
        var browser = Host.Fixture.Context?.Browser ?? throw new InvalidOperationException();
        var options = E2ECulture.NewContextOptions();
        options.ViewportSize = new() { Width = width, Height = 800 };
        options.HasTouch = true;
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
        await sheet.Locator("#wizard-filter-tab-table").TapAsync();
        var rows = sheet.Locator("#wizard-filter-panel-table tbody tr");
        await Assertions.Expect(rows.First).ToBeVisibleAsync();
        await Assertions.Expect(rows.First.Locator("output")).ToHaveTextAsync("0");
        var increase = rows.First.GetByRole(
            AriaRole.Button,
            new() { NameRegex = new System.Text.RegularExpressions.Regex("erhöhen") }
        );
        await increase.ScrollIntoViewIfNeededAsync();
        var box = await increase.BoundingBoxAsync() ?? throw new InvalidOperationException();
        if (box.Width < 40 || box.Height < 40 || box.X < 0 || box.X + box.Width > width)
            throw new InvalidOperationException(
                "The touch target must fit the viewport and be at least 40 pixels square."
            );
        if (
            width == 360
            && Environment.GetEnvironmentVariable("THROW_TABLE_SCREENSHOT") is { } path
        )
            await page.ScreenshotAsync(
                new() { Path = path, Animations = ScreenshotAnimations.Disabled }
            );
        await increase.TapAsync();
        await Assertions.Expect(rows.First.Locator("output")).ToHaveTextAsync("1");
        await rows
            .First.GetByRole(
                AriaRole.Button,
                new() { NameRegex = new System.Text.RegularExpressions.Regex("verringern") }
            )
            .TapAsync();
        await Assertions.Expect(rows.First.Locator("output")).ToHaveTextAsync("0");
    }
}
