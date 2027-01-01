using Microsoft.Playwright;
using NUnit.Framework;

namespace Siteswaps.E2ETests.Functional;

[TestFixture]
[Category("Ui")]
public sealed class ThrowTableFilterTests : E2ETestBase
{
    [TestCase(320)]
    [TestCase(360)]
    [TestCase(1152)]
    public async Task Table_Filter_Uses_Selectable_Throws(int width)
    {
        var browser = Host.Fixture.Context?.Browser ?? throw new InvalidOperationException();
        var options = E2ECulture.NewContextOptions();
        options.ViewportSize = new() { Width = width, Height = 800 };
        options.HasTouch = true;
        if (
            width == 360
            && Environment.GetEnvironmentVariable("THROW_TABLE_VIDEO_DIR") is { } videoDirectory
        )
            options.RecordVideoDir = videoDirectory;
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
        var slots = sheet.Locator(".throw-sequence-editor .feeding-beat");
        await Assertions.Expect(slots.First.Locator(".feeding-beat-throw")).ToBeVisibleAsync();
        await Assertions.Expect(slots.First.Locator(".feeding-beat-throw")).ToHaveTextAsync("-");
        var firstRow = await slots.Nth(0).BoundingBoxAsync()
            ?? throw new InvalidOperationException();
        var initialSheet = await sheet.BoundingBoxAsync() ?? throw new InvalidOperationException();
        var secondRow = await slots.Nth(5).BoundingBoxAsync()
            ?? throw new InvalidOperationException();
        if (secondRow.X <= firstRow.X)
            throw new InvalidOperationException(
                "The second time zone must be offset from the first."
            );

        await slots.Nth(1).TapAsync();
        var increase = sheet.Locator(".throw-sequence-editor .lab-throw-step").Last;
        await increase.TapAsync();
        await Assertions.Expect(slots.Nth(1).Locator(".feeding-beat-throw")).ToHaveTextAsync("0");
        await increase.TapAsync();
        await Assertions.Expect(slots.Nth(1).Locator(".feeding-beat-throw")).ToHaveTextAsync("1");
        var changedSheet = await sheet.BoundingBoxAsync() ?? throw new InvalidOperationException();
        var changedRow = await slots.Nth(0).BoundingBoxAsync()
            ?? throw new InvalidOperationException();
        if (
            Math.Abs(initialSheet.Y - changedSheet.Y) > 1
            || Math.Abs(firstRow.Y - changedRow.Y) > 1
        )
            throw new InvalidOperationException(
                "Changing a throw must not move the sheet or table."
            );
        await Assertions.Expect(slots.First.Locator(".feeding-beat-throw")).ToHaveTextAsync("-");
        var targets = sheet.Locator(".throw-sequence-editor .lab-throw-target");
        await targets.Last.TapAsync();
        var destination = slots.Nth(1).Locator(".feeding-beat-destination");
        await Assertions.Expect(destination).ToContainTextAsync("C");
        var toggle = sheet.Locator(".throw-sequence-destinations");
        await toggle.TapAsync();
        await Assertions.Expect(destination).ToBeHiddenAsync();
        await toggle.TapAsync();
        await Assertions.Expect(destination).ToContainTextAsync("C");

        var apply = sheet.Locator(".wizard-btn-filter-primary");
        await apply.ScrollIntoViewIfNeededAsync();
        var unobstructed = await apply.EvaluateAsync<bool>(
            "button => { const box = button.getBoundingClientRect(); const hit = document.elementFromPoint(box.x + box.width / 2, box.y + box.height / 2); return hit === button || button.contains(hit); }"
        );
        if (!unobstructed)
            throw new InvalidOperationException("The apply button is covered by the table.");
        if (
            width == 360
            && Environment.GetEnvironmentVariable("THROW_TABLE_SCREENSHOT") is { } path
        )
            await page.ScreenshotAsync(
                new() { Path = path, Animations = ScreenshotAnimations.Disabled }
            );
        // A's second throw lands at C's second slot. Selecting that slot reveals its source.
        var landing = slots.Nth(11);
        await landing.TapAsync();
        await Assertions
            .Expect(slots.Nth(1))
            .ToHaveClassAsync(new System.Text.RegularExpressions.Regex("is-incoming"));
        await Assertions
            .Expect(landing)
            .ToHaveClassAsync(new System.Text.RegularExpressions.Regex("is-selected"));
        await Assertions.Expect(sheet.Locator(".feeding-beat.unfilled")).ToHaveCountAsync(0);

        // A zero in C's slot adds a second incoming throw at the same landing.
        await increase.TapAsync();
        await Assertions
            .Expect(landing)
            .ToHaveClassAsync(new System.Text.RegularExpressions.Regex("collision"));
        await Assertions
            .Expect(landing)
            .ToHaveAttributeAsync(
                "aria-label",
                new System.Text.RegularExpressions.Regex("Kollision")
            );
        var box = await landing.BoundingBoxAsync() ?? throw new InvalidOperationException();
        if (box.Width < 44 || box.Height < 44)
            throw new InvalidOperationException("Throw targets must be at least 44 by 44 pixels.");
        if (
            width == 360
            && Environment.GetEnvironmentVariable("THROW_TABLE_SCREENSHOT") is { } collisionPath
        )
            await page.ScreenshotAsync(
                new()
                {
                    Path = collisionPath.Replace(
                        ".png",
                        "-collision.png",
                        StringComparison.Ordinal
                    ),
                    Animations = ScreenshotAnimations.Disabled,
                }
            );
        await slots.Nth(5).TapAsync();
        await Assertions
            .Expect(landing)
            .ToHaveClassAsync(new System.Text.RegularExpressions.Regex("collision"));
        var stripe = await landing.EvaluateAsync<string>(
            "element => getComputedStyle(element).backgroundImage"
        );
        if (!stripe.Contains("repeating-linear-gradient", StringComparison.Ordinal))
            throw new InvalidOperationException(
                "Collisions must remain visible for unrelated selections."
            );
        await landing.TapAsync();
        await sheet.Locator(".throw-sequence-editor .lab-throw-step").First.TapAsync();
        await Assertions.Expect(sheet.Locator(".feeding-beat.collision")).ToHaveCountAsync(0);
        await slots.Nth(1).TapAsync();

        var decrease = sheet.Locator(".throw-sequence-editor .lab-throw-step").First;
        await decrease.TapAsync();
        await Assertions.Expect(slots.Nth(1).Locator(".feeding-beat-throw")).ToHaveTextAsync("0");
        await decrease.TapAsync();
        await Assertions.Expect(slots.Nth(1).Locator(".feeding-beat-throw")).ToHaveTextAsync("-");
    }

