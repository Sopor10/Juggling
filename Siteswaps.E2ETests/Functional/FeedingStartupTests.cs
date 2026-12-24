using Microsoft.Playwright;
using NUnit.Framework;

namespace Siteswaps.E2ETests.Functional;

[TestFixture]
[Category("Ui")]
public sealed class FeedingStartupTests : E2ETestBase
{
    [Test]
    public async Task Corrupt_Settings_Do_Not_Crash_The_Mobile_Feeding_Editor()
    {
        await using var session = await WizardBrowserSession.CreateAsync(Host.Fixture);
        var page = session.Page;
        await page.SetViewportSizeAsync(360, 800);
        await session.Context.AddInitScriptAsync(
            "localStorage.setItem('settings', 'invalid json');"
        );
        var rendererErrors = new List<string>();
        page.Console += (_, message) =>
        {
            if (message.Type == "error" && message.Text.Contains("WebAssemblyRenderer"))
                rendererErrors.Add(message.Text);
        };
        page.PageError += (_, error) => rendererErrors.Add(error);

        var baseUri = E2EBaseUrl.FromFixture(Host.Fixture);
        await page.GotoAsync(new Uri(baseUri, "siteswap-lab").AbsoluteUri);
        await Assertions.Expect(page.Locator(".lab-timezone-table tbody tr")).ToHaveCountAsync(3);
        await Assertions.Expect(page.Locator("#blazor-error-ui")).ToBeHiddenAsync();

        var steppers = page.Locator(".lab-config .wizard-stepper-btn");
        await Assertions.Expect(steppers).ToHaveCountAsync(4);
        for (var index = 0; index < 4; index++)
        {
            var box = await steppers.Nth(index).BoundingBoxAsync();
            Assert.That(box, Is.Not.Null);
            Assert.That(box!.Width, Is.GreaterThanOrEqualTo(40));
            Assert.That(box.Height, Is.GreaterThanOrEqualTo(40));
        }

        var fields = page.Locator(".lab-config-field");
        var people = await fields.Nth(0).BoundingBoxAsync();
        var period = await fields.Nth(1).BoundingBoxAsync();
        Assert.That(people, Is.Not.Null);
        Assert.That(period, Is.Not.Null);
        Assert.That(people!.Y + people.Height, Is.LessThanOrEqualTo(period!.Y));

        await steppers.Nth(1).ClickAsync();
        await Assertions.Expect(page.Locator(".lab-timezone-table tbody tr")).ToHaveCountAsync(4);
        await steppers.Nth(3).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Weiter", Exact = true }).ClickAsync();
        await Assertions.Expect(page.Locator(".lab-overview-row")).ToHaveCountAsync(4);
        await Assertions.Expect(page.Locator("#blazor-error-ui")).ToBeHiddenAsync();
        Assert.That(rendererErrors, Is.Empty);
    }
}
