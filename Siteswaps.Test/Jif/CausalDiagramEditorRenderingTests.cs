using System.Reflection;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Siteswaps.Components.CausalDiagram;
using Siteswaps.Test.Design;

namespace Siteswaps.Test;

public sealed class CausalDiagramEditorRenderingTests
{
    [Test]
    public void AnimationOffersDiagonalLinkAndGifExportForCurrentPattern()
    {
        using var context = DesignFixtureTestSupport.CreateContext();
        RegisterUrlStateNavigation(context);
        var cut = context.Render<CausalDiagramEditorView>(parameters =>
            parameters
                .Add(component => component.Embedded, true)
                .Add(
                    component => component.ExternalState,
                    CausalDiagramEditorState.CreateSiteswap531()
                )
                .Add(component => component.ShowOptions, false)
        );

        var link = cut.Find("a[href^='https://diagonalrewards.com/']");
        Assert.That(link.GetAttribute("href"), Does.Contain("subtab=jif-editor&jif="));
        Assert.That(link.GetAttribute("target"), Is.EqualTo("_blank"));
        Assert.That(cut.Find(".gif-export-button").TextContent, Does.Contain("Copy GIF"));
    }

    [Test]
    public async Task EmbeddedEditorRendersReadonlyDiagramFromExternalState()
    {
        using var context = DesignFixtureTestSupport.CreateContext();
        var navigationServiceType = Assembly
            .Load("Siteswaps.Jif.Components")
            .GetType("Siteswaps.Jif.Components.Navigation.UrlStateNavigation", throwOnError: true)!;
        context.Services.AddSingleton(navigationServiceType, provider =>
            Activator.CreateInstance(
                navigationServiceType,
                provider.GetRequiredService<NavigationManager>()
            )!
        );

        var cut = context.Render<CausalDiagramEditorView>(parameters =>
            parameters
                .Add(component => component.Embedded, true)
                .Add(
                    component => component.ExternalState,
                    CausalDiagramEditorState.CreateSiteswap531()
                )
                .Add(component => component.ShowOptions, false)
                .Add(component => component.ShowAnimation, false)
                .Add(component => component.AllowNodeMove, false)
                .Add(component => component.AllowThrowActions, false)
                .Add(component => component.AllowJugglerActions, false)
                .Add(component => component.AllowArrowEditing, false)
                .Add(component => component.ShowConnectionIssues, false)
        );

        Assert.That(cut.Find("svg[aria-label='Kausales Jonglierdiagramm']"), Is.Not.Null);
        Assert.That(cut.Markup, Does.Contain("data-throw-id="));
        Assert.That(cut.Markup, Does.Not.Contain("diagram-options"));
        Assert.That(
            cut.FindAll(".causal-editor-table-toggle, .causal-editor-pattern-table"),
            Is.Empty
        );
        await DesignFixtureTestSupport.VerifyHtmlAsync(cut);
    }

    [Test]
    public async Task SetupStepAcceptsVisibleJugglerEditsBeforeOpeningTheEditor()
    {
        using var context = DesignFixtureTestSupport.CreateContext();
        RegisterUrlStateNavigation(context);
        var cut = context.Render<CausalDiagramEditorView>(parameters =>
            parameters
                .Add(component => component.ShowOptions, false)
                .Add(component => component.ShowAnimation, false)
                .Add(component => component.AllowNodeMove, false)
                .Add(component => component.AllowThrowActions, false)
                .Add(component => component.AllowJugglerActions, false)
                .Add(component => component.AllowArrowEditing, false)
                .Add(component => component.ShowConnectionIssues, false)
        );

        Assert.That(cut.Markup, Does.Contain("Weiter zum Diagramm"));
        await cut.Find("button.editor-preset-option[data-preset-id='siteswap-3']").ClickAsync();
        await cut.Find(".editor-juggler-name input").InputAsync("Rina");
        await cut.FindAll("button")
            .Single(button =>
                button.TextContent.Contains("Weiter zum Diagramm", StringComparison.Ordinal)
            )
            .ClickAsync();

        Assert.That(cut.Markup, Does.Contain("Rina"));
        Assert.That(cut.Find("svg[aria-label='Kausales Jonglierdiagramm']"), Is.Not.Null);
        await DesignFixtureTestSupport.VerifyHtmlAsync(cut);
    }

