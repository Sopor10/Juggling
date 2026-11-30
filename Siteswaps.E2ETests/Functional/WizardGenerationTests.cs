using System.Text.RegularExpressions;
using Microsoft.Playwright;
using PlaywrightTesting.Infrastructure;
using Xunit;
using Program = Siteswaps.E2ETests.Server.Program;

namespace Siteswaps.E2ETests.Functional;

/// <summary>Generation contracts for the wizard flow with stock and constrained inputs.</summary>
public class WizardGenerationTests(SharedBlazorFixture host) : IClassFixture<SharedBlazorFixture>
{
    /// <summary>Summary: Stock jugglers/period/clubs/throws must produce at least one siteswap.</summary>
    [Fact]
    public async Task Default_Params_Generate_Produces_Results()
    {
        await using var session = await WizardBrowserSession.CreateAsync(host.Fixture);
        var wizard = await session.Page.OpenWizardAsync(E2EBaseUrl.FromFixture(host.Fixture));
        await wizard.WaitUntilLoadedAsync();

        await wizard.AdvanceToGenerateAsync();
        await wizard.WaitForResultsAsync();

        await Assertions.Expect(wizard.SiteswapCards).Not.ToHaveCountAsync(0);
        await Assertions.Expect(wizard.ResultsTitle).ToHaveTextAsync(new Regex(@"^[1-9]"));
    }

    [Fact]
    public async Task Compare_Mode_Shows_Rust_And_CSharp_Results_Together()
    {
        await using var session = await WizardBrowserSession.CreateAsync(host.Fixture);
        await session.Page.SetViewportSizeAsync(375, 812);
        var wizard = await session.Page.OpenWizardAsync(E2EBaseUrl.FromFixture(host.Fixture));
        await wizard.WaitUntilLoadedAsync();
        await wizard.AdvanceToFiltersAsync();

        var engineButtonHeights = await wizard
            .Page.Locator(".wizard-generator-options button")
            .EvaluateAllAsync<double[]>(
                "buttons => buttons.map(button => button.getBoundingClientRect().height)"
            );
        Assert.All(engineButtonHeights, height =>
            Assert.True(height >= 44, $"Expected 44px touch target, got {height}px.")
        );

        await wizard.Page.GetByTestId("wizard-generator-compare").ClickAsync();
        await wizard.ClickGenerateAsync();

        var engines = wizard.Page.Locator(".comparison-engine");
        await Assertions.Expect(engines).ToHaveCountAsync(2);
        await wizard.WaitForResultsAsync();
        var comparisonSummary = await wizard.Page.Locator(".comparison-status").InnerTextAsync();
        Assert.True(
            comparisonSummary.Contains("same", StringComparison.OrdinalIgnoreCase)
                || comparisonSummary.Contains("dieselben", StringComparison.OrdinalIgnoreCase),
            $"Expected matching result sets, got '{comparisonSummary}'."
        );
        await Assertions
            .Expect(engines.Nth(0).Locator(".pz-siteswap-card"))
            .Not.ToHaveCountAsync(0);
        await Assertions
            .Expect(engines.Nth(1).Locator(".pz-siteswap-card"))
            .Not.ToHaveCountAsync(0);
        var comparisonColumns = await wizard
            .Page.Locator(".comparison-columns")
            .EvaluateAsync<string>("element => getComputedStyle(element).gridTemplateColumns");
        Assert.DoesNotContain(" ", comparisonColumns);
    }

    /// <summary>Summary: An impossible number filter must yield zero results for otherwise valid defaults.</summary>
    [Fact]
    public async Task Impossible_Number_Filter_Yields_Zero_Results()
    {
        await using var session = await WizardBrowserSession.CreateAsync(host.Fixture);
        var wizard = await session.Page.OpenWizardAsync(E2EBaseUrl.FromFixture(host.Fixture));
        await wizard.WaitUntilLoadedAsync();
        await wizard.AdvanceToFiltersAsync();

        await wizard.SaveNumberFilterAsync("Genau", 30, "Heff");
        await wizard.ClickGenerateAsync();
        await wizard.WaitForResultsAsync();

        await Assertions.Expect(wizard.ResultsTitle).ToContainTextAsync("0");
        await Assertions.Expect(wizard.ResultsEmptyMessage).ToBeVisibleAsync();
    }

    /// <summary>Summary: Result cards must report club counts inside the selected clubs range.</summary>
    [Fact]
    public async Task Clubs_Range_Is_Reflected_In_Result_Cards()
    {
        await using var session = await WizardBrowserSession.CreateAsync(host.Fixture);
        var wizard = await session.Page.OpenWizardAsync(E2EBaseUrl.FromFixture(host.Fixture));
        await wizard.WaitUntilLoadedAsync();

        await wizard.ClickNextAsync();
        await wizard.ExpectStepAsync(1);
        await wizard.SetClubsRangeAsync(6, 6);
        await Assertions.Expect(wizard.ClubsEcho).ToContainTextAsync("6");
        await wizard.ClickNextAsync();
        await wizard.ClickGenerateAsync();
        await wizard.WaitForResultsAsync();

        var clubValues = wizard.Page.Locator(".pz-siteswap-card-clubs-value");
        await Assertions.Expect(clubValues).Not.ToHaveCountAsync(0);
        await Assertions
            .Expect(wizard.Page.Locator(".pz-siteswap-card-clubs-value:not(:text-is(\"6\"))"))
            .ToHaveCountAsync(0);
    }
}
