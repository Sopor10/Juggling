using System.Text;
using System.Text.Json;
using FluentAssertions;
using Microsoft.Playwright;
using NUnit.Framework;

namespace Siteswaps.E2ETests.Functional;

[TestFixture]
[Category("Ui")]
public sealed class RestoredThrowHeightSettingsTests : E2ETestBase
{
    [TestCase(9, 50, 360)]
    [TestCase(9, 50, 1152)]
    [TestCase(50, 9, 360)]
    [TestCase(9, null, 360)]
    public async Task Settings_Control_Restored_Throw_Choices_Without_Persisting_The_Limit(
        int savedMaximum,
        int? settingsMaximum,
        int width
    )
    {
        var browser = Host.Fixture.Context?.Browser ?? throw new InvalidOperationException();
        var options = E2ECulture.NewContextOptions();
        options.ViewportSize = new() { Width = width, Height = 800 };
        options.HasTouch = true;
        await using var context = await browser.NewContextAsync(options);
        await BlazorTestServerProxy.InstallAsync(context, Host.Fixture);
        await E2ECulture.InstallAsync(context);
        if (settingsMaximum is { } maximum)
            await context.AddInitScriptAsync(
                $"localStorage.setItem('settings', JSON.stringify({{MaxHeight:{maximum}}}));"
            );
        var state = new
        {
            Version = 1,
            MaxHeight = savedMaximum,
            TimeZones = new[] { 0, 1, 1 },
            Heights = new[] { new[] { 6, 6 }, new[] { 6, 6 }, new[] { 6, 6 } },
            Targets = new[] { new[] { 0, 0 }, new[] { 1, 1 }, new[] { 2, 2 } },
            ThrowsInitialized = true,
            CellsStep = 1,
            StepsVersion = 4,
            VisitedSteps = new[] { 0, 1 },
            DisplayMode = "Global",
            ThrowOptions = new[] { new[] { 0, 6 }, new[] { 1, 7 } },
            AllowFeedeePasses = false,
        };
        var token = Convert
            .ToBase64String(JsonSerializer.SerializeToUtf8Bytes(state))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
        var page = await context.NewPageAsync();
        await page.GotoAsync(
            new Uri(E2EBaseUrl.FromFixture(Host.Fixture), "siteswap-lab?state=" + token).AbsoluteUri
        );
        var expectedMaximum = settingsMaximum ?? 13;
        var selfs = page.GetByRole(AriaRole.Group, new() { Name = "Selfs", Exact = true });
        var buttons = selfs.GetByRole(AriaRole.Button);
        await Assertions
            .Expect(buttons)
            .ToHaveCountAsync(expectedMaximum / 2 + 1, new() { Timeout = 60000 });
        var single = selfs.GetByRole(AriaRole.Button, new() { Name = "Single", Exact = true });
        await Assertions.Expect(single).ToHaveAttributeAsync("aria-pressed", "true");
        if (expectedMaximum == 50)
        {
            var highest = selfs.GetByRole(AriaRole.Button, new() { Name = "25", Exact = true });
            await Assertions.Expect(highest).ToHaveAttributeAsync("aria-pressed", "false");
            await highest.TapAsync();
            await Assertions.Expect(highest).ToHaveAttributeAsync("aria-pressed", "true");
        }
        else
        {
            await single.TapAsync();
            await Assertions.Expect(single).ToHaveAttributeAsync("aria-pressed", "false");
        }

        var encoded = new Uri(page.Url).Query.Split("state=", 2)[1].Split('&')[0];
        var base64 = Uri.UnescapeDataString(encoded).Replace('-', '+').Replace('_', '/');
        base64 += new string('=', (4 - base64.Length % 4) % 4);
        using var saved = JsonDocument.Parse(
            Encoding.UTF8.GetString(Convert.FromBase64String(base64))
        );
        saved
            .RootElement.EnumerateObject()
            .Select(property => property.Name)
            .Should()
            .NotContain("MaxHeight");
        await page.ReloadAsync();
        await Assertions
            .Expect(buttons)
            .ToHaveCountAsync(expectedMaximum / 2 + 1, new() { Timeout = 60000 });
        if (expectedMaximum == 50)
            await Assertions
                .Expect(selfs.GetByRole(AriaRole.Button, new() { Name = "25", Exact = true }))
                .ToHaveAttributeAsync("aria-pressed", "true");
    }
}
