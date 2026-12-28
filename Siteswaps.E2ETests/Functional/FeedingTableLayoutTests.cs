using FluentAssertions;
using Microsoft.Playwright;
using NUnit.Framework;

namespace Siteswaps.E2ETests.Functional;

[TestFixture]
[Category("Ui")]
public sealed class FeedingTableLayoutTests : E2ETestBase
{
    [Test]
    public async Task Empty_Targets_Remain_Marked_When_Another_Throw_Is_Selected()
    {
        await using var session = await WizardBrowserSession.CreateAsync(Host.Fixture);
        var page = session.Page;
        var baseUri = E2EBaseUrl.FromFixture(Host.Fixture);
        await page.GotoAsync(new Uri(baseUri, "siteswap-lab").AbsoluteUri);
        await page.GetByRole(AriaRole.Button, new() { Name = "Weiter", Exact = true }).ClickAsync();
        await page.Locator(".lab-passing-overview button.feeding-beat").Nth(1).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Wurf erhöhen" }).ClickAsync();

        var empty = page.Locator(".lab-passing-overview .feeding-beat.unfilled").First;
        await Assertions.Expect(empty).ToBeVisibleAsync();
        await Assertions.Expect(empty).ToHaveCSSAsync("border-top-style", "dashed");
        await page.Locator(".lab-passing-overview button.feeding-beat").Nth(2).ClickAsync();
        await Assertions.Expect(empty).ToHaveCSSAsync("border-top-style", "dashed");
        await Assertions.Expect(empty).Not.ToHaveCSSAsync("background-image", "none");
    }

    [TestCase(360)]
    [TestCase(800)]
    [TestCase(1024)]
    public async Task Selecting_Throw_Keeps_Table_In_Place(int width)
    {
        await using var session = await WizardBrowserSession.CreateAsync(Host.Fixture);
        var page = session.Page;
        await page.SetViewportSizeAsync(width, 800);
        var baseUri = E2EBaseUrl.FromFixture(Host.Fixture);
        await page.GotoAsync(new Uri(baseUri, "siteswap-lab").AbsoluteUri);
        await page.GetByRole(AriaRole.Button, new() { Name = "Weiter", Exact = true }).ClickAsync();

        var rows = page.Locator(".lab-passing-overview .pattern-table-rows");
        var editor = page.Locator(".lab-throw-editor");
        await Assertions.Expect(rows).ToBeVisibleAsync();
        var before = await rows.BoundingBoxAsync();
        await page.Locator(".lab-passing-overview button.feeding-beat").Nth(1).ClickAsync();
        await Assertions.Expect(editor).ToBeVisibleAsync();
        var after = await rows.BoundingBoxAsync();
        var editorBox = await editor.BoundingBoxAsync();
        before.Should().NotBeNull();
        after.Should().NotBeNull();
        editorBox.Should().NotBeNull();
        after!.X.Should().BeApproximately(before!.X, 1);
        after.Width.Should().BeApproximately(before.Width, 1);
        editorBox!.Y.Should().BeGreaterThanOrEqualTo(after.Y + after.Height);
    }
}
