using Microsoft.Playwright;
using NUnit.Framework;
using PlaywrightTesting.Infrastructure;

namespace Siteswaps.E2ETests.Functional;

[TestFixture]
[Category("Ui")]
public sealed class StateGraphEditorTests : E2ETestBase
{
    [Test]
    public async Task TouchCanSelectNodesAndPanTheGraph()
    {
        var browser = Host.Fixture.Context?.Browser
            ?? throw new InvalidOperationException("Playwright browser is not available.");
        await using var context = await browser.NewContextAsync(
            new BrowserNewContextOptions
            {
                IsMobile = true,
                HasTouch = true,
                ViewportSize = new ViewportSize { Width = 390, Height = 844 },
            }
        );
        await BlazorTestServerProxy.InstallAsync(context, Host.Fixture);
        await E2ECulture.InstallAsync(context);
        var page = await context.NewPageAsync();
        await page.GotoAsync(
            new Uri(E2EBaseUrl.FromFixture(Host.Fixture), "state-graph-editor").AbsoluteUri
        );
        var graph = page.Locator(".state-network[data-ready=true]");
        await Assertions.Expect(graph).ToBeVisibleAsync(new() { Timeout = 60000 });
        await graph.ScrollIntoViewIfNeededAsync();
        var box = (await graph.BoundingBoxAsync())!;
        var point = await NodePosition(graph, "11");
        await page.Touchscreen.TapAsync((float)(box.X + point[0]), (float)(box.Y + point[1]));
        await Assertions.Expect(page.Locator(".walk-steps button")).ToHaveCountAsync(1);

        var handle = await graph.ElementHandleAsync();
        await page.WaitForFunctionAsync(
            "async el => { const module = await import('/_content/Siteswaps.Components/stateGraphEditor.js'); const p = module.getNodePosition(el, '11'); return Math.hypot(p.x - el.clientWidth / 2, p.y - el.clientHeight / 2) < 12; }",
            handle
        );
        await page.GetByRole(AriaRole.Button, new() { Name = "2 → 111" }).ClickAsync();
        await Assertions.Expect(page.Locator(".state-result strong")).ToHaveTextAsync("42");

        var before = await graph.EvaluateAsync<double[]>(
            "async el => {  const module = await import('/_content/Siteswaps.Components/stateGraphEditor.js'); const p = module.getViewport(el).position; return [p.x, p.y];  }"
        );
        var cdp = await context.NewCDPSessionAsync(page);
        var x = box.X + 25;
        var y = box.Y + 25;
        await cdp.SendAsync(
            "Input.dispatchTouchEvent",
            new Dictionary<string, object>
            {
                ["type"] = "touchStart",
                ["touchPoints"] = new[] { new { x, y } },
            }
        );
        for (var step = 1; step <= 6; step++)
        {
            await Task.Delay(50);
            await cdp.SendAsync(
                "Input.dispatchTouchEvent",
                new Dictionary<string, object>
                {
                    ["type"] = "touchMove",
                    ["touchPoints"] = new[] { new { x = x + step * 12, y = y + step * 8 } },
                }
            );
        }
        await Task.Delay(50);
        await cdp.SendAsync(
            "Input.dispatchTouchEvent",
            new Dictionary<string, object>
            {
                ["type"] = "touchEnd",
                ["touchPoints"] = Array.Empty<object>(),
            }
        );
        await Task.Delay(100);
        var after = await graph.EvaluateAsync<double[]>(
            "async el => {  const module = await import('/_content/Siteswaps.Components/stateGraphEditor.js'); const p = module.getViewport(el).position; return [p.x, p.y];  }"
        );
        var hit = await page.EvaluateAsync<string>(
            "p => document.elementFromPoint(p.x, p.y)?.outerHTML.slice(0, 100)",
            new { x, y }
        );
        Assert.That(
            Math.Abs(after[0] - before[0]) + Math.Abs(after[1] - before[1]),
            Is.GreaterThan(10),
            $"box={box.X},{box.Y} {box.Width}x{box.Height}, hit={hit}, before={string.Join(",", before)}, after={string.Join(",", after)}"
        );
    }

    private static Task<double[]> NodePosition(ILocator graph, string id) =>
        graph.EvaluateAsync<double[]>(
            "async (el, id) => { const module = await import('/_content/Siteswaps.Components/stateGraphEditor.js'); const p = module.getNodePosition(el, id); return [p.x, p.y]; }",
            id
        );

    [Test]
    public async Task UrlRestoresWalkOnReloadAndBrowserBack()
    {
        await using var session = await WizardBrowserSession.CreateAsync(Host.Fixture);
        var page = session.Page;
        var url = new Uri(
            E2EBaseUrl.FromFixture(Host.Fixture),
            "state-graph-editor?objects=3&max=5&start=7&throws=4"
        ).AbsoluteUri;
        await page.GotoAsync(url);
        await Assertions
            .Expect(page.Locator(".walk-steps button"))
            .ToHaveCountAsync(1, new() { Timeout = 60000 });
        await page.ReloadAsync();
        await Assertions.Expect(page.Locator(".walk-steps button")).ToHaveCountAsync(1);
        await page.GetByRole(AriaRole.Button, new() { Name = "2 → 111" }).ClickAsync();
        await Assertions.Expect(page.Locator(".state-result strong")).ToHaveTextAsync("42");
        await page.ReloadAsync();
        await Assertions.Expect(page.Locator(".state-result strong")).ToHaveTextAsync("42");
        await page.GetByRole(AriaRole.Button, new() { Name = "Rückgängig" }).ClickAsync();
        await Assertions.Expect(page.Locator(".state-result")).ToHaveCountAsync(0);
        await page.GoBackAsync();
        await Assertions.Expect(page.Locator(".state-result strong")).ToHaveTextAsync("42");
    }

    [Test]
    public async Task WalkCanBeClosedEditedAndOpenedOnPhone()
    {
        await using var session = await WizardBrowserSession.CreateAsync(Host.Fixture);
        var page = session.Page;
        await page.SetViewportSizeAsync(360, 800);
        await page.GotoAsync(
            new Uri(E2EBaseUrl.FromFixture(Host.Fixture), "state-graph-editor").AbsoluteUri
        );

        await Assertions
            .Expect(page.Locator(".state-edge"))
            .ToHaveCountAsync(3, new() { Timeout = 60000 });
        await Assertions
            .Expect(page.Locator(".state-network[data-ready=true] canvas"))
            .ToBeVisibleAsync(new() { Timeout = 60000 });
        await page.Locator(".state-edge").Nth(1).ClickAsync();
        await Assertions.Expect(page.Locator(".state-edge")).ToHaveCountAsync(3);
        await Assertions.Expect(page.Locator(".walk-steps button")).ToHaveCountAsync(1);
        await page.GetByRole(AriaRole.Button, new() { Name = "2 → 111" }).ClickAsync();
        await Assertions.Expect(page.Locator(".state-result strong")).ToHaveTextAsync("42");

        await page.GetByRole(AriaRole.Button, new() { Name = "Rückgängig" }).ClickAsync();
        await Assertions.Expect(page.Locator(".state-result")).ToHaveCountAsync(0);
        await page.GetByRole(AriaRole.Button, new() { Name = "1 · 4" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "3 → 111" }).ClickAsync();
        await Assertions.Expect(page.Locator(".state-result strong")).ToHaveTextAsync("3");
        await page.GetByRole(AriaRole.Link, new() { Name = "Siteswap anzeigen" }).ClickAsync();
        await page.WaitForURLAsync("**/details?s=3");
    }
}
