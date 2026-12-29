using FluentAssertions;
using Microsoft.Playwright;
using NUnit.Framework;

namespace Siteswaps.E2ETests.Functional;

[TestFixture]
[Category("Ui")]
public sealed class FeedingHandOrderTests : E2ETestBase
{
    [Test]
    public async Task Five_Targets_Fit_In_One_Row_On_A_Phone()
    {
        await using var session = await WizardBrowserSession.CreateAsync(Host.Fixture);
        var page = session.Page;
        await page.SetViewportSizeAsync(360, 800);
        await page.GotoAsync(
            new Uri(E2EBaseUrl.FromFixture(Host.Fixture), "siteswap-lab").AbsoluteUri
        );
        var steppers = page.Locator(".lab-config-field .wizard-stepper-btn");
        await steppers.Nth(1).ClickAsync();
        await steppers.Nth(1).ClickAsync();
        var rows = page.Locator(".lab-timezone-table tbody tr");
        await Assertions.Expect(rows).ToHaveCountAsync(5);
        for (var index = 1; index < 5; index++)
        {
            for (var step = 0; step < 5; step++)
            {
                var active = rows.Nth(index).Locator("[data-timezone]");
                if (await active.GetAttributeAsync("data-timezone") == "0")
                    break;
                await rows.Nth(index).Locator("th").ClickAsync();
            }
        }
        await page.GetByRole(AriaRole.Button, new() { Name = "Weiter", Exact = true }).ClickAsync();
        await page.Locator(".lab-passing-overview button.feeding-beat").Nth(1).ClickAsync();
        var targets = page.Locator(".lab-throw-target");
        await Assertions.Expect(targets).ToHaveCountAsync(5);
        var first = await targets.First.BoundingBoxAsync() ?? throw new InvalidOperationException();
        for (var index = 0; index < 5; index++)
        {
            var box = await targets.Nth(index).BoundingBoxAsync()
                ?? throw new InvalidOperationException();
            box.Y.Should().BeApproximately(first.Y, 1);
            box.Width.Should().BeGreaterThanOrEqualTo(40);
            box.Height.Should().BeGreaterThanOrEqualTo(40);
        }
    }

    [Test]
    public async Task Mobile_HandOrder_Can_Be_Changed_By_Touch_And_Stored_In_The_Link()
    {
        var browser = Host.Fixture.Context?.Browser ?? throw new InvalidOperationException();
        await using var context = await browser.NewContextAsync(
            new BrowserNewContextOptions
            {
                IsMobile = true,
                HasTouch = true,
                ViewportSize = new ViewportSize { Width = 360, Height = 800 },
            }
        );
        await BlazorTestServerProxy.InstallAsync(context, Host.Fixture);
        await E2ECulture.InstallAsync(context);
        var page = await context.NewPageAsync();
        await page.GotoAsync(
            new Uri(E2EBaseUrl.FromFixture(Host.Fixture), "siteswap-lab").AbsoluteUri
        );
        await page.GetByRole(AriaRole.Button, new() { Name = "Weiter", Exact = true }).ClickAsync();
        var editor = page.Locator(".hand-order-editor");
        await Assertions.Expect(editor).ToHaveAttributeAsync("data-drag-ready", "true");
        await editor.Locator("summary").TapAsync();
        var rows = editor.Locator("li");
        await Assertions.Expect(rows).ToHaveCountAsync(6);
        var sourceHandle = rows.Nth(0).Locator(".hand-drag");
        var targetHandle = rows.Nth(1).Locator(".hand-drag");
        await sourceHandle.ScrollIntoViewIfNeededAsync();
        await editor.EvaluateAsync(
            """
            element => {
              element.addEventListener("pointermove", event => {
                if (event.pointerType === "touch" && element.hasPointerCapture(event.pointerId))
                  window.__handTouchTarget = document.elementFromPoint(event.clientX, event.clientY)
                    ?.closest("[data-hand]")?.dataset.hand;
              });
              return new Promise(resolve => requestAnimationFrame(() => requestAnimationFrame(resolve)));
            }
            """
        );
        var start = await sourceHandle.BoundingBoxAsync() ?? throw new InvalidOperationException();
        var end = await targetHandle.BoundingBoxAsync() ?? throw new InvalidOperationException();
        start.Width.Should().BeGreaterThanOrEqualTo(44);
        start.Height.Should().BeGreaterThanOrEqualTo(44);
        var cdp = await context.NewCDPSessionAsync(page);
        await cdp.SendAsync(
            "Input.dispatchTouchEvent",
            new Dictionary<string, object>
            {
                ["type"] = "touchStart",
                ["touchPoints"] = new[]
                {
                    new { x = start.X + start.Width / 2, y = start.Y + start.Height / 2 },
                },
            }
        );
        await cdp.SendAsync(
            "Input.dispatchTouchEvent",
            new Dictionary<string, object>
            {
                ["type"] = "touchMove",
                ["touchPoints"] = new[]
                {
                    new { x = end.X + end.Width / 2, y = end.Y + end.Height / 2 },
                },
            }
        );
        await page.WaitForFunctionAsync("() => window.__handTouchTarget === '2'");
        await cdp.SendAsync(
            "Input.dispatchTouchEvent",
            new Dictionary<string, object>
            {
                ["type"] = "touchEnd",
                ["touchPoints"] = Array.Empty<object>(),
            }
        );
        await Assertions.Expect(rows.Nth(0)).ToHaveAttributeAsync("data-hand", "2");
        await rows.Nth(0).Locator("input").UncheckAsync();
        await Assertions.Expect(rows.Nth(0).Locator("input")).Not.ToBeCheckedAsync();
        var url = page.Url;
        await page.ReloadAsync();
        await editor.Locator("summary").TapAsync();
        await Assertions.Expect(rows.Nth(0)).ToHaveAttributeAsync("data-hand", "2");
        await Assertions.Expect(rows.Nth(0).Locator("input")).Not.ToBeCheckedAsync();
        page.Url.Should().Contain("state=");
        url.Should().Contain("state=");
    }
}
