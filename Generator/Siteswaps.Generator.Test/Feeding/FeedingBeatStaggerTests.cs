using FluentAssertions;

namespace Siteswaps.Generator.Test.Feeding;

/// <summary>
/// Normal feed: A on TimeZone 0, B1/B2 on TimeZone 1 (half beat vs feeder, sync with each other).
/// Combination overview must stagger throw rows like Details <c>sdv-hero-throws</c>.
/// </summary>
[TestFixture]
public class FeedingBeatStaggerTests
{
    [Test]
    public void FeedingJugglerOverview_Applies_TimeZone_Stagger_Css_Vars()
    {
        var overview = ReadGeneratorSource(
            Path.Combine("Components", "Feeding", "FeedingJugglerOverview.razor")
        );
        var sharedTable = ReadGeneratorSource(
            Path.Combine("..", "..", "Siteswaps.Components", "Details", "PatternTable.razor")
        );

        overview.Should().Contain("row.Juggler,");
        overview.Should().Contain("row.NumberOfJugglers,");
        sharedTable.Should().Contain("--feeding-stagger:@row.Stagger");
        sharedTable.Should().Contain("--feeding-jugglers:@row.StaggerCount");
    }

    [Test]
    public void FeedingPage_Css_Offsets_Throws_By_Stagger_Fraction()
    {
        var css = ReadGeneratorSource(
            Path.Combine("..", "..", "Siteswaps.Components", "Details", "PatternTable.razor.css")
        );
        var table = ReadGeneratorSource(
            Path.Combine("..", "..", "Siteswaps.Components", "Details", "PatternTable.razor")
        );

        css.Should().Contain("--pattern-phase").And.Contain("(44px + 8px)");
        table.Should().Contain("--pattern-phase-count").And.Contain("row.StaggerCount");
    }

    [Test]
    public void Throw_Chips_Expose_Button_Selection_And_Landing_Status()
    {
        var chipRow = ReadGeneratorSource(
            Path.Combine("Components", "Feeding", "FeedingThrowChipRow.razor")
        );
        var chipButton = ReadGeneratorSource(
            Path.Combine("Components", "Feeding", "FeedingThrowChipButton.razor")
        );
        var overview = ReadGeneratorSource(
            Path.Combine("Components", "Feeding", "FeedingJugglerOverview.razor")
        );

        chipButton.Should().Contain("<button type=\"button\"");
        chipButton.Should().Contain("aria-pressed=");
        chipRow.Should().Contain("is-selected");
        chipRow.Should().Contain("is-landing");
        overview.Should().Contain("role=\"status\"");
        overview.Should().Contain("aria-live=\"polite\"");
    }

    private static string ReadGeneratorSource(string relativePathUnderGeneratorProject) =>
        File.ReadAllText(
            Path.Combine(
                TestContext.CurrentContext.TestDirectory,
                "..",
                "..",
                "..",
                "..",
                "Siteswaps.Generator",
                relativePathUnderGeneratorProject
            )
        );
}
