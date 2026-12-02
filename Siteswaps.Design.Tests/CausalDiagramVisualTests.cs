using FluentAssertions;
using Microsoft.Playwright;
using NUnit.Framework;
using Siteswaps.Design.Tests.Infrastructure;
using Siteswaps.E2ETests;

namespace Siteswaps.Design.Tests;

[TestFixture]
[Category("Ui")]
public sealed class CausalDiagramVisualTests
{
    [Test]
    public async Task FeedingPresetRendersVisibleBrandStyledNodesOnEachTimeline()
    {
        await using var session = await WizardBrowserSession.CreateAsync(
            SharedE2EHostFixture.Host.Fixture
        );
        await OpenEditorAsync(session.Page);
        await SelectPresetAsync(session.Page, "feeding-7-5");

        var geometryJson = await session.Page.EvaluateAsync<string>(
            """
            () => {
              const scroller = document.querySelector('.diagram-scroll');
              const scrollerBox = scroller.getBoundingClientRect();
              const nodes = [...document.querySelectorAll('.diagram-canvas circle.pd-node')];
              const rows = [...new Set(nodes.map(node => node.getAttribute('cy')))].map(cy => {
                const rowNodes = nodes.filter(node => node.getAttribute('cy') === cy);
                const sample = rowNodes[0];
                const rect = sample.getBoundingClientRect();
                const style = getComputedStyle(sample);
                return { cy: Number(cy), jugglerId: sample.dataset.jugglerId,
                  count: rowNodes.length, diameter: rect.width, left: rect.left,
                  fill: style.fill, stroke: style.stroke, strokeWidth: style.strokeWidth };
              });
              return JSON.stringify({ scrollLeft: scroller.scrollLeft, scrollerLeft: scrollerBox.left, rows });
            }
            """
        );
        using var geometry = System.Text.Json.JsonDocument.Parse(geometryJson);
        var root = geometry.RootElement;
        root.GetProperty("scrollLeft").GetDouble().Should().Be(0);
        var rows = root.GetProperty("rows").EnumerateArray().ToArray();
        rows.Should().HaveCount(2);
        rows.Select(row => row.GetProperty("count").GetInt32()).Should().ContainInOrder(14, 10);
        var scrollerLeft = root.GetProperty("scrollerLeft").GetDouble();
        rows.Should()
            .AllSatisfy(row =>
            {
                row.GetProperty("diameter").GetDouble().Should().Be(40);
                row.GetProperty("fill").GetString().Should().NotBe("rgba(0, 0, 0, 0)");
                row.GetProperty("stroke").GetString().Should().Be("rgb(60, 40, 109)");
                row.GetProperty("strokeWidth").GetString().Should().Be("2px");
                row.GetProperty("left").GetDouble().Should().BeGreaterThan(scrollerLeft);
            });
    }

    [Test]
    public async Task RepeatedTimelineKeepsNodesSpacedAndAppliesBrandFocusColor()
    {
        await using var session = await WizardBrowserSession.CreateAsync(
            SharedE2EHostFixture.Host.Fixture
        );
        await OpenEditorAsync(session.Page);
        await SelectPresetAsync(session.Page, "feeding-7-5");
        await OpenDiagramOptionsAsync(session.Page);
        var repetitions = session.Page.Locator(".diagram-options").GetByLabel("Wiederholungen");
        await repetitions.FillAsync("20");
        await repetitions.PressAsync("Tab");

        var geometry = await session.Page.EvaluateAsync<TimelineGeometry>(
            """
            () => {
              const svg = document.querySelector('.diagram-canvas');
              const targets = [...document.querySelectorAll('.throw-hit-target')];
              return {
                clientWidth: document.querySelector('.diagram-scroll').clientWidth,
                scrollWidth: document.querySelector('.diagram-scroll').scrollWidth,
                svgWidth: svg.getBoundingClientRect().width,
                targetDiameter: targets[0].getBoundingClientRect().width,
                centerGap: Math.abs(Number(targets[1].getAttribute('cx')) - Number(targets[0].getAttribute('cx')))
              };
            }
            """
        );

        geometry.ScrollWidth.Should().BeGreaterThan(geometry.ClientWidth);
        geometry.SvgWidth.Should().BeGreaterThan(10_000);
        geometry.TargetDiameter.Should().BeGreaterThanOrEqualTo(44);
        geometry.CenterGap.Should().BeGreaterThanOrEqualTo(geometry.TargetDiameter);

        var target = session.Page.Locator(".throw-hit-target").First;
        await target.FocusAsync();
        var focusStroke = await target.EvaluateAsync<string>(
            "node => getComputedStyle(node).stroke"
        );
        focusStroke.Should().Be("rgb(0, 179, 255)");
    }

    private static async Task OpenEditorAsync(IPage page)
    {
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
                        Body =
                            "export default class AnimationWidget { constructor({target}) { this.target = target; } $set() {} $destroy() {} }",
                    }
                )
        );
        await page.GotoAsync(
            new Uri(
                E2EBaseUrl.FromFixture(SharedE2EHostFixture.Host.Fixture),
                "causal-diagram-editor"
            ).AbsoluteUri,
            new PageGotoOptions { WaitUntil = WaitUntilState.Load }
        );
        await page.GetByRole(AriaRole.Button, new() { Name = "Weiter zum Diagramm" }).ClickAsync();
        await page.Locator(".diagram-scroll").WaitForAsync();
    }

    private static async Task SelectPresetAsync(IPage page, string presetId)
    {
        await OpenDiagramOptionsAsync(page);
        await page.Locator($".diagram-options [data-preset-id='{presetId}']").ClickAsync();
    }

    private static async Task OpenDiagramOptionsAsync(IPage page)
    {
        var options = page.Locator(".diagram-options");
        if (!await options.EvaluateAsync<bool>("element => element.open"))
        {
            await options.Locator("summary").ClickAsync();
        }
    }

    private sealed class TimelineGeometry
    {
        public double ClientWidth { get; set; }
        public double ScrollWidth { get; set; }
        public double SvgWidth { get; set; }
        public double TargetDiameter { get; set; }
        public double CenterGap { get; set; }
    }
}
