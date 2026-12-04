using FluentAssertions;
using Microsoft.Playwright;
using NUnit.Framework;
using PlaywrightTesting.Infrastructure;
using Program = Siteswaps.E2ETests.Server.Program;

namespace Siteswaps.E2ETests.Functional;

/// <summary>PWA install CTA is production-only; localhost / E2E host must not show it.</summary>
[TestFixture]
[Category("Ui")]
public sealed class PwaInstallTests : E2ETestBase
{
    [Test]
    public async Task Install_Button_Is_Hidden_Off_Production_Host()
    {
        await using var session = await WizardBrowserSession.CreateAsync(Host.Fixture);
        var wizard = await session.Page.OpenWizardAsync(E2EBaseUrl.FromFixture(Host.Fixture));
        await wizard.WaitUntilLoadedAsync();

        await Assertions
            .Expect(session.Page.GetByTestId("pwa-install-desktop"))
            .ToHaveCountAsync(0);

        var canPrompt = await session.Page.EvaluateAsync<bool>(
            "() => window.pwaInstall.canPrompt()"
        );
        canPrompt.Should().BeFalse();
    }
}
