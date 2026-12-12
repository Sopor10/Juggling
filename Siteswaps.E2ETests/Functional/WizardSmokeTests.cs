using Microsoft.Playwright;
using NUnit.Framework;
using PlaywrightTesting.Infrastructure;
using Program = Siteswaps.E2ETests.Server.Program;

namespace Siteswaps.E2ETests.Functional;

/// <summary>Self-hosted smoke test via <see cref="BlazorWebassemblyFixture{TEntryPoint}"/> (does not require Aspire).</summary>
[TestFixture]
[Category("Ui")]
public class WizardSmokeTests : E2ETestBase
{
    [Test]
    public async Task Wizard_Page_Loads()
    {
        await using var session = await WizardBrowserSession.CreateAsync(Host.Fixture);
        var wizard = await session.Page.OpenWizardAsync(E2EBaseUrl.FromFixture(Host.Fixture));
        await wizard.WaitUntilLoadedAsync();
        await Assertions.Expect(wizard.Root).ToBeVisibleAsync();
        await Assertions.Expect(wizard.ActiveProgressDot).ToBeVisibleAsync();
        Assert.That(
            await session.Page.GetByRole(AriaRole.Tab).Last.GetAttributeAsync("aria-controls"),
            Is.Null,
            "An unreachable results tab must not reference a panel that has not been rendered yet."
        );
    }
}
