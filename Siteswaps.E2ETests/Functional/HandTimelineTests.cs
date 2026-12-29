using System.Text;
using System.Text.Json;
using Microsoft.Playwright;
using NUnit.Framework;

namespace Siteswaps.E2ETests.Functional;

[TestFixture]
[Category("Ui")]
public sealed class HandTimelineTests : E2ETestBase
{
    [Test]
    public async Task Reordering_Hands_Moves_Tiles_On_The_Same_Beat_Axis()
    {
        await using var session = await WizardBrowserSession.CreateAsync(Host.Fixture);
        var page = session.Page;
        var state = new
        {
            Version = 2,
            MaxHeight = 13,
            TimeZones = new[] { 0, 1 },
            Heights = new[] { new[] { 6, 6 }, new[] { 6, 6 } },
            ThrowsInitialized = true,
            CellsStep = 1,
            VisitedSteps = new[] { 0, 1 },
            DisplayMode = "Global",
            HandOrder = new[] { 0, 1, 2, 3 },
            DisabledHands = Array.Empty<int>(),
            ShowHandRows = true,
        };
        var encoded = Convert
            .ToBase64String(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(state)))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
        var url = new Uri(E2EBaseUrl.FromFixture(Host.Fixture), $"siteswap-lab?state={encoded}");
        await page.GotoAsync(url.AbsoluteUri);

        var rows = page.Locator(".lab-hand-timeline tbody tr");
        await rows.First.WaitForAsync(new() { Timeout = 30_000 });
        await Assertions.Expect(rows).ToHaveCountAsync(4);
        await Assertions
            .Expect(rows.Nth(1).Locator("td").Nth(1).Locator("button"))
            .ToHaveCountAsync(1);
        await Assertions
            .Expect(rows.Nth(2).Locator("td").Nth(1).Locator("button"))
            .ToHaveCountAsync(0);
        await page.WaitForFunctionAsync(
            """
            () => {
                const rows = document.querySelectorAll(".lab-hand-timeline tbody tr");
                const first = rows[0].querySelector("button").getBoundingClientRect();
                const next = rows[1].querySelector("button").getBoundingClientRect();
                return Math.abs(next.x - first.x - 26) < 1
                    && first.width >= 44 && next.width >= 44;
            }
            """
        );

        await page.Locator(".hand-order-editor summary").ClickAsync();
        await page.Locator(".hand-order-editor li").Nth(2).Locator("button").First.ClickAsync();

        await Assertions
            .Expect(rows.Nth(1).Locator("td").Nth(1).Locator("button"))
            .ToHaveCountAsync(0);
        await Assertions
            .Expect(rows.Nth(2).Locator("td").Nth(1).Locator("button"))
            .ToHaveCountAsync(1);
        await rows.Nth(2).Locator("td").Nth(1).Locator("button").ClickAsync();
        await Assertions.Expect(page.Locator(".lab-hand-timeline .is-landing")).ToHaveCountAsync(1);

        await page.WaitForFunctionAsync(
            """
            () => {
                const state = new URL(location.href).searchParams.get("state");
                if (!state) return false;
                const decoded = JSON.parse(atob(state.replaceAll("-", "+").replaceAll("_", "/")));
                return decoded.ShowHandRows === true
                    && decoded.SelectedTimelineTime === 1
                    && decoded.HandOrder.join(",") === "0,2,1,3";
            }
            """
        );
        await page.ReloadAsync();
        await rows.First.WaitForAsync(new() { Timeout = 30_000 });
        await Assertions
            .Expect(rows.Nth(2).Locator("td").Nth(1).Locator("button"))
            .ToHaveCountAsync(1);
        await page.Locator(".lab-overview-toolbar button[aria-pressed]").ClickAsync();
        await Assertions.Expect(page.Locator(".lab-hand-timeline")).ToHaveCountAsync(0);
    }
}
