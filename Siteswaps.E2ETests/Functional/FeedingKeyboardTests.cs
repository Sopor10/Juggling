using Microsoft.Playwright;
using NUnit.Framework;

namespace Siteswaps.E2ETests.Functional;

[TestFixture]
[Category("Ui")]
public sealed class FeedingKeyboardTests : E2ETestBase
{
    [Test]
    public async Task Focused_Throws_Support_Keyboard_Editing_And_Clicking()
    {
        await using var session = await WizardBrowserSession.CreateAsync(Host.Fixture);
        var page = session.Page;
        await page.GotoAsync(
            new Uri(E2EBaseUrl.FromFixture(Host.Fixture), "siteswap-lab").AbsoluteUri
        );
        await FeedingLabNavigation.OpenEditorAsync(page);

        var chips = page.Locator(".lab-passing-overview button.feeding-beat");
        await chips.First.FocusAsync();
        await page.Keyboard.PressAsync("Tab");
        var second = chips.Nth(1);
        await Assertions.Expect(second).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("4");
        await Assertions.Expect(second).ToHaveAttributeAsync("aria-pressed", "true");
        await Assertions.Expect(second.Locator(".feeding-beat-throw")).ToHaveTextAsync("4");
        await page.Keyboard.PressAsync("+");
        await Assertions.Expect(second.Locator(".feeding-beat-throw")).ToHaveTextAsync("5");
        await page.Keyboard.PressAsync("-");
        await Assertions.Expect(second.Locator(".feeding-beat-throw")).ToHaveTextAsync("4");

        await chips.Nth(2).ClickAsync();
        await Assertions.Expect(chips.Nth(2)).ToHaveAttributeAsync("aria-pressed", "true");
    }
}
