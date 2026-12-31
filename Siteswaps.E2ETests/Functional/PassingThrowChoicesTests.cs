using Microsoft.Playwright;
using NUnit.Framework;

namespace Siteswaps.E2ETests.Functional;

[TestFixture]
[Category("Ui")]
public sealed class PassingThrowChoicesTests : E2ETestBase
{
    private static readonly string[] SynchronousSelfs = ["Zip", "Hold", "Single", "Double"];
    private static readonly string[] SynchronousPasses = ["3p", "4p"];

    [Test]
    public async Task One_TimeZone_Uses_The_Synchronous_Default_Selection()
    {
        await using var session = await WizardBrowserSession.CreateAsync(Host.Fixture);
        var page = session.Page;
        await page.GotoAsync(
            new Uri(E2EBaseUrl.FromFixture(Host.Fixture), "siteswap-lab").AbsoluteUri
        );
        await page.Locator(".lab-timezone-marker").First.ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Weiter", Exact = true }).ClickAsync();
        var toggle = page.GetByRole(
            AriaRole.Switch,
            new() { Name = "Passes zwischen Feedees erlauben" }
        );
        await Assertions.Expect(toggle).ToHaveAttributeAsync("aria-checked", "false");
        var passes = page.GetByRole(AriaRole.Group, new() { Name = "Pässe" });
        await Assertions.Expect(passes).ToHaveCountAsync(1);
        var selfs = page.GetByRole(AriaRole.Group, new() { Name = "Selfs" });
        Assert.That(
            await selfs.Locator("[aria-pressed=true]").AllTextContentsAsync(),
            Is.EquivalentTo(SynchronousSelfs)
        );
        Assert.That(
            await passes.Locator("[aria-pressed=true]").AllTextContentsAsync(),
            Is.EquivalentTo(SynchronousPasses)
        );
        await toggle.ClickAsync();
        await Assertions.Expect(toggle).ToHaveAttributeAsync("aria-checked", "true");
    }

    [Test]
    public async Task Targeted_Pass_Filter_Can_Be_Selected()
    {
        await using var session = await WizardBrowserSession.CreateAsync(Host.Fixture);
        var page = session.Page;
        await page.GotoAsync(
            new Uri(E2EBaseUrl.FromFixture(Host.Fixture), "siteswap-lab").AbsoluteUri
        );
        await page.GetByRole(AriaRole.Button, new() { Name = "Weiter", Exact = true }).ClickAsync();
        await page.GetByRole(AriaRole.Switch, new() { Name = "Passes zwischen Feedees erlauben" })
            .ClickAsync();
        var passes = page.GetByRole(AriaRole.Group, new() { Name = "Pässe" });
        await passes.GetByRole(AriaRole.Button, new() { Name = "4p", Exact = true }).ClickAsync();
        await page.Locator(".wizard-add-filter-btn").ClickAsync();
        await page.Locator("#numThrow-trigger").ClickAsync();
        await page.GetByRole(AriaRole.Option, new() { Name = "Double (8)-Pass zu A", Exact = true })
            .ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Filter übernehmen", Exact = true })
            .ClickAsync();
        await Assertions
            .Expect(page.Locator(".wizard-filter-groups"))
            .ToContainTextAsync("Double-Pass zu A");
    }

    [Test]
    public async Task Mobile_Touch_Changes_Sync_Passes_Without_Changing_Selfs()
    {
        var browser = Host.Fixture.Context?.Browser ?? throw new InvalidOperationException();
        var options = E2ECulture.NewContextOptions();
        options.ViewportSize = new() { Width = 360, Height = 800 };
        options.HasTouch = true;
        await using var context = await browser.NewContextAsync(options);
        await BlazorTestServerProxy.InstallAsync(context, Host.Fixture);
        await E2ECulture.InstallAsync(context);
        var page = await context.NewPageAsync();
        await page.GotoAsync(
            new Uri(E2EBaseUrl.FromFixture(Host.Fixture), "siteswap-lab").AbsoluteUri
        );
        await page.GetByRole(AriaRole.Button, new() { Name = "Weiter", Exact = true }).ClickAsync();

        var selfs = page.GetByRole(AriaRole.Group, new() { Name = "Selfs" });
        var passes = page.GetByRole(AriaRole.Group, new() { Name = "Pässe" });
        var zip = selfs.GetByRole(AriaRole.Button, new() { Name = "Zip", Exact = true });
        var toggle = page.GetByRole(
            AriaRole.Switch,
            new() { Name = "Passes zwischen Feedees erlauben" }
        );
        await Assertions
            .Expect(passes.GetByRole(AriaRole.Button, new() { Name = "1p", Exact = true }))
            .ToHaveCountAsync(0);
        await toggle.TapAsync();
        var zipPass = passes.GetByRole(AriaRole.Button, new() { Name = "1p", Exact = true });
        await Assertions.Expect(zip).ToHaveAttributeAsync("aria-pressed", "true");
        await Assertions.Expect(zipPass).ToHaveAttributeAsync("aria-pressed", "false");
        var box = await zipPass.BoundingBoxAsync();
        Assert.That(box, Is.Not.Null);
        Assert.That(box!.Height, Is.GreaterThanOrEqualTo(36));
        Assert.That(box.Width, Is.GreaterThanOrEqualTo(40));
        await zipPass.TapAsync();
        await Assertions.Expect(zipPass).ToHaveAttributeAsync("aria-pressed", "true");
        await Assertions.Expect(zip).ToHaveAttributeAsync("aria-pressed", "true");
        if (Environment.GetEnvironmentVariable("THROW_SELECTION_SCREENSHOT") is { } path)
            await page.ScreenshotAsync(new() { Path = path, FullPage = true });
    }
}
