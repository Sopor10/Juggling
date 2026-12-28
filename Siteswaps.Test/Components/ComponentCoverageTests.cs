using System.Reflection;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Siteswap.Details;
using Siteswaps.Components;
using Siteswaps.Components.Details;
using Siteswaps.Components.Details.Diagrams;
using Siteswaps.Components.Details.Variants;
using Siteswaps.Components.Diagram;
using Siteswaps.Components.Layout;
using Siteswaps.Generator.Components.WizardPage.Controls;
using Siteswaps.Test.Design;
using VisNetwork.Blazor;

namespace Siteswaps.Test.Components;

public sealed class DetailViewModelTests
{
    [Test]
    public void TryCreateRejectsMissingAndInvalidNotation()
    {
        Assert.That(DetailViewModel.TryCreate(null, 2), Is.Null);
        Assert.That(DetailViewModel.TryCreate("   ", 2), Is.Null);
        Assert.That(DetailViewModel.TryCreate("invalid", 2), Is.Null);
    }

    [Test]
    public void TryCreateProjectsSiteswapAndClampsJugglerCount()
    {
        var model = DetailViewModel.TryCreate("531", 0);

        Assert.That(model, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(model!.NumberOfJugglers, Is.EqualTo(1));
            Assert.That(model.Notation, Is.EqualTo("531"));
            Assert.That(model.NumberOfObjects, Is.EqualTo(3));
            Assert.That(model.NumberOfClubs, Is.EqualTo(3));
            Assert.That(model.ThrowChips, Has.Count.EqualTo(3));
            Assert.That(model.Jugglers, Has.Count.EqualTo(1));
            Assert.That(model.ShowLocalAverages, Is.True);
            Assert.That(model.PassistLink, Does.Contain("jugglers=1"));
            Assert.That(model.Diagrams, Is.Not.Null);
        });
    }

    [Test]
    public void TwoJugglerPassPatternExposesFeedLinkAndDisplayModes()
    {
        var model = DetailViewModel.TryCreate("53", 2)!;
        var throwItem = model.Jugglers[0].Throws[0];

        Assert.Multiple(() =>
        {
            Assert.That(model.CanCreateThreePersonFeed, Is.True);
            Assert.That(model.ThreePersonFeedHref, Does.Contain("feeding?s="));
            Assert.That(model.ShowLocalAverages, Is.True);
            Assert.That(
                throwItem.ForMode(DetailViewModel.ThrowDisplayMode.Global).Display,
                Is.EqualTo(throwItem.GlobalDisplay)
            );
            Assert.That(
                throwItem.ForMode(DetailViewModel.ThrowDisplayMode.Name).Display,
                Is.EqualTo(throwItem.NameDisplay)
            );
            Assert.That(
                throwItem.ForMode(DetailViewModel.ThrowDisplayMode.Local).Display,
                Is.EqualTo(throwItem.LocalDisplay)
            );
        });
    }
}

public sealed class LightweightComponentRenderingTests
{
    [Test]
    public async Task SiteswapInputEmitsValidInvalidAndEmptyVisibleValues()
    {
        using var context = DesignFixtureTestSupport.CreateContext();
        global::Siteswap.Details.Siteswap? changed = new(3);
        var cut = context.Render<SiteswapInput>(parameters =>
            parameters.Add(component => component.SiteswapChanged, value => changed = value)
        );

        await cut.Find("input").InputAsync("531");
        Assert.That(changed?.ToString(), Is.EqualTo("531"));
        await cut.Find("input").InputAsync("not-a-siteswap");
        Assert.That(changed, Is.Null);
        await cut.Find("input").InputAsync("  ");
        Assert.That(changed, Is.Null);
        await DesignFixtureTestSupport.VerifyHtmlAsync(cut.Markup);
    }

