using Bunit;
using FluentAssertions;
using Siteswaps.Generator.Components.Feeding;
using Siteswaps.Generator.Components.SiteswapLab;
using Siteswaps.Test.Design;

namespace Siteswaps.Test.Components;

public sealed class PassingThrowChipRowTests
{
    [Test]
    public void Selection_Shows_Both_An_Incoming_Source_And_Its_Landing()
    {
        using var context = DesignFixtureTestSupport.CreateContext();
        PassingEditorLanding[] landings =
        [
            new(0, 0, 1, 0, 1, 1, PassOrSelf.Pass),
            new(1, 0, 0, 1, 0, 1, PassOrSelf.Pass),
        ];
        var row = context.Render<PassingThrowChipRow>(p =>
            p.Add(c => c.Chips, Chips())
                .Add(c => c.Person, 0)
                .Add(c => c.Selection, new PassingThrowSlot(1, 0))
                .Add(c => c.Landings, landings)
                .Add(c => c.ChipClicked, _ => { })
        );

        row.FindAll(".is-incoming").Should().ContainSingle();
        row.FindAll(".is-landing").Should().ContainSingle();
        row.Find(".is-incoming .feeding-beat-throw").TextContent.Should().Be("1");
        row.Find(".is-landing .feeding-beat-throw").TextContent.Should().Be("2");
    }

    [Test]
    public void Unrelated_Collision_Remains_Visible()
    {
        using var context = DesignFixtureTestSupport.CreateContext();
        PassingEditorLanding[] landings =
        [
            new(0, 0, 0, 1, 0, 2, PassOrSelf.Self),
            new(1, 0, 0, 1, 0, 1, PassOrSelf.Pass),
        ];
        var row = context.Render<PassingThrowChipRow>(p =>
            p.Add(c => c.Chips, Chips())
                .Add(c => c.Person, 0)
                .Add(c => c.Selection, new PassingThrowSlot(2, 0))
                .Add(c => c.Landings, landings)
                .Add(c => c.ChipClicked, _ => { })
        );

        var collision = row.FindAll(".collision").Should().ContainSingle().Which;
        collision.ClassList.Should().NotContain("is-unrelated");
        collision.GetAttribute("aria-label").Should().Contain("Collision");
    }

    [Test]
    public void Partial_Filter_Does_Not_Report_Unknown_Incoming_Throws_As_Missing()
    {
        using var context = DesignFixtureTestSupport.CreateContext();
        var row = context.Render<PassingThrowChipRow>(p =>
            p.Add(c => c.Chips, Chips())
                .Add(c => c.Landings, Array.Empty<PassingEditorLanding>())
                .Add(c => c.ShowEmptyTargets, false)
                .Add(c => c.ChipClicked, _ => { })
        );

        row.FindAll(".unfilled, .collision, .is-incoming, .is-landing").Should().BeEmpty();
    }

    private static FeedingThrowDisplay.Chip[] Chips() =>
        [new("1", PassOrSelf.Self, 1, 0), new("2", PassOrSelf.Self, 2, 1)];
}