    [Test]
    public async Task SetupValidationAndJugglerSettingsAreReflectedInTheDiagram()
    {
        using var context = DesignFixtureTestSupport.CreateContext();
        RegisterUrlStateNavigation(context);
        var cut = context.Render<CausalDiagramEditorView>(parameters =>
            parameters
                .Add(component => component.ShowOptions, false)
                .Add(component => component.ShowAnimation, false)
                .Add(component => component.AllowNodeMove, false)
                .Add(component => component.AllowThrowActions, false)
                .Add(component => component.AllowJugglerActions, false)
                .Add(component => component.AllowArrowEditing, false)
                .Add(component => component.ShowConnectionIssues, false)
        );

        await cut.Find("button.editor-action").ClickAsync();
        Assert.That(cut.FindAll(".editor-juggler-name input"), Has.Count.EqualTo(3));
        for (var index = 0; index < 3; index++)
        {
            await cut.FindAll(".editor-juggler-name input")[index].InputAsync("Same");
        }

        await cut.FindAll("button")
            .Single(button =>
                button.TextContent.Contains("Weiter zum Diagramm", StringComparison.Ordinal)
            )
            .ClickAsync();
        Assert.That(cut.Find("[role='alert']").TextContent, Does.Contain("eindeutig"));

        await cut.FindAll(".editor-juggler-name input")[0].InputAsync("Ari");
        await cut.FindAll(".editor-juggler-name input")[1].InputAsync("Bea");
        await cut.FindAll(".editor-juggler-name input")[2].InputAsync("Cleo");
        await cut.FindAll(".editor-juggler-beats input")[0].ChangeAsync("4");
        await cut.FindAll(".editor-juggler-hands input")[0].InputAsync("r l");
        await cut.FindAll(".editor-juggler-offset input")[1].ChangeAsync("0.5");
        await cut.FindAll("button")
            .Single(button =>
                button.TextContent.Contains("Weiter zum Diagramm", StringComparison.Ordinal)
            )
            .ClickAsync();

        Assert.That(cut.FindAll("g.juggler-add-target"), Has.Count.EqualTo(3));
        Assert.That(cut.Markup, Does.Contain("Ari"));
        Assert.That(cut.Markup, Does.Contain("Bea"));
        Assert.That(cut.Markup, Does.Contain("Cleo"));
        Assert.That(cut.Markup, Does.Not.Contain("role=\"alert\""));
        await DesignFixtureTestSupport.VerifyHtmlAsync(cut);
    }

    [Test]
    public async Task EditableDiagramExposesSelectionAndOptionsActions()
    {
        using var context = DesignFixtureTestSupport.CreateContext();
        RegisterUrlStateNavigation(context);
        var module = context.JSInterop.SetupModule();
        module.SetupVoid("bindTouchDragTargets").SetVoidResult();
        module.SetupVoid("bindOutsideClose").SetVoidResult();
        module.Setup<string[]>("getSavedEditorPresets").SetResult([]);
        var state = CausalDiagramEditorState.CreateSiteswap531();

        var cut = context.Render<CausalDiagramEditorView>(parameters =>
            parameters
                .Add(component => component.Embedded, true)
                .Add(component => component.ExternalState, state)
                .Add(component => component.ShowOptions, true)
                .Add(component => component.ShowAnimation, false)
        );

        Assert.That(cut.FindAll(".throw-hit-target"), Is.Not.Empty);
        Assert.That(
            cut.FindAll(".causal-editor-table-toggle, .causal-editor-pattern-table"),
            Is.Empty
        );
        Assert.That(cut.Find("button[aria-label='Jongleur hinzufügen']"), Is.Not.Null);
        await DesignFixtureTestSupport.VerifyHtmlAsync(cut);
    }