    [Test]
    public async Task ThrowChipRowShowsOptionalDestinationHandAndOrbitLabels()
    {
        using var context = DesignFixtureTestSupport.CreateContext();
        var cut = context.Render<ThrowChipRow>(parameters =>
            parameters
                .Add(
                    component => component.Chips,
                    new[]
                    {
                        new DetailViewModel.ThrowChip("3", PassOrSelf.Pass, 0, "B", "R"),
                        new DetailViewModel.ThrowChip("1", PassOrSelf.Self),
                    }
                )
                .Add(component => component.ColorOrbits, true)
                .Add(component => component.ShowPassDestinations, true)
                .Add(component => component.ShowHands, true)
                .Add(component => component.AriaLabel, "Example throws")
        );

        Assert.That(cut.FindAll(".sdv-beat"), Has.Count.EqualTo(2));
        Assert.That(cut.Markup, Does.Contain("Ziel B"));
        Assert.That(cut.Markup, Does.Contain("Hand R"));
        Assert.That(cut.Markup, Does.Contain("Orbit 1"));
        await DesignFixtureTestSupport.VerifyHtmlAsync(cut.Markup);
    }

    [Test]
    public async Task TableVisibilityToggleRequestsExpansionAndReflectsState()
    {
        using var context = DesignFixtureTestSupport.CreateContext();
        bool? requested = null;
        var cut = context.Render<TableVisibilityToggle>(parameters =>
            parameters
                .Add(component => component.Controls, "throw-table")
                .Add(component => component.ExpandedChanged, value => requested = value)
        );

        Assert.That(cut.Find("button").GetAttribute("aria-expanded"), Is.EqualTo("false"));
        Assert.That(cut.Find("button").GetAttribute("aria-controls"), Is.EqualTo("throw-table"));
        await cut.Find("button").ClickAsync();
        Assert.That(requested, Is.True);
        cut.Render(parameters => parameters.Add(component => component.Expanded, true));
        Assert.That(cut.Find("button").GetAttribute("aria-expanded"), Is.EqualTo("true"));
    }

    [Test]
    public async Task PatternTableRendersOptionalSlotsAndRotationControls()
    {
        using var context = DesignFixtureTestSupport.CreateContext();
        var rotation = 0;
        var cut = context.Render<PatternTable>(parameters =>
            parameters
                .Add(
                    component => component.Rows,
                    new[]
                    {
                        new PatternTable.PatternRow("A", LeftClubs: 2, RightClubs: 1, TimeZone: 1),
                    }
                )
                .Add(
                    component => component.RowTemplate,
                    row => builder => builder.AddContent(0, $"{row.Label} throws")
                )
                .Add(
                    component => component.RotationRequested,
                    EventCallback.Factory.Create<int>(this, steps => rotation = steps)
                )
                .Add(component => component.RotationPeriod, 3)
                .Add(component => component.Class, "extra-table")
                .Add(component => component.RowClassFor, _ => "highlighted")
        );

        await cut.Find("button[aria-label='Rotate pattern left']").ClickAsync();
        Assert.That(rotation, Is.EqualTo(1));
        Assert.That(cut.Markup, Does.Contain("pattern-table extra-table"));
        Assert.That(cut.Markup, Does.Contain("A throws"));
        await DesignFixtureTestSupport.VerifyHtmlAsync(cut.Markup);
    }

    [Test]
    public async Task WizardShellAndStepPanelExposeActiveAndDisabledLayouts()
    {
        using var context = DesignFixtureTestSupport.CreateContext();
        var active = context.Render<WizardStepPanel>(parameters =>
            parameters
                .Add(component => component.StepIndex, 2)
                .Add(component => component.IsActive, true)
                .Add(
                    component => component.ChildContent,
                    (RenderFragment)(builder => builder.AddContent(0, "Current step"))
                )
        );
        Assert.That(active.Markup, Does.Contain("Current step"));
        Assert.That(active.Markup, Does.Contain("aria-labelledby=\"wizard-step-tab-2\""));

        var shell = context.Render<WizardShell>(parameters =>
            parameters
                .Add(component => component.Enabled, false)
                .Add(
                    component => component.ChildContent,
                    (RenderFragment)(builder => builder.AddContent(0, "Compact content"))
                )
        );
        Assert.That(shell.Markup, Does.Contain("Compact content"));
        Assert.That(shell.Markup, Does.Not.Contain("wizard-shell"));
        await DesignFixtureTestSupport.VerifyHtmlAsync(active.Markup + "\n" + shell.Markup);
    }
}

