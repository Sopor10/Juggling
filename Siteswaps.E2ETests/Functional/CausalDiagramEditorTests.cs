using FluentAssertions;
using Microsoft.Playwright;
using NUnit.Framework;
using PlaywrightTesting.Infrastructure;
using Program = Siteswaps.E2ETests.Server.Program;

namespace Siteswaps.E2ETests.Functional;

[TestFixture]
[Category("Ui")]
public sealed class CausalDiagramEditorTests : E2ETestBase
{
    [Test]
    public async Task CustomFeedingState_PersistsAndRestoresCompleteDeeplink()
    {
        await using var session = await WizardBrowserSession.CreateAsync(Host.Fixture);
        var baseUri = E2EBaseUrl.FromFixture(Host.Fixture);
        await OpenEditor(session.Page, baseUri);

        await session.Page.Locator(".diagram-options summary").ClickAsync();
        await SelectPresetAsync(session.Page, "feeding-7-5");
        await session.Page.Locator(".juggler-add-target[data-juggler-id='P2']").ClickAsync();
        await OpenDiagramOptions(session.Page);
        await session.Page.Locator(".diagram-options").GetByLabel("Wiederholungen").FillAsync("3");
        await session
            .Page.Locator(".diagram-options")
            .GetByLabel("Wiederholungen")
            .PressAsync("Tab");
        await session.Page.GetByLabel("Einrasten").UncheckAsync();
        var sourceNode = session.Page.Locator(".throw-hit-target").First;
        await sourceNode.FocusAsync();
        await sourceNode.PressAsync("Enter");
        await Assertions.Expect(session.Page.Locator(".node-inspector")).ToHaveCountAsync(0);
        (await session.Page.TitleAsync()).Should().Be("Kausaldiagramm-Editor");
        (await session.Page.GetByLabel("Jongleurname").CountAsync()).Should().Be(0);
        (await session.Page.GetByLabel("Zyklus", new() { Exact = true }).CountAsync())
            .Should()
            .Be(0);
        (await session.Page.Locator(".node-inspector input[type=number]").CountAsync())
            .Should()
            .Be(0);
        (
            await session
                .Page.GetByRole(AriaRole.Button, new() { Name = "Pfeil hinzufügen" })
                .CountAsync()
        )
            .Should()
            .Be(0);
        (
            await session
                .Page.GetByRole(AriaRole.Heading, new() { Name = "Kausaldiagramm-Editor" })
                .CountAsync()
        )
            .Should()
            .Be(0);
        (
            await session
                .Page.GetByRole(AriaRole.Button, new() { Name = "Link kopieren" })
                .CountAsync()
        )
            .Should()
            .Be(0);

        var url = session.Page.Url;
        url.Should().Contain("state=j4.");
        url.Length.Should().BeLessThan(2_048);
        var sharedPage = await session.Context.NewPageAsync();
        var browserErrors = new List<string>();
        var consoleErrors = new List<string>();
        sharedPage.PageError += (_, error) => browserErrors.Add(error);
        sharedPage.Console += (_, message) =>
        {
            if (message.Type == "error")
                consoleErrors.Add(message.Text);
        };
        var response = await sharedPage.GotoAsync(
            url,
            new PageGotoOptions { WaitUntil = WaitUntilState.Load }
        );
        await sharedPage.Locator(".diagram-options summary").ClickAsync();
        try
        {
            await sharedPage
                .Locator(".diagram-options")
                .GetByLabel("Diagrammvorlage")
                .WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });
        }
        catch (PlaywrightException exception)
        {
            throw new AssertionException(
                $"status={response?.Status}; url={sharedPage.Url}; errors={string.Join(" | ", browserErrors)}; console={string.Join(" | ", consoleErrors)}; body={await sharedPage.Locator("body").InnerTextAsync()}; {exception.Message}"
            );
        }
        (await sharedPage.Locator(".juggler-add-target[data-juggler-id='P2']").CountAsync())
            .Should()
            .Be(1);
        (
            await sharedPage
                .Locator(".diagram-options")
                .GetByLabel("Wiederholungen")
                .InputValueAsync()
        )
            .Should()
            .Be("3");
        (await sharedPage.GetByLabel("Einrasten").IsCheckedAsync()).Should().BeFalse();
        (await sharedPage.Locator(".throw-hit-target").CountAsync()).Should().Be(36);
        (await sharedPage.Locator(".causal-arrow").CountAsync()).Should().BeGreaterThan(0);
    }

    [Test]
    public async Task UnlinkedFeedingThrow_DoesNotDisplayAnIndependentHeight()
    {
        await using var session = await WizardBrowserSession.CreateAsync(Host.Fixture);
        await OpenEditor(session.Page, E2EBaseUrl.FromFixture(Host.Fixture));
        await session.Page.Locator(".diagram-options summary").ClickAsync();
        await SelectPresetAsync(session.Page, "custom");
        await session.Page.Locator(".juggler-add-target[data-juggler-id='A']").PressAsync("Enter");

        var unlinkedThrow = session.Page.Locator(".throw-hit-target").Last;
        await unlinkedThrow.FocusAsync();
        var throwId = await unlinkedThrow.GetAttributeAsync("data-throw-id");
        await Assertions
            .Expect(session.Page.Locator($".pd-node-label[data-throw-id='{throwId}']").First)
            .ToHaveTextAsync("—");
        (await session.Page.Locator(".node-inspector").CountAsync()).Should().Be(0);
        (await unlinkedThrow.GetAttributeAsync("aria-label")).Should().Contain("Wurf —");

        (await session.Page.Locator(".node-inspector input[type=number]").CountAsync())
            .Should()
            .Be(0);

        await SelectPresetAsync(session.Page, "custom");
        await session.Page.Locator(".juggler-add-target[data-juggler-id='A']").PressAsync("Enter");
        await session.Page.Locator(".juggler-add-target[data-juggler-id='A']").PressAsync("Enter");
        (await session.Page.Locator(".node-inspector").CountAsync()).Should().Be(0);
    }

    [Test]
    public async Task PassistAnimation_UsesMappedEditorStateAndShowsUnavailableForIncompleteGraph()
    {
        await using var session = await WizardBrowserSession.CreateAsync(Host.Fixture);
        await OpenEditor(session.Page, E2EBaseUrl.FromFixture(Host.Fixture));
        var animation = session.Page.Locator(".causal-editor-animation");
        await Assertions.Expect(animation).ToBeVisibleAsync();
        var stage = animation.Locator(".passist-animation-stage");
        await Assertions.Expect(stage).ToBeVisibleAsync();
        await Assertions
            .Expect(stage.Locator(".test-passist-widget"))
            .ToHaveAttributeAsync("data-time-scale", "2");
        await Assertions
            .Expect(stage.Locator(".test-passist-widget"))
            .ToHaveAttributeAsync("data-throws", "60");

        await SelectPresetAsync(session.Page, "siteswap-3");
        await Assertions.Expect(stage).ToBeVisibleAsync();
        await Assertions
            .Expect(stage.Locator(".test-passist-widget"))
            .ToHaveAttributeAsync("data-time-scale", "1");
        await SelectPresetAsync(session.Page, "custom");
        await Assertions
            .Expect(animation.GetByRole(AriaRole.Status))
            .ToContainTextAsync("nicht als Passist-Animation dargestellt werden");
        await Assertions.Expect(animation.Locator(".passist-animation-stage")).ToHaveCountAsync(0);

        await SelectPresetAsync(session.Page, "feeding-7-5");
        await Assertions.Expect(stage).ToBeVisibleAsync();
        await Assertions
            .Expect(stage.Locator(".test-passist-widget"))
            .ToHaveAttributeAsync("data-throws", "24");
    }

    [Test]
    public async Task MobileViewport_HasScrollableTimelineLargeTouchTargetsAndVisibleKeyboardFocus()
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
        var baseUri = E2EBaseUrl.FromFixture(Host.Fixture);
        await OpenEditor(page, baseUri);

        var metrics = await page.EvaluateAsync<MobileDiagramMetrics>(
            """
            () => {
            const scroller = document.querySelector('.diagram-scroll');
            const canvas = document.querySelector('.diagram-canvas');
            const target = document.querySelector('.throw-hit-target');
            const box = target.getBoundingClientRect();
            return {
                clientWidth: scroller.clientWidth,
                scrollWidth: scroller.scrollWidth,
                touchAction: getComputedStyle(canvas).touchAction,
                targetWidth: box.width,
                targetHeight: box.height
            };
            }
            """
        );
        metrics.ScrollWidth.Should().BeGreaterThan(metrics.ClientWidth);
        metrics.TouchAction.Should().Be("pan-x pan-y");
        metrics.TargetWidth.Should().BeGreaterThanOrEqualTo(44);
        metrics.TargetHeight.Should().BeGreaterThanOrEqualTo(44);

        var scroller = page.Locator(".diagram-scroll");
        await scroller.ScrollIntoViewIfNeededAsync();
        await scroller.EvaluateAsync("node => node.scrollLeft = 0");
        var swipePoint = await page.EvaluateAsync<SwipePoint>(
            """
            () => {
              const scroller = document.querySelector('.diagram-scroll').getBoundingClientRect();
              const svg = document.querySelector('.diagram-canvas').getBoundingClientRect();
              for (let y = Math.max(2, svg.top + 2); y < Math.min(window.innerHeight - 2, svg.bottom - 2); y += 8) {
                for (let x = Math.max(2, scroller.left + 2); x < Math.min(window.innerWidth - 2, scroller.right - 2); x += 8) {
                  const tag = document.elementFromPoint(x, y)?.tagName ?? '';
                  if (tag === 'svg') return { x, y, tag };
                }
              }
              return { x: 0, y: 0, tag: '' };
            }
            """
        );
        swipePoint.Tag.Should().Be("svg");
        var swipeX = swipePoint.X;
        var swipeY = swipePoint.Y;
        var cdp = await context.NewCDPSessionAsync(page);
        await DispatchTouch(cdp, "touchStart", swipeX, swipeY);
        await DispatchTouch(cdp, "touchMove", swipeX - 120, swipeY);
        await DispatchTouchEnd(cdp);
        await page.WaitForTimeoutAsync(100);
        var scrollLeft = await scroller.EvaluateAsync<double>("node => node.scrollLeft");
        scrollLeft.Should().BeGreaterThan(0);

        var target = page.Locator(".throw-hit-target").First;
        await scroller.EvaluateAsync("node => node.scrollLeft = 0");
        await target.EvaluateAsync(
            "node => node.addEventListener('pointerdown', event => window.__touchDragDownPrevented = event.defaultPrevented)"
        );
        await page.Locator(".diagram-canvas")
            .EvaluateAsync(
                "svg => svg.addEventListener('gotpointercapture', event => window.__touchDragSvgCaptured = svg.hasPointerCapture(event.pointerId))"
            );
        await target.FocusAsync();
        var positionBeforeArrow = await target.GetAttributeAsync("cx");
        var urlBeforeArrow = page.Url;
        await target.PressAsync("ArrowRight");
        await Assertions.Expect(target).Not.ToHaveAttributeAsync("cx", positionBeforeArrow!);
        page.Url.Should().NotBe(urlBeforeArrow);
        await target.EvaluateAsync("node => node.blur()");
        await scroller.EvaluateAsync("node => node.scrollLeft = 0");
        var targetBox = await target.BoundingBoxAsync()
            ?? throw new InvalidOperationException("The throw target has no layout box.");
        var startX = targetBox.X + targetBox.Width / 2;
        var startY = targetBox.Y + targetBox.Height / 2;
        var urlBeforeTouchDrag = page.Url;
        var positionBeforeTouchDrag = await target.GetAttributeAsync("cx");
        var scrollLeftBeforeTouchDrag = await scroller.EvaluateAsync<double>(
            "node => node.scrollLeft"
        );
        var scrollTopBeforeTouchDrag = await page.EvaluateAsync<double>("() => window.scrollY");
        await DispatchTouch(cdp, "touchStart", startX, startY);
        await DispatchTouch(cdp, "touchMove", startX + 35, startY);
        await DispatchTouch(cdp, "touchMove", startX + 80, startY);
        await DispatchTouchEnd(cdp);
        await page.WaitForTimeoutAsync(150);
        (await page.EvaluateAsync<bool>("() => window.__touchDragDownPrevented")).Should().BeTrue();
        page.Url.Should().NotBe(urlBeforeTouchDrag);
        var positionAfterTouchDrag = await target.GetAttributeAsync("cx");
        positionAfterTouchDrag.Should().NotBe(positionBeforeTouchDrag);
        (await page.EvaluateAsync<bool>("() => window.__touchDragSvgCaptured")).Should().BeTrue();
        await Assertions.Expect(page.Locator(".pd-node.selected")).ToHaveCountAsync(2);
        (await scroller.EvaluateAsync<double>("node => node.scrollLeft"))
            .Should()
            .Be(scrollLeftBeforeTouchDrag);
        (await page.EvaluateAsync<double>("() => window.scrollY"))
            .Should()
            .Be(scrollTopBeforeTouchDrag);
    }

    [Test]
    public async Task MobileTimeline_TwentyRepetitionsKeepNodesSpacedAndFocusableAfterScroll()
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
        await OpenEditor(page, E2EBaseUrl.FromFixture(Host.Fixture));
        await SelectPresetAsync(page, "feeding-7-5");
        await OpenDiagramOptions(page);
        var repetitions = page.Locator(".diagram-options").GetByLabel("Wiederholungen");
        await repetitions.FillAsync("20");
        await repetitions.PressAsync("Tab");

        var scroller = page.Locator(".diagram-scroll");
        await scroller.EvaluateAsync("node => node.scrollLeft = node.scrollWidth");
        var scrollLeft = await scroller.EvaluateAsync<double>("node => node.scrollLeft");
        scrollLeft.Should().BeGreaterThan(0);
        var lastThrow = page.Locator(".throw-hit-target").Last;
        await lastThrow.FocusAsync();
        var visibleBox = await lastThrow.BoundingBoxAsync()
            ?? throw new InvalidOperationException("The final repeated throw is not laid out.");
        var visibleCenterX = visibleBox.X + visibleBox.Width / 2;
        visibleCenterX.Should().BeGreaterThan(0);
        visibleCenterX.Should().BeLessThan(390);
        var lastPosition = await lastThrow.GetAttributeAsync("cx");
        var urlBeforeArrow = page.Url;
        await lastThrow.PressAsync("ArrowRight");
        await Assertions.Expect(lastThrow).Not.ToHaveAttributeAsync("cx", lastPosition!);
        page.Url.Should().NotBe(urlBeforeArrow);
    }

    private static async Task OpenDiagramOptions(IPage page)
    {
        var options = page.Locator(".diagram-options");
        if (!await options.EvaluateAsync<bool>("element => element.open"))
            await options.Locator("summary").ClickAsync();
    }

    private static async Task SelectPresetAsync(IPage page, string presetId)
    {
        await OpenDiagramOptions(page);
        await page.Locator($".diagram-options [data-preset-id='{presetId}']").ClickAsync();
    }

    private static async Task OpenEditor(IPage page, Uri baseUri)
    {
        var pageErrors = new List<string>();
        var consoleErrors = new List<string>();
        var failedResponses = new List<string>();
        page.PageError += (_, error) => pageErrors.Add(error);
        page.Console += (_, message) =>
        {
            if (message.Type == "error")
                consoleErrors.Add(message.Text);
        };
        page.Response += (_, response) =>
        {
            if (response.Status >= 400)
                failedResponses.Add($"{response.Status} {response.Url}");
        };
        await page.Context.RouteAsync(
            "https://passist.org/api/animation-widget-standalone.mjs",
            route =>
                route.FulfillAsync(
                    new RouteFulfillOptions
                    {
                        Status = 200,
                        ContentType = "text/javascript",
                        Headers = new Dictionary<string, string>
                        {
                            ["Access-Control-Allow-Origin"] = "*",
                        },
                        Body = """
                        export default class AnimationWidget {
                          constructor({ target, props }) { this.target = target; this.props = props; this.render(); }
                          render() {
                            this.el?.remove();
                            this.el = document.createElement('div');
                            this.el.className = 'test-passist-widget';
                            this.el.dataset.throws = String(this.props.jif.throws?.length ?? 0);
                            this.el.dataset.timeScale = String(this.props.jif.timeStretchFactor ?? 0);
                            this.target.appendChild(this.el);
                          }
                          $set(props) { this.props = { ...this.props, ...props }; this.render(); }
                          $destroy() { this.el?.remove(); }
                        }
                        """,
                    }
                )
        );
        var response = await page.GotoAsync(
            new Uri(baseUri, "causal-diagram-editor").ToString(),
            new PageGotoOptions { WaitUntil = WaitUntilState.Load }
        );
        await Assertions.Expect(page.Locator(".passist-animation")).ToHaveCountAsync(0);
        await page.GetByRole(AriaRole.Button, new() { Name = "Weiter zum Diagramm" }).ClickAsync();
        var diagram = page.Locator(".diagram-scroll");
        try
        {
            await diagram.WaitForAsync(
                new LocatorWaitForOptions { State = WaitForSelectorState.Visible, Timeout = 30_000 }
            );
        }
        catch (TimeoutException)
        {
            throw new InvalidOperationException(
                $"Editor page did not render: base={baseUri}; url={page.Url}; status={response?.Status}; contentType={response?.Headers.GetValueOrDefault("content-type")}; body={await page.Locator("body").InnerTextAsync()}; pageErrors={string.Join(" | ", pageErrors)}; consoleErrors={string.Join(" | ", consoleErrors)}; failedResponses={string.Join(" | ", failedResponses)}"
            );
        }
    }

    private static Task<System.Text.Json.JsonElement?> DispatchTouch(
        ICDPSession cdp,
        string type,
        double x,
        double y
    ) =>
        cdp.SendAsync(
            "Input.dispatchTouchEvent",
            new Dictionary<string, object>
            {
                ["type"] = type,
                ["touchPoints"] = new object[]
                {
                    new Dictionary<string, object>
                    {
                        ["id"] = 1,
                        ["x"] = x,
                        ["y"] = y,
                        ["radiusX"] = 2,
                        ["radiusY"] = 2,
                    },
                },
            }
        );

    private static Task<System.Text.Json.JsonElement?> DispatchTouchEnd(ICDPSession cdp) =>
        cdp.SendAsync(
            "Input.dispatchTouchEvent",
            new Dictionary<string, object>
            {
                ["type"] = "touchEnd",
                ["touchPoints"] = Array.Empty<object>(),
            }
        );

    private sealed class MobileDiagramMetrics
    {
        public double ClientWidth { get; set; }
        public double ScrollWidth { get; set; }
        public string TouchAction { get; set; } = "";
        public double TargetWidth { get; set; }
        public double TargetHeight { get; set; }
    }

    private sealed class SwipePoint
    {
        public double X { get; set; }
        public double Y { get; set; }
        public string Tag { get; set; } = "";
    }
}