    [Test]
    public async Task SelectingThrowsAndJugglersChangesTheirVisibleState()
    {
        using var context = DesignFixtureTestSupport.CreateContext();
        RegisterUrlStateNavigation(context);
        var module = context.JSInterop.SetupModule();
        module.SetupVoid("bindTouchDragTargets").SetVoidResult();
        var cut = context.Render<CausalDiagramEditorView>(parameters =>
            parameters
                .Add(component => component.Embedded, true)
                .Add(
                    component => component.ExternalState,
                    CausalDiagramEditorState.CreateSiteswap531()
                )
                .Add(component => component.ShowOptions, false)
                .Add(component => component.ShowAnimation, false)
                .Add(component => component.AllowNodeMove, true)
                .Add(component => component.AllowThrowActions, false)
                .Add(component => component.AllowJugglerActions, true)
                .Add(component => component.AllowArrowEditing, false)
                .Add(component => component.ShowConnectionIssues, false)
        );

        var throws = cut.FindAll(".throw-hit-target");
        await throws[0].ClickAsync();
        Assert.That(
            cut.FindAll(".pd-node.selected")
                .Select(node => node.GetAttribute("data-throw-id"))
                .Distinct()
                .ToArray(),
            Has.Length.EqualTo(1)
        );
        await DesignFixtureTestSupport.VerifyHtmlAsync(cut.Markup, "FirstThrowSelected");

        await cut.FindAll(".throw-hit-target")[1].ClickAsync();
        Assert.That(
            cut.FindAll(".pd-node.selected")
                .Select(node => node.GetAttribute("data-throw-id"))
                .Distinct()
                .ToArray(),
            Has.Length.EqualTo(1)
        );
        await DesignFixtureTestSupport.VerifyHtmlAsync(cut.Markup, "SecondThrowSelected");

        await cut.FindAll(".throw-hit-target")[1].ClickAsync();
        Assert.That(cut.FindAll(".pd-node.selected"), Is.Empty);
        await cut.Find(".juggler-add-target[data-juggler-id='A']").ClickAsync();
        Assert.That(
            cut.Find(".juggler-add-target[data-juggler-id='A']").HasAttribute("aria-pressed"),
            Is.True
        );
        await DesignFixtureTestSupport.VerifyHtmlAsync(cut.Markup, "JugglerSelected");

        var target = cut.Find(".juggler-add-target[data-juggler-id='A']");
        var throwCount = cut.FindAll(".throw-hit-target").Count;
        await target.KeyDownAsync(new KeyboardEventArgs { Key = "Enter" });
        Assert.That(cut.FindAll(".throw-hit-target"), Has.Count.EqualTo(throwCount + 2));

        var initialX = cut.Find(".pd-node[data-throw-id='A1']").GetAttribute("cx");
        await cut.Find(".throw-hit-target[data-throw-id='A1'][data-cycle='0']")
            .KeyDownAsync(new KeyboardEventArgs { Key = "ArrowRight" });
        Assert.That(
            cut.Find(".pd-node[data-throw-id='A1']").GetAttribute("cx"),
            Is.Not.EqualTo(initialX)
        );
    }

    private static void RegisterUrlStateNavigation(BunitContext context)
    {
        var serviceType = Assembly
            .Load("Siteswaps.Jif.Components")
            .GetType("Siteswaps.Jif.Components.Navigation.UrlStateNavigation", throwOnError: true)!;
        context.Services.AddSingleton(serviceType, provider =>
            Activator.CreateInstance(serviceType, provider.GetRequiredService<NavigationManager>())!
        );
    }
}