public sealed class DetailPageRenderingTests
{
    [Test]
    public async Task ValidSiteswapShowsOverviewAndActionsUpdateTheAddress()
    {
        using var context = DesignFixtureTestSupport.CreateContext();
        var serviceType = System
            .Reflection.Assembly.Load("Siteswaps.Jif.Components")
            .GetType("Siteswaps.Jif.Components.Navigation.UrlStateNavigation", throwOnError: true)!;
        context.Services.AddSingleton(serviceType, provider =>
            Activator.CreateInstance(serviceType, provider.GetRequiredService<NavigationManager>())!
        );
        var navigation = context.Services.GetRequiredService<NavigationManager>();
        navigation.NavigateTo("/details?s=531&n=2");
        var cut = context.Render<DetailPage>();

        Assert.That(cut.Find(".sdv-hero"), Is.Not.Null);
        Assert.That(cut.Markup, Does.Contain("531"));
        Assert.That(cut.FindAll("[role='tab'][aria-selected='true']"), Has.Count.EqualTo(1));
        Assert.That(cut.FindAll("[role='tab'][aria-selected='True']"), Is.Empty);
        await cut.FindAll("button.sd-rotate")[0].ClickAsync();
        Assert.That(navigation.Uri, Does.Contain("s=153"));
        await cut.FindAll("button.sd-rotate")[1].ClickAsync();
        Assert.That(navigation.Uri, Does.Contain("s=531"));

        await cut.FindAll("button.sd-juggler-step")[1].ClickAsync();
        Assert.That(navigation.Uri, Does.Contain("n=3"));
        await cut.FindAll("button.sd-juggler-step")[0].ClickAsync();
        Assert.That(navigation.Uri, Does.Contain("n=2"));

        await cut.FindAll(".sd-orbit-toggle button")[1].ClickAsync();
        Assert.That(cut.FindAll(".sd-orbit-toggle button")[1].ClassList, Does.Contain("active"));
        await DesignFixtureTestSupport.VerifyHtmlAsync(cut.Markup, "PassSelfColors");
        await cut.FindAll(".sd-orbit-toggle button")[0].ClickAsync();
        await DesignFixtureTestSupport.VerifyHtmlAsync(cut.Markup, "OrbitColors");

        await cut.FindAll("button[role='tab']")[1].ClickAsync();
        Assert.That(navigation.Uri, Does.Contain("v=analysis"));
        await DesignFixtureTestSupport.VerifyHtmlAsync(cut.Markup, "Analysis");

        await cut.FindAll("button[role='tab']")[2].ClickAsync();
        Assert.That(navigation.Uri, Does.Contain("v=transitions"));
        Assert.That(cut.Markup, Does.Contain("Transitions"));
        await DesignFixtureTestSupport.VerifyHtmlAsync(cut.Markup, "Transitions");

        await cut.FindAll("button[role='tab']")[3].ClickAsync();
        Assert.That(navigation.Uri, Does.Contain("v=diagrams"));
        Assert.That(cut.Markup, Does.Contain("Causal Diagram"));
        Assert.That(cut.Markup, Does.Contain("Ladder Diagram"));
        await DesignFixtureTestSupport.VerifyHtmlAsync(cut.Markup, "Diagrams");

        await cut.FindAll("button[role='tab']")[4].ClickAsync();
        Assert.That(navigation.Uri, Does.Contain("v=jif"));
        Assert.That(cut.Markup, Does.Contain("JIF"));
        var helpToggle = cut.Find(".juggler-layout-help-toggle");
        var helpText = cut.Find("#juggler-layout-hint");
        Assert.That(helpText.HasAttribute("hidden"), Is.True);
        Assert.That(helpToggle.GetAttribute("aria-controls"), Is.EqualTo("juggler-layout-hint"));
        await DesignFixtureTestSupport.VerifyHtmlAsync(cut.Markup, "Jif");
        await helpToggle.ClickAsync();
        Assert.That(cut.Find("#juggler-layout-hint").HasAttribute("hidden"), Is.False);
        Assert.That(
            cut.Find(".juggler-layout-help-toggle").GetAttribute("aria-expanded"),
            Is.EqualTo("true")
        );
    }

