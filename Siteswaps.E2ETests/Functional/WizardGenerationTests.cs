using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Playwright;
using NUnit.Framework;
using PlaywrightTesting.Infrastructure;
using Program = Siteswaps.E2ETests.Server.Program;

namespace Siteswaps.E2ETests.Functional;

/// <summary>Generation contracts for the wizard flow with stock and constrained inputs.</summary>
[TestFixture]
[Category("Ui")]
public class WizardGenerationTests : E2ETestBase
{
    /// <summary>Summary: Stock jugglers/period/clubs/throws must produce at least one siteswap.</summary>
    [Test]
    public async Task Default_Params_Generate_Produces_Results()
    {
        await using var session = await WizardBrowserSession.CreateAsync(Host.Fixture);
        var wizard = await session.Page.OpenWizardAsync(E2EBaseUrl.FromFixture(Host.Fixture));
        await wizard.WaitUntilLoadedAsync();

        await wizard.AdvanceToGenerateAsync();
        await wizard.WaitForResultsAsync();

        var progressTabs = wizard.Page.GetByRole(AriaRole.Tab);
        Assert.That(await progressTabs.Nth(0).GetAttributeAsync("aria-controls"), Is.Null);
        Assert.That(await progressTabs.Nth(1).GetAttributeAsync("aria-controls"), Is.Null);
        Assert.That(await progressTabs.Nth(2).GetAttributeAsync("aria-controls"), Is.Null);
        Assert.That(
            await progressTabs.Nth(3).GetAttributeAsync("aria-controls"),
            Is.EqualTo("wizard-panel-3")
        );

        await Assertions.Expect(wizard.SiteswapCards).Not.ToHaveCountAsync(0);
        await Assertions.Expect(wizard.ResultsTitle).ToHaveTextAsync(new Regex(@"^[1-9]"));
    }

    /// <summary>Summary: An impossible number filter must yield zero results for otherwise valid defaults.</summary>
    [Test]
    public async Task Impossible_Number_Filter_Yields_Zero_Results()
    {
        await using var session = await WizardBrowserSession.CreateAsync(Host.Fixture);
        var wizard = await session.Page.OpenWizardAsync(E2EBaseUrl.FromFixture(Host.Fixture));
        await wizard.WaitUntilLoadedAsync();
        await wizard.AdvanceToFiltersAsync();

        await wizard.SaveNumberFilterAsync("Genau", 30, "Heff");
        await wizard.ClickGenerateAsync();
        await wizard.WaitForResultsAsync();

        await Assertions.Expect(wizard.ResultsTitle).ToContainTextAsync("0");
        await Assertions.Expect(wizard.ResultsEmptyMessage).ToBeVisibleAsync();
    }

    /// <summary>Summary: Result cards must report club counts inside the selected clubs range.</summary>
    [Test]
    public async Task Clubs_Range_Is_Reflected_In_Result_Cards()
    {
        await using var session = await WizardBrowserSession.CreateAsync(Host.Fixture);
        var wizard = await session.Page.OpenWizardAsync(E2EBaseUrl.FromFixture(Host.Fixture));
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

    /// <summary>Leaving during a large search cancels work before the renderer is disposed.</summary>
    [Test]
    public async Task Navigating_Away_During_Generation_Does_Not_Log_Renderer_Error()
    {
        await using var session = await WizardBrowserSession.CreateAsync(Host.Fixture);
        var page = session.Page;
        var rendererErrors = new List<string>();
        page.Console += (_, message) =>
        {
            if (
                message.Type == "error"
                && message.Text.Contains("WebAssembly.Rendering.WebAssemblyRenderer")
            )
            {
                rendererErrors.Add(message.Text);
            }
        };

        var baseUri = E2EBaseUrl.FromFixture(Host.Fixture);
        var wizard = await page.OpenWizardAsync(baseUri);
        await wizard.WaitUntilLoadedAsync();
        await wizard.SetExactJugglersAsync(20);
        await wizard.SetPeriodAsync(30);
        await wizard.AdvanceToFiltersAsync();
        await wizard.ClickGenerateAsync();

        await page.GotoAsync(
            new Uri(baseUri, "siteswap-lab").AbsoluteUri,
            new PageGotoOptions { WaitUntil = WaitUntilState.DOMContentLoaded }
        );
        await Assertions.Expect(page.Locator(".lab-timezone-table")).ToBeVisibleAsync();
        await page.WaitForTimeoutAsync(250);

        Assert.That(rendererErrors, Is.Empty);
    }

    /// <summary>A maximum-size restored lab pattern renders its full editor and remains interactive.</summary>
    [Test]
    public async Task Restored_Maximum_Lab_Pattern_Renders_And_Remains_Interactive()
    {
        const int people = 8;
        const int period = 64;
        var state = new
        {
            Version = 1,
            MaxHeight = 9,
            TimeZones = Enumerable.Range(0, people).ToArray(),
            Heights = Enumerable
                .Range(0, people)
                .Select(_ => Enumerable.Repeat(2, period))
                .ToArray(),
            Targets = Enumerable
                .Range(0, people)
                .Select(_ => Enumerable.Repeat(-1, period))
                .ToArray(),
            ThrowsInitialized = true,
            HasSelection = true,
            SelectedPerson = 0,
            SelectedBeat = 0,
            CellsStep = 1,
            VisitedSteps = new[] { 0, 1 },
            DisplayMode = "Global",
            LayoutPreset = "w-v",
        };
        var token = Convert
            .ToBase64String(JsonSerializer.SerializeToUtf8Bytes(state))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

        await using var session = await WizardBrowserSession.CreateAsync(Host.Fixture);
        var page = session.Page;
        var baseUri = E2EBaseUrl.FromFixture(Host.Fixture);
        var labUri = new Uri(baseUri, $"siteswap-lab?state={Uri.EscapeDataString(token)}");
        await page.GotoAsync(
            labUri.AbsoluteUri,
            new PageGotoOptions { WaitUntil = WaitUntilState.DOMContentLoaded }
        );

        await Assertions
            .Expect(page.Locator(".lab-overview-row"))
            .ToHaveCountAsync(people, new() { Timeout = 60000 });
        Assert.That(await page.Locator("[id='wizard-panel-0']").CountAsync(), Is.EqualTo(1));
        Assert.That(await page.Locator("[id='wizard-panel-1']").CountAsync(), Is.EqualTo(1));
        var rotateLeft = page.Locator(".lab-rotate").First;
        await Assertions.Expect(rotateLeft).ToBeVisibleAsync();

        await rotateLeft.ClickAsync();
        await page.Locator("button[aria-controls='lab-causal-diagram']").ClickAsync();
        await Assertions.Expect(page.Locator("#lab-causal-diagram")).ToBeVisibleAsync();
        Assert.That(await page.Locator("[id='wizard-panel-0']").CountAsync(), Is.EqualTo(1));
        Assert.That(await page.Locator("[id='wizard-panel-1']").CountAsync(), Is.EqualTo(1));
        await Assertions.Expect(page.Locator(".lab-overview-row")).ToHaveCountAsync(people);
    }
}
