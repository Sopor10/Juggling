using Microsoft.Playwright;
using PlaywrightTesting.Infrastructure;
using Xunit;
using Program = Siteswaps.E2ETests.Server.Program;

namespace Siteswaps.E2ETests.Ux;

/// <summary>Encodes touch-target UX contracts for the mobile-first wizard.</summary>
[Trait("Category", "Ui")]
public class WizardTouchTargetUxTests(SharedBlazorFixture host) : IClassFixture<SharedBlazorFixture>
{
    /// <summary>Summary: Period +/- stepper controls must offer at least 40x40px touch targets.</summary>
    [Fact]
    public async Task Period_Stepper_Buttons_Meet_Minimum_Touch_Target()
    {
        await using var session = await WizardBrowserSession.CreateAsync(host.Fixture);
        var page = session.Page;
        await WizardUxGeometry.EnsureMobileViewportAsync(page);
        var wizard = await page.OpenWizardAsync(E2EBaseUrl.FromFixture(host.Fixture));
        await wizard.WaitUntilLoadedAsync();

        await Assertions.Expect(wizard.PeriodStepperButtons.Nth(0)).ToBeVisibleAsync();
        await Assertions.Expect(wizard.PeriodStepperButtons.Nth(1)).ToBeVisibleAsync();
        for (var i = 0; i < 2; i++)
        {
            await WizardUxGeometry.AssertMinTouchTargetAsync(
                wizard.PeriodStepperButtons.Nth(i),
                $"period stepper button[{i}]"
            );
        }
    }

    /// <summary>Summary: Juggler stepper +/- controls must remain comfortably tappable on mobile.</summary>
    [Fact]
    public async Task Juggler_Stepper_Buttons_Meet_Minimum_Touch_Target()
    {
        await using var session = await WizardBrowserSession.CreateAsync(host.Fixture);
        var page = session.Page;
        await WizardUxGeometry.EnsureMobileViewportAsync(page);
        var wizard = await page.OpenWizardAsync(E2EBaseUrl.FromFixture(host.Fixture));
        await wizard.WaitUntilLoadedAsync();

        await Assertions.Expect(wizard.JugglerStepperButtons.First).ToBeVisibleAsync();
        var count = await wizard.JugglerStepperButtons.CountAsync();
        for (var i = 0; i < count; i++)
        {
            await WizardUxGeometry.AssertMinTouchTargetAsync(
                wizard.JugglerStepperButtons.Nth(i),
                $"juggler stepper button[{i}]"
            );
        }
    }

    [Fact]
    public async Task Progress_Dot_Buttons_Meet_Minimum_Touch_Target()
    {
        await using var session = await WizardBrowserSession.CreateAsync(host.Fixture);
        var page = session.Page;
        await WizardUxGeometry.EnsureMobileViewportAsync(page);
        var wizard = await page.OpenWizardAsync(E2EBaseUrl.FromFixture(host.Fixture));
        await wizard.WaitUntilLoadedAsync();

        var count = await wizard.ProgressDotButtons.CountAsync();
        for (var index = 0; index < count; index++)
        {
            await WizardUxGeometry.AssertMinTouchTargetAsync(
                wizard.ProgressDotButtons.Nth(index),
                $"wizard progress dot[{index}]"
            );
        }
    }

    /// <summary>Summary: Dual-range clubs thumbs must be at least 40x40px, not track-thin hit areas.</summary>
    [Fact]
    public async Task Clubs_DualRange_Thumbs_Meet_Minimum_Touch_Target()
    {
        await using var session = await WizardBrowserSession.CreateAsync(host.Fixture);
        var page = session.Page;
        await WizardUxGeometry.EnsureMobileViewportAsync(page);
        var wizard = await page.OpenWizardAsync(E2EBaseUrl.FromFixture(host.Fixture));
        await wizard.WaitUntilLoadedAsync();
        await wizard.ClickNextAsync();
        await wizard.ExpectStepAsync(1);

        await WizardUxGeometry.AssertMinTouchTargetAsync(
            wizard.DualRangeTrackWrap,
            "clubs dual-range track wrap"
        );
        await WizardUxGeometry.AssertWebkitThumbMinSizeAsync(page, ".wizard-dualrange-input");
    }

    /// <summary>Summary: Default 5–7 clubs must keep both range values bound to the visible controls.</summary>
    [Fact]
    public async Task Clubs_DualRange_Default_Is_Inclusive_Five_To_Seven()
    {
        await using var session = await WizardBrowserSession.CreateAsync(host.Fixture);
        var page = session.Page;
        await WizardUxGeometry.EnsureMobileViewportAsync(page);
        var wizard = await page.OpenWizardAsync(E2EBaseUrl.FromFixture(host.Fixture));
        await wizard.WaitUntilLoadedAsync();
        await wizard.ClickNextAsync();
        await wizard.ExpectStepAsync(1);

        await Assertions.Expect(wizard.ClubsEcho).ToContainTextAsync("5");
        await Assertions.Expect(wizard.ClubsEcho).ToContainTextAsync("7");
        await Assertions.Expect(wizard.DualRangeInputs.Nth(0)).ToHaveValueAsync("5");
        await Assertions.Expect(wizard.DualRangeInputs.Nth(1)).ToHaveValueAsync("7");
    }
}