    [Test]
    public async Task InvalidSiteswapShowsVisibleRecoveryMessage()
    {
        using var context = DesignFixtureTestSupport.CreateContext();
        var serviceType = System
            .Reflection.Assembly.Load("Siteswaps.Jif.Components")
            .GetType("Siteswaps.Jif.Components.Navigation.UrlStateNavigation", throwOnError: true)!;
        context.Services.AddSingleton(serviceType, provider =>
            Activator.CreateInstance(serviceType, provider.GetRequiredService<NavigationManager>())!
        );
        context.Services.GetRequiredService<NavigationManager>().NavigateTo("/details?s=invalid");
        var cut = context.Render<DetailPage>();

        Assert.That(cut.Markup, Does.Contain("Invalid siteswap"));
        await DesignFixtureTestSupport.VerifyHtmlAsync(cut);
    }
}

public sealed class WizardSelectAccessibilityTests
{
    [Test]
    public async Task ControlledListboxExistsWhileClosedAndOpensWithTrigger()
    {
        using var context = DesignFixtureTestSupport.CreateContext();
        var cut = context.Render<WizardSelect>(parameters =>
            parameters
                .Add(component => component.Id, "scope")
                .Add(component => component.AriaLabel, "Scope")
                .Add(component => component.Value, "exact")
                .Add(
                    component => component.Options,
                    new[]
                    {
                        new WizardSelect.Option("exact", "Exact"),
                        new WizardSelect.Option("max", "Maximum"),
                    }
                )
        );

        var listbox = cut.Find("#scope-listbox");
        Assert.That(listbox.HasAttribute("hidden"), Is.True);
        Assert.That(
            cut.Find("#scope-trigger").GetAttribute("aria-controls"),
            Is.EqualTo("scope-listbox")
        );

        await cut.Find("#scope-trigger").ClickAsync();

        Assert.That(cut.Find("#scope-listbox").HasAttribute("hidden"), Is.False);
        Assert.That(cut.Find("#scope-trigger").GetAttribute("aria-expanded"), Is.EqualTo("true"));
    }
}

public sealed class ComponentLibraryRenderingTests
{
    [Test]
    public async Task JifCausalDiagramShowsVisibleErrorForAnEmptyDocument()
    {
        using var context = DesignFixtureTestSupport.CreateContext();
        var cut = context.Render<JifCausalDiagram>();

        Assert.That(cut.Find("[role='alert']").TextContent, Does.Contain("Causal Diagram"));
        await DesignFixtureTestSupport.VerifyHtmlAsync(cut);
    }

    [Test]
    public async Task SiteswapStateDiagramRendersTheGeneratedGraph()
    {
        await using var context = DesignFixtureTestSupport.CreateContext();
        SetupDiagramDesignTokens(context);

        var cut = context.Render<SiteswapStateDiagram>(parameters =>
            parameters
                .Add(component => component.Value, new global::Siteswap.Details.Siteswap(3))
                .Add(component => component.Id, "coverage-state-diagram")
        );

        Assert.That(cut.Markup, Does.Contain("coverage-state-diagram"));
        await DesignFixtureTestSupport.VerifyHtmlAsync(cut);
    }

    [Test]
    public async Task TransitionGraphRendersTheSourceAndTargetStates()
    {
        await using var context = DesignFixtureTestSupport.CreateContext();
        SetupDiagramDesignTokens(context);
        var from = new global::Siteswap.Details.Siteswap(5, 3, 1);
        var to = new global::Siteswap.Details.Siteswap(4, 1, 4);
        var transition = from.PossibleTransitions(to, 1).Single();

        var cut = context.Render<TransitionGraph>(parameters =>
            parameters
                .Add(component => component.Transition, transition)
                .Add(component => component.Id, "coverage-transition-graph")
        );

        Assert.That(cut.Markup, Does.Contain("coverage-transition-graph"));
        await DesignFixtureTestSupport.VerifyHtmlAsync(cut);
    }

