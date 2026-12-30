using Microsoft.Playwright;
using NUnit.Framework;
using PlaywrightTesting.Infrastructure;
using Program = Siteswaps.E2ETests.Server.Program;

namespace Siteswaps.E2ETests.Ux;

/// <summary>Encodes touch-target UX contracts for the mobile-first wizard.</summary>
[TestFixture]
[Category("Ui")]
public class WizardTouchTargetUxTests : E2ETestBase
{
    /// <summary>Summary: Period +/- stepper controls must offer at least 40x40px touch targets.</summary>
    [Test]
    public async Task Period_Stepper_Buttons_Meet_Minimum_Touch_Target()
    {
        await using var session = await WizardBrowserSession.CreateAsync(Host.Fixture);
        var page = session.Page;
        await WizardUxGeometry.EnsureMobileViewportAsync(page);
        var wizard = await page.OpenWizardAsync(E2EBaseUrl.FromFixture(Host.Fixture));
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
    [Test]
    public async Task Juggler_Stepper_Buttons_Meet_Minimum_Touch_Target()
    {
        await using var session = await WizardBrowserSession.CreateAsync(Host.Fixture);
        var page = session.Page;
        await WizardUxGeometry.EnsureMobileViewportAsync(page);
        var wizard = await page.OpenWizardAsync(E2EBaseUrl.FromFixture(Host.Fixture));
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

    [Test]
    public async Task Progress_Dot_Buttons_Meet_Minimum_Touch_Target()
    {
        await using var session = await WizardBrowserSession.CreateAsync(Host.Fixture);
        var page = session.Page;
        await WizardUxGeometry.EnsureMobileViewportAsync(page);
        var wizard = await page.OpenWizardAsync(E2EBaseUrl.FromFixture(Host.Fixture));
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
    [Test]
    public async Task Clubs_DualRange_Thumbs_Meet_Minimum_Touch_Target()
    {
        await using var session = await WizardBrowserSession.CreateAsync(Host.Fixture);
        var page = session.Page;
        await WizardUxGeometry.EnsureMobileViewportAsync(page);
        var wizard = await page.OpenWizardAsync(E2EBaseUrl.FromFixture(Host.Fixture));
        await wizard.WaitUntilLoadedAsync();
        await wizard.ClickNextAsync();
        await wizard.ExpectStepAsync(1);

        await WizardUxGeometry.AssertMinTouchTargetAsync(
            wizard.DualRangeTrackWrap,
            "clubs dual-range track wrap"
        );
        await WizardUxGeometry.AssertWebkitThumbMinSizeAsync(page, ".wizard-dualrange-input");
    }

    [Test]
    public async Task Clubs_DualRange_Supports_Repeated_Touch_Drags()
    {
        await using var session = await WizardBrowserSession.CreateAsync(Host.Fixture);
        var page = session.Page;
        await WizardUxGeometry.EnsureMobileViewportAsync(page);
        var wizard = await page.OpenWizardAsync(E2EBaseUrl.FromFixture(Host.Fixture));
        await wizard.WaitUntilLoadedAsync();
        await wizard.ClickNextAsync();
        await wizard.ExpectStepAsync(1);

        var track = wizard.DualRangeTrackWrap;
        await track.ScrollIntoViewIfNeededAsync();
        var box = (await track.BoundingBoxAsync())!;
        var y = box.Y + box.Height / 2;
        double X(int value) => box.X + 20 + (box.Width - 40) * (value - 2) / 28;
        var cdp = await session.Context.NewCDPSessionAsync(page);

        async Task Touch(string type, double? x)
        {
            object points = x.HasValue ? new[] { new { x = x.Value, y } } : Array.Empty<object>();
            await cdp.SendAsync(
                "Input.dispatchTouchEvent",
                new Dictionary<string, object> { ["type"] = type, ["touchPoints"] = points }
            );
        }

        // Separate the handles before dragging the upper one.
        await Touch("touchStart", X(20));
        await Touch("touchEnd", null);
        await Assertions.Expect(wizard.ClubsEcho).ToContainTextAsync("20");
        foreach (var (from, to) in new[] { (20, 12), (12, 23), (23, 16) })
        {
            await Touch("touchStart", X(from));
            await Touch("touchMove", X(to));
            await Assertions
                .Expect(wizard.ClubsEcho)
                .ToContainTextAsync(to.ToString(System.Globalization.CultureInfo.InvariantCulture));
            await Touch("touchEnd", null);
            await Assertions
                .Expect(wizard.DualRangeInputs.Nth(1))
                .ToHaveValueAsync(to.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        await cdp.DetachAsync();
    }

    /// <summary>Summary: Default 5–7 clubs must keep both range values bound to the visible controls.</summary>
    [Test]
    public async Task Clubs_DualRange_Default_Is_Inclusive_Five_To_Seven()
    {
        await using var session = await WizardBrowserSession.CreateAsync(Host.Fixture);
        var page = session.Page;
        await WizardUxGeometry.EnsureMobileViewportAsync(page);
        var wizard = await page.OpenWizardAsync(E2EBaseUrl.FromFixture(Host.Fixture));
        await wizard.WaitUntilLoadedAsync();
        await wizard.ClickNextAsync();
        await wizard.ExpectStepAsync(1);

        await Assertions.Expect(wizard.ClubsEcho).ToContainTextAsync("5");
        await Assertions.Expect(wizard.ClubsEcho).ToContainTextAsync("7");
        await Assertions.Expect(wizard.DualRangeInputs.Nth(0)).ToHaveValueAsync("5");
        await Assertions.Expect(wizard.DualRangeInputs.Nth(1)).ToHaveValueAsync("7");
    }
}
