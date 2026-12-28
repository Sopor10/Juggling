using Microsoft.Playwright;
using NUnit.Framework;

namespace Siteswaps.E2ETests.Functional;

[TestFixture]
[Category("Ui")]
public sealed class StateDiagramTests : E2ETestBase
{
    [Test]
    public async Task Opening_An_Orbit_Renders_The_State_Diagram()
    {
        await using var session = await WizardBrowserSession.CreateAsync(Host.Fixture);
        var page = session.Page;
        var rendererErrors = new List<string>();
        page.Console += (_, message) =>
        {
            if (message.Type == "error" && message.Text.Contains("WebAssemblyRenderer"))
                rendererErrors.Add(message.Text);
        };
        page.PageError += (_, error) => rendererErrors.Add(error);

        var baseUri = E2EBaseUrl.FromFixture(Host.Fixture);
        await page.GotoAsync(new Uri(baseUri, "details?s=531").AbsoluteUri);
        await page.GetByText("Analyse", new() { Exact = true }).ClickAsync();
        await page.Locator(".sdv-orbit-expand-head").First.ClickAsync();
        await Assertions.Expect(page.Locator(".vis-network canvas")).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator("#blazor-error-ui")).ToBeHiddenAsync();
        Assert.That(rendererErrors, Is.Empty);
    }
}