    [Test]
    public async Task TransitionGraphViewRendersDefaultSiteswapGraph()
    {
        await using var context = DesignFixtureTestSupport.CreateContext();
        SetupDiagramDesignTokens(context);

        var cut = context.Render<TransitionGraphView>();

        Assert.That(cut.Markup, Does.Contain("my-id"));
        await DesignFixtureTestSupport.VerifyHtmlAsync(cut);
    }

    private static void SetupDiagramDesignTokens(BunitContext context)
    {
        context.Services.AddVisNetwork();
        var module = context.JSInterop.SetupModule();
        module
            .Setup<string[]>("readDecisionTokens", _ => true)
            .SetResult(["#111111", "#222222", "#333333", "#444444", "#555555", "#ffffff", "Inter"]);
    }

    [Test]
    public async Task JugglerBeatRowsChangesThrowDisplayAndVisibleDetails()
    {
        using var context = DesignFixtureTestSupport.CreateContext();
        var cut = context.Render<JugglerBeatRows>(parameters =>
            parameters
                .Add(component => component.Model, DetailViewModel.TryCreate("531", 2))
                .Add(component => component.Title, "Pattern rows")
        );

        await cut.FindAll("button[role='radio']")
            .Single(button => button.TextContent == "Lokal")
            .ClickAsync();
        await cut.FindAll("button")
            .Single(button => button.TextContent == "Pass-Ziele")
            .ClickAsync();
        await cut.FindAll("button").Single(button => button.TextContent == "Hände").ClickAsync();

        Assert.That(cut.Markup, Does.Contain("Pattern rows"));
        Assert.That(cut.Markup, Does.Contain("Ziel"));
        Assert.That(cut.Markup, Does.Contain("Hand"));
        await DesignFixtureTestSupport.VerifyHtmlAsync(cut);
    }

    [Test]
    public async Task DetailHeroRendersModelAndCanHideOrbitLegend()
    {
        using var context = DesignFixtureTestSupport.CreateContext();
        var cut = context.Render<DetailVariantHero>(parameters =>
            parameters
                .Add(component => component.Model, DetailViewModel.TryCreate("531", 2))
                .Add(component => component.ColorOrbits, false)
        );

        Assert.That(cut.Find(".sdv-hero"), Is.Not.Null);
        Assert.That(cut.Markup, Does.Contain("Pass"));
        Assert.That(cut.Markup, Does.Not.Contain("Orbit 1</span>"));
        await DesignFixtureTestSupport.VerifyHtmlAsync(cut);
    }

    [Test]
    public async Task AnalysisVariantSwitchesThrowLabels()
    {
        using var context = DesignFixtureTestSupport.CreateContext();
        var cut = context.Render<DetailVariantAnalysis>(parameters =>
            parameters.Add(component => component.Model, DetailViewModel.TryCreate("531", 2))
        );

        Assert.That(cut.Markup, Does.Contain("P/S"));
        await DesignFixtureTestSupport.VerifyHtmlAsync(cut);
    }

    [Test]
    public async Task TransitionsVariantShowsInputAndValidationErrors()
    {
        using var context = DesignFixtureTestSupport.CreateContext();
        var cut = context.Render<DetailVariantTransitions>(parameters =>
            parameters.Add(component => component.Model, DetailViewModel.TryCreate("3", 1))
        );

        await cut.Find("button.sdv-transitions-generate").ClickAsync();
        Assert.That(cut.Find(".sdv-transitions-error").TextContent, Does.Contain("target"));
        await cut.Find(".sdv-transitions-input").InputAsync("invalid");
        await cut.Find("button.sdv-transitions-generate").ClickAsync();
        Assert.That(cut.Find(".sdv-transitions-error").TextContent, Does.Contain("valid siteswap"));
        await cut.Find(".sdv-transitions-input").InputAsync("4");
        await cut.Find("button.sdv-transitions-generate").ClickAsync();
        Assert.That(cut.Find(".sdv-transitions-error").TextContent, Does.Contain("objects"));
        await cut.Find(".sdv-transitions-length").InputAsync("0");
        await cut.Find(".sdv-transitions-input").InputAsync("414");
        await cut.Find("button.sdv-transitions-generate").ClickAsync();
        Assert.That(cut.Find(".sdv-transitions-error").TextContent, Does.Contain("at least 1"));
        await DesignFixtureTestSupport.VerifyHtmlAsync(cut);
    }

