using Bunit;
using Microsoft.AspNetCore.Components;
using Siteswaps.Components.Wizard;
using Siteswaps.Generator.Components.WizardPage.Controls;
using Siteswaps.Generator.Components.WizardPage.Results;
using Siteswaps.Generator.Core.Generator;

namespace Siteswaps.Test.Design.Interactions;

public sealed class ProgressDotsInteractionTests
{
    [Test]
    public async Task SelectingAVisitedStepUpdatesTheVisibleCurrentStep()
    {
        using var context = DesignFixtureTestSupport.CreateContext();
        var selectedStep = 0;
        var visited = new HashSet<int> { 0, 1 };
        var cut = context.Render<ProgressDots>(parameters =>
            parameters
                .Add(component => component.Total, 4)
                .Add(component => component.Current, selectedStep)
                .Add(component => component.Visited, visited)
                .Add(
                    component => component.StepSelected,
                    EventCallback.Factory.Create<int>(this, step => selectedStep = step)
                )
        );

        await cut.Find("button[aria-label='Step 2']").ClickAsync();
        cut.Render(parameters =>
            parameters
                .Add(component => component.Total, 4)
                .Add(component => component.Current, selectedStep)
                .Add(component => component.Visited, visited)
                .Add(
                    component => component.StepSelected,
                    EventCallback.Factory.Create<int>(this, step => selectedStep = step)
                )
        );

        await DesignFixtureTestSupport.VerifyHtmlAsync(cut);
    }
}

public sealed class StepperInteractionTests
{
    [Test]
    public async Task IncreaseChangesTheVisibleValue()
    {
        using var context = DesignFixtureTestSupport.CreateContext();
        var cut = context.Render<PeriodStepper>(parameters =>
            parameters.Add(component => component.Value, 5)
        );

        await cut.Find("button[aria-label='Increase period']").ClickAsync();

        await DesignFixtureTestSupport.VerifyHtmlAsync(cut);
    }

    [Test]
    public async Task OutOfRangeEntryShowsVisibleClampFeedback()
    {
        using var context = DesignFixtureTestSupport.CreateContext();
        var cut = context.Render<PeriodStepper>(parameters =>
            parameters.Add(component => component.Value, 5)
        );

        await cut.Find("input[type='number']").ChangeAsync("99");

        await DesignFixtureTestSupport.VerifyHtmlAsync(cut);
    }
}

public sealed class StepClubsThrowsInteractionTests
{
    [Test]
    public async Task ChangingClubMinimumUpdatesTheVisibleRange()
    {
        using var context = DesignFixtureTestSupport.CreateContext();
        var cut = context.Render<DualRangeSlider>(parameters =>
            parameters
                .Add(component => component.LowerBound, 5)
                .Add(component => component.UpperBound, 7)
                .Add(component => component.Min, 5)
                .Add(component => component.Max, 7)
                .Add(component => component.MinLabel, "Clubs minimum")
                .Add(component => component.MaxLabel, "Clubs maximum")
        );

        await cut.Find("input[aria-label='Clubs minimum']").ChangeAsync("6");

        await DesignFixtureTestSupport.VerifyHtmlAsync(cut);
    }

    [Test]
    public async Task TogglingAThrowChangesItsVisibleSelection()
    {
        using var context = DesignFixtureTestSupport.CreateContext();
        var cut = context.Render<Webassembly.Components.DesignTests.Wizard.StepClubsThrows>();

        await cut.Find("button[aria-pressed='true']").ClickAsync();

        await DesignFixtureTestSupport.VerifyHtmlAsync(cut);
    }
}

public sealed class ResultsInteractionTests
{
    [Test]
    public async Task DenseModeToggleUpdatesItsVisiblePressedState()
    {
        using var context = DesignFixtureTestSupport.CreateContext();
        var cut = context.Render<ResultsView>(parameters =>
            parameters
                .Add(
                    component => component.Results,
                    [Siteswaps.Generator.Core.Generator.Siteswap.CreateFromCorrect("777")]
                )
                .Add(component => component.NumberOfJugglers, 2)
        );

        await cut.Find("button[data-testid='wizard-dense-mode']").ClickAsync();

        await DesignFixtureTestSupport.VerifyHtmlAsync(cut);
    }

    [Test]
    public async Task LoadMoreRevealsTheRemainingVisibleResult()
    {
        using var context = DesignFixtureTestSupport.CreateContext();
        var results = Enumerable
            .Repeat(Siteswaps.Generator.Core.Generator.Siteswap.CreateFromCorrect("3"), 41)
            .ToList();
        var cut = context.Render<ResultsView>(parameters =>
            parameters
                .Add(component => component.Results, results)
                .Add(component => component.NumberOfJugglers, 1)
        );

        await cut.Find("button.wizard-load-more").ClickAsync();

        await DesignFixtureTestSupport.VerifyHtmlAsync(cut);
    }
}
