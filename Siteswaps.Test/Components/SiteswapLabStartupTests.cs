using Bunit;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Siteswaps.Components.Layout;
using Siteswaps.Generator.Components.SiteswapLab;
using Siteswaps.Jif.Components.Navigation;
using Siteswaps.Test.Design;

namespace Siteswaps.Test.Components;

public sealed class SiteswapLabStartupTests
{
    [Test]
    public void CorruptSettingsStillRenderThePeopleAndTimeZones()
    {
        using var context = DesignFixtureTestSupport.CreateContext();
        context.Services.AddScoped<UrlStateNavigation>();
        context
            .JSInterop.Setup<string?>("localStorage.getItem", "settings")
            .SetResult("invalid json");

        var shell = context.Render<WizardShell>();
        context.Render<SiteswapLabPage>();

        shell.WaitForAssertion(() =>
        {
            shell.FindAll(".lab-timezone-table tbody tr").Should().HaveCount(3);
            shell.FindAll(".wizard-field .wizard-stepper-btn").Should().HaveCount(4);
            shell.FindAll(".lab-timezone-table tbody button").Should().HaveCount(3);
        });
    }

    [Test]
    public void EmbeddedStepDoesNotReuseWizardPanelIds()
    {
        using var context = DesignFixtureTestSupport.CreateContext();
        var panel = context.Render<WizardStepPanel>(parameters =>
            parameters
                .Add(component => component.StepIndex, 0)
                .Add(component => component.IsActive, true)
                .Add(component => component.Embedded, true)
        );

        panel.FindAll("#wizard-panel-0").Should().BeEmpty();
        panel.Find("section").ClassList.Should().Contain("active");
        panel.Find("section").HasAttribute("aria-labelledby").Should().BeFalse();
    }
}