    [TestCase(360)]
    [TestCase(1152)]
    public async Task Result_Editor_Uses_The_Same_Throw_Highlights(int width)
    {
        var browser = Host.Fixture.Context?.Browser ?? throw new InvalidOperationException();
        var options = E2ECulture.NewContextOptions();
        options.ViewportSize = new() { Width = width, Height = 800 };
        options.HasTouch = true;
        await using var context = await browser.NewContextAsync(options);
        await BlazorTestServerProxy.InstallAsync(context, Host.Fixture);
        await E2ECulture.InstallAsync(context);
        var page = await context.NewPageAsync();
        var state = new
        {
            Version = 1,
            MaxHeight = 13,
            TimeZones = new[] { 0, 1, 1 },
            Heights = new[] { new[] { 1, 4 }, new[] { 4, 4 }, new[] { 0, 4 } },
            Targets = new[] { new[] { 2, 0 }, new[] { 1, 1 }, new[] { 2, 2 } },
            ThrowsInitialized = true,
            HasSelection = true,
            SelectedPerson = 2,
            SelectedBeat = 0,
            CellsStep = 3,
            StepsVersion = 4,
            VisitedSteps = new[] { 0, 1, 2, 3 },
            DisplayMode = "Global",
        };
        var json = System.Text.Json.JsonSerializer.Serialize(state);
        var encoded = Convert
            .ToBase64String(System.Text.Encoding.UTF8.GetBytes(json))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
        await page.GotoAsync(
            new Uri(
                E2EBaseUrl.FromFixture(Host.Fixture),
                "siteswap-lab?state=" + encoded
            ).AbsoluteUri
        );
        var slots = page.Locator(".lab-passing-overview .passing-throw-row .feeding-beat");
        await Assertions.Expect(slots).ToHaveCountAsync(6, new() { Timeout = 60000 });
        await Assertions
            .Expect(slots.Nth(0))
            .ToHaveClassAsync(new System.Text.RegularExpressions.Regex("is-incoming"));
        await Assertions
            .Expect(slots.Nth(4))
            .ToHaveClassAsync(new System.Text.RegularExpressions.Regex("collision"));
        await slots.Nth(0).TapAsync();
        await Assertions
            .Expect(slots.Nth(4))
            .ToHaveClassAsync(new System.Text.RegularExpressions.Regex("is-landing"));
        await Assertions
            .Expect(slots.Nth(4))
            .ToHaveClassAsync(new System.Text.RegularExpressions.Regex("collision"));
        if (
            width == 360
            && Environment.GetEnvironmentVariable("THROW_TABLE_SCREENSHOT") is { } path
        )
            await page.ScreenshotAsync(
                new()
                {
                    Path = path.Replace(".png", "-result.png", StringComparison.Ordinal),
                    Animations = ScreenshotAnimations.Disabled,
                }
            );
    }
}