    [Test]
    public async Task TransitionsVariantListsMatchingThrowSequences()
    {
        await using var context = DesignFixtureTestSupport.CreateContext();
        SetupDiagramDesignTokens(context);
        var cut = context.Render<DetailVariantTransitions>(parameters =>
            parameters.Add(component => component.Model, DetailViewModel.TryCreate("531", 1))
        );

        await cut.Find(".sdv-transitions-input").InputAsync("414");
        await cut.Find("button.sdv-transitions-generate").ClickAsync();

        Assert.That(cut.FindAll(".sdv-transitions-item"), Is.Not.Empty);
        Assert.That(cut.Markup, Does.Contain("531 -4-&gt; 414"));
        await DesignFixtureTestSupport.VerifyHtmlAsync(cut);

        await cut.Find("button.sdv-transitions-show").ClickAsync();
        Assert.That(cut.Find(".sdv-transitions-graph"), Is.Not.Null);
        Assert.That(cut.Markup, Does.Contain("details-transition-graph"));
        await DesignFixtureTestSupport.VerifyHtmlAsync(cut.Markup, "SelectedTransition");
    }

    [Test]
    public async Task SiteswapCardRendersLinkLocalNotationAndClubCount()
    {
        using var context = DesignFixtureTestSupport.CreateContext();
        var cut = context.Render<SiteswapCard>(parameters =>
            parameters
                .Add(component => component.Value, new global::Siteswap.Details.Siteswap(3))
                .Add(component => component.NumberOfJugglers, 2)
        );

        Assert.That(cut.Markup, Does.Contain("https://passist.org/siteswap/3?jugglers=2"));
        Assert.That(cut.Markup, Does.Contain("A: 1.5"));
        Assert.That(cut.Markup, Does.Contain("Clubs:"));
        await DesignFixtureTestSupport.VerifyHtmlAsync(cut);
    }

    [Test]
    public async Task SiteswapListBatchesEntriesAndRendersFinalPartialBatch()
    {
        using var context = DesignFixtureTestSupport.CreateContext();
        var values = new[]
        {
            new global::Siteswap.Details.Siteswap(3),
            new global::Siteswap.Details.Siteswap(4),
            new global::Siteswap.Details.Siteswap(5),
            new global::Siteswap.Details.Siteswap(6),
            new global::Siteswap.Details.Siteswap(7),
        };
        var cut = context.Render<Siteswaps.Components.SiteswapList>(parameters =>
            parameters.Add(component => component.Siteswaps, values)
        );

        Assert.That(cut.FindAll(".row"), Has.Count.EqualTo(2));
        Assert.That(cut.FindAll(".col-md-3"), Has.Count.EqualTo(5));
        await DesignFixtureTestSupport.VerifyHtmlAsync(cut);
    }

    [Test]
    public async Task PassistDiagramRendersCausalAndOrbitColoredLadderVariants()
    {
        using var context = DesignFixtureTestSupport.CreateContext();
        var diagram = DetailViewModel.TryCreate("531", 2)!.Diagrams;
        var causal = context.Render<PassistStyleDiagram>(parameters =>
            parameters.Add(component => component.Diagram, diagram)
        );
        Assert.That(causal.Markup, Does.Contain("aria-label=\"Causal diagram\""));
        Assert.That(causal.FindAll(".pd-arrow-stroke").Count, Is.GreaterThan(0));
        var ladder = context.Render<PassistStyleDiagram>(parameters =>
            parameters
                .Add(component => component.Diagram, diagram)
                .Add(component => component.Mode, PassistStyleDiagram.DiagramMode.Ladder)
                .Add(component => component.ColorOrbits, true)
                .Add(component => component.OrbitLabels, new[] { "531" })
        );

        Assert.That(ladder.Markup, Does.Contain("aria-label=\"Ladder diagram\""));
        Assert.That(ladder.Markup, Does.Contain("pd-orbit-arrow"));
        await DesignFixtureTestSupport.VerifyHtmlAsync(ladder);
    }

