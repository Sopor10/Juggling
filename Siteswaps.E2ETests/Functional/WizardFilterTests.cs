using System.Text.RegularExpressions;
using Microsoft.Playwright;
using NUnit.Framework;
using PlaywrightTesting.Infrastructure;
using Program = Siteswaps.E2ETests.Server.Program;

namespace Siteswaps.E2ETests.Functional;

/// <summary>Filter sheet and list contracts for wizard step 3 (clamp feedback lives in Ux).</summary>
[TestFixture]
[Category("Ui")]
public class WizardFilterTests : E2ETestBase
{
    /// <summary>Summary: Saving a number filter must show it in the list and removing it must clear the list.</summary>
    [Test]
    public async Task Number_Filter_Can_Be_Added_And_Removed()
    {
        await using var session = await WizardBrowserSession.CreateAsync(Host.Fixture);
        var wizard = await session.Page.OpenWizardAsync(E2EBaseUrl.FromFixture(Host.Fixture));
        await wizard.WaitUntilLoadedAsync();
        await wizard.AdvanceToFiltersAsync();

        await wizard.SaveNumberFilterAsync("Genau", 2, "Heff");
        await Assertions.Expect(wizard.FilterCards).ToHaveCountAsync(1);
        await Assertions
            .Expect(wizard.FilterCards.First.Locator(".wizard-filter-desc"))
            .ToContainTextAsync("Genau 2× Heff");

        await wizard.RemoveFirstFilterAsync();
        await Assertions.Expect(wizard.FilterCards).ToHaveCountAsync(0);
        await Assertions.Expect(wizard.FiltersEmptyMessage).ToBeVisibleAsync();
    }

    /// <summary>Summary: State filter beat buttons cycle from don't-care through occupied and free back to don't-care.</summary>
    [Test]
    public async Task State_Filter_Cycles_To_DontCare()
    {
        await using var session = await WizardBrowserSession.CreateAsync(Host.Fixture);
        var wizard = await session.Page.OpenWizardAsync(E2EBaseUrl.FromFixture(Host.Fixture));
        var page = session.Page;
        await wizard.WaitUntilLoadedAsync();
        await wizard.AdvanceToFiltersAsync();
        await wizard.OpenAddFilterSheetAsync();
        await page.Locator("#wizard-filter-tab-state").ClickAsync();

        var notation = page.Locator(".wizard-state-notation");
        var firstBeat = page.Locator(".wizard-state-grid .wizard-chip").First;
        await firstBeat.ClickAsync();
        await firstBeat.ClickAsync();
        await firstBeat.ClickAsync();

        await Assertions.Expect(notation).ToHaveTextAsync(new Regex(@"^\s*\*"));
    }
}
