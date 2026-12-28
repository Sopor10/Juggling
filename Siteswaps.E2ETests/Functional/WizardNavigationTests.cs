using FluentAssertions;
using Microsoft.Playwright;
using NUnit.Framework;
using PlaywrightTesting.Infrastructure;
using Program = Siteswaps.E2ETests.Server.Program;

namespace Siteswaps.E2ETests.Functional;

/// <summary>Step state preservation and reload contracts for /wizard (history/double-next live in Ux).</summary>
[TestFixture]
[Category("Ui")]
public class WizardNavigationTests : E2ETestBase
{
    /// <summary>Summary: Jugglers and period chosen on step 1 must survive forward and back navigation.</summary>
    [Test]
    public async Task Jugglers_And_Period_Survive_Step_Navigation()
    {
        await using var session = await WizardBrowserSession.CreateAsync(Host.Fixture);
        var wizard = await session.Page.OpenWizardAsync(E2EBaseUrl.FromFixture(Host.Fixture));
        var page = session.Page;
        await wizard.WaitUntilLoadedAsync();

        await wizard.SelectJugglerChipAsync(3);
        await wizard.SetPeriodAsync(7);
        await Assertions.Expect(wizard.JugglerExactInput).ToHaveValueAsync("3");
        await Assertions.Expect(wizard.PeriodInput).ToHaveValueAsync("7");
        await wizard.ClickNextAsync();
        await wizard.ExpectStepAsync(1);
        await wizard.ClickBackAsync();
        await wizard.ExpectStepAsync(0);

        await Assertions.Expect(wizard.PeriodInput).ToHaveValueAsync("7");
        await Assertions.Expect(wizard.JugglerExactInput).ToHaveValueAsync("3");
    }

    /// <summary>Summary: Full reload restores the current wizard step and inputs from its deeplink.</summary>
    [Test]
    public async Task Reload_Restores_Editing_Deep_Link()
    {
        await using var session = await WizardBrowserSession.CreateAsync(Host.Fixture);
        var wizard = await session.Page.OpenWizardAsync(E2EBaseUrl.FromFixture(Host.Fixture));
        var page = session.Page;
        await wizard.WaitUntilLoadedAsync();

        await wizard.SelectJugglerChipAsync(4);
        await wizard.SetPeriodAsync(9);
        await wizard.AdvanceToFiltersAsync();

        await page.ReloadAsync(new PageReloadOptions { WaitUntil = WaitUntilState.NetworkIdle });
        wizard = new WizardPageObject(page);
        await wizard.WaitUntilLoadedAsync();

        await wizard.ExpectStepAsync(2);
        await wizard.ClickBackAsync();
        await wizard.ClickBackAsync();
        await wizard.ExpectStepAsync(0);
        await Assertions.Expect(wizard.PeriodInput).ToHaveValueAsync("9");
        await Assertions.Expect(wizard.JugglerExactInput).ToHaveValueAsync("4");
        await Assertions.Expect(wizard.Results).ToBeHiddenAsync();
    }
}
