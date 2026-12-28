using Bunit;
using Siteswaps.Generator.Core.Generator;
using Webassembly.Components.DesignTests.Home;
using Webassembly.Components.DesignTests.Wizard;

namespace Siteswaps.Test.Design;

public sealed class BrandMarkHtmlSnapshotTests
{
    [Test]
    public Task StaticBrandMark() => VerifyBrandMarkAsync();

    private static async Task VerifyBrandMarkAsync()
    {
        using var context = DesignFixtureTestSupport.CreateContext();
        var cut = context.Render<BrandMark>();
        await DesignFixtureTestSupport.VerifyHtmlAsync(cut);
    }
}

public sealed class HeaderChromeHtmlSnapshotTests
{
    [Test]
    public async Task FirstStep()
    {
        using var context = DesignFixtureTestSupport.CreateContext();
        var cut = context.Render<HeaderChrome>();
        await DesignFixtureTestSupport.VerifyHtmlAsync(cut);
    }

    [Test]
    public async Task MiddleStepWithVisitedPreviousStep()
    {
        using var context = DesignFixtureTestSupport.CreateContext();
        var cut = context.Render<HeaderChrome>(parameters =>
            parameters
                .Add(component => component.Current, 1)
                .Add(component => component.Visited, new HashSet<int> { 0, 1 })
        );
        await DesignFixtureTestSupport.VerifyHtmlAsync(cut);
    }

    [Test]
    public async Task ResultsStep()
    {
        using var context = DesignFixtureTestSupport.CreateContext();
        var cut = context.Render<HeaderChrome>(parameters =>
            parameters
                .Add(component => component.Current, 3)
                .Add(component => component.Visited, new HashSet<int> { 0, 1, 2, 3 })
        );
        await DesignFixtureTestSupport.VerifyHtmlAsync(cut);
    }
}

public sealed class StepJugglersPeriodHtmlSnapshotTests
{
    [Test]
    public async Task DefaultValues()
    {
        using var context = DesignFixtureTestSupport.CreateContext();
        var cut = context.Render<StepJugglersPeriod>();
        await DesignFixtureTestSupport.VerifyHtmlAsync(cut);
    }

    [Test]
    public async Task MinimumValues()
    {
        using var context = DesignFixtureTestSupport.CreateContext();
        var cut = context.Render<StepJugglersPeriod>(parameters =>
            parameters.Add(component => component.Jugglers, 2).Add(component => component.Period, 1)
        );
        await DesignFixtureTestSupport.VerifyHtmlAsync(cut);
    }

    [Test]
    public async Task MaximumValues()
    {
        using var context = DesignFixtureTestSupport.CreateContext();
        var cut = context.Render<StepJugglersPeriod>(parameters =>
            parameters
                .Add(component => component.Jugglers, 20)
                .Add(component => component.Period, 30)
        );
        await DesignFixtureTestSupport.VerifyHtmlAsync(cut);
    }
}

public sealed class StepClubsThrowsHtmlSnapshotTests
{
    [Test]
    public async Task DefaultClubRangeAndThrowSelection()
    {
        using var context = DesignFixtureTestSupport.CreateContext();
        var cut = context.Render<StepClubsThrows>();
        await DesignFixtureTestSupport.VerifyHtmlAsync(cut);
    }

    [Test]
    public async Task NarrowClubRangeAndSingleAllowedThrow()
    {
        using var context = DesignFixtureTestSupport.CreateContext();
        var cut = context.Render<StepClubsThrows>(parameters =>
            parameters
                .Add(component => component.MinClubs, 6)
                .Add(component => component.MaxClubs, 6)
                .Add(
                    component => component.SelectedThrows,
                    [Siteswaps.Generator.Components.State.Throw.Zip]
                )
        );
        await DesignFixtureTestSupport.VerifyHtmlAsync(cut);
    }
}

public sealed class ResultsHtmlSnapshotTests
{
    [Test]
    public async Task ThreeResults()
    {
        using var context = DesignFixtureTestSupport.CreateContext();
        var cut = context.Render<Results>();
        await DesignFixtureTestSupport.VerifyHtmlAsync(cut);
    }

    [Test]
    public async Task OneResult()
    {
        using var context = DesignFixtureTestSupport.CreateContext();
        var cut = context.Render<Results>(parameters =>
            parameters.Add(
                component => component.ResultItems,
                [Siteswaps.Generator.Core.Generator.Siteswap.CreateFromCorrect("777")]
            )
        );
        await DesignFixtureTestSupport.VerifyHtmlAsync(cut);
    }

    [Test]
    public async Task NoMatchingResults()
    {
        using var context = DesignFixtureTestSupport.CreateContext();
        var cut = context.Render<Results>(parameters =>
            parameters.Add(component => component.ResultItems, [])
        );
        await DesignFixtureTestSupport.VerifyHtmlAsync(cut);
    }

    [Test]
    public async Task GeneratingWithoutResults()
    {
        using var context = DesignFixtureTestSupport.CreateContext();
        var cut = context.Render<Results>(parameters =>
            parameters
                .Add(component => component.ResultItems, [])
                .Add(component => component.IsGenerating, true)
        );
        await DesignFixtureTestSupport.VerifyHtmlAsync(cut);
    }

    [Test]
    public async Task GeneratingWithResults()
    {
        using var context = DesignFixtureTestSupport.CreateContext();
        var cut = context.Render<Results>(parameters =>
            parameters.Add(component => component.IsGenerating, true)
        );
        await DesignFixtureTestSupport.VerifyHtmlAsync(cut);
    }
}