    [Test]
    public async Task SvgTextPreservesOptionalSvgAttributesAndChildContent()
    {
        using var context = DesignFixtureTestSupport.CreateContext();
        var cut = context.Render<SvgText>(parameters =>
            parameters
                .Add(component => component.X, "12")
                .Add(component => component.Y, "24")
                .Add(component => component.CssClass, "label")
                .Add(component => component.TextAnchor, "middle")
                .Add(
                    component => component.AdditionalAttributes,
                    new Dictionary<string, object> { ["data-kind"] = "height" }
                )
                .Add(
                    component => component.ChildContent,
                    (RenderFragment)(builder => builder.AddContent(0, "3"))
                )
        );

        Assert.That(cut.Markup, Does.Contain("x=\"12\""));
        Assert.That(cut.Markup, Does.Contain("text-anchor=\"middle\""));
        Assert.That(cut.Markup, Does.Contain("data-kind=\"height\""));
        Assert.That(cut.Markup, Does.Contain(">3</text>"));
        await DesignFixtureTestSupport.VerifyHtmlAsync(cut);
    }

    [Test]
    public void PersistedDisplayModeParsingFallsBackForUnknownValues()
    {
        Assert.Multiple(() =>
        {
            Assert.That(
                PersistedSettings.ParseThrowDisplayMode("local"),
                Is.EqualTo(DetailViewModel.ThrowDisplayMode.Local)
            );
            Assert.That(
                PersistedSettings.ParseThrowDisplayMode("Name"),
                Is.EqualTo(DetailViewModel.ThrowDisplayMode.Name)
            );
            Assert.That(
                PersistedSettings.ParseThrowDisplayMode("unexpected"),
                Is.EqualTo(DetailViewModel.ThrowDisplayMode.Global)
            );
            Assert.That(PersistedSettings.StorageKey, Is.EqualTo("settings"));
        });
    }

    [Test]
    public void BatchSplitsSequenceIntoFixedSizeGroupsAndHandlesEmptyInput()
    {
        var groups = Siteswaps
            .Components.MyLinqExtensions.Batch(new[] { 1, 2, 3, 4, 5 }, 2)
            .Select(group => group.ToArray())
            .ToArray();
        var empty = Siteswaps.Components.MyLinqExtensions.Batch(Array.Empty<int>(), 3).ToArray();

        Assert.That(groups, Is.EqualTo(new[] { new[] { 1, 2 }, new[] { 3, 4 }, new[] { 5 } }));
        Assert.That(empty, Is.Empty);
    }
}

public sealed class PassistDiagramGeometryTests
{
    [Test]
    public void GeometryUsesInvariantCoordinatesAndHandlesStraightAndCurvedArrows()
    {
        var straight = PassistDiagramGeometry.BuildArrowPath(0.5m, 1, 0, 1, 1m);
        var curved = PassistDiagramGeometry.BuildArrowPath(0.5m, 0, 0, 0, 1m);
        var sameLine = PassistDiagramGeometry.BuildArrowPath(0.5m, 2, 1, 1, 1m);
        var size = PassistDiagramGeometry.ViewSize(4, 2, 1m);

        Assert.Multiple(() =>
        {
            Assert.That(straight, Does.StartWith("M"));
            Assert.That(straight, Does.Contain(" L"));
            Assert.That(curved, Does.Contain("C"));
            Assert.That(sameLine, Does.Contain("C"));
            Assert.That(size.Width, Is.EqualTo(330m));
            Assert.That(size.Height, Is.EqualTo(240m));
            Assert.That(PassistDiagramGeometry.X(1m, 70m), Is.EqualTo(125m));
            Assert.That(PassistDiagramGeometry.Y(2), Is.EqualTo(270m));
            Assert.That(PassistDiagramGeometry.ColumnWidth(2m), Is.EqualTo(35m));
        });
    }
}
