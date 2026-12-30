using FluentAssertions;
using Siteswaps.Generator.Components.Feeding;
using Siteswaps.Generator.Components.Internal.EasyFilter;
using Siteswaps.Generator.Components.SiteswapLab;
using Siteswaps.Generator.Components.State;
using Siteswaps.Generator.Components.State.FilterTrees;
using Siteswaps.Generator.Components.WizardPage;

namespace Siteswaps.Generator.Test.Components.SiteswapLab;

[TestFixture]
public class PassingSolverFiltersTests
{
    [Test]
    public void Filter_Labels_Use_The_Table_Mode_Without_Changing_The_Height()
    {
        var global = PassingSolverFilters.DisplayThrow(2, 2, FeedingThrowDisplay.Mode.Global);
        var local = PassingSolverFilters.DisplayThrow(2, 2, FeedingThrowDisplay.Mode.Local);

        global.Should().Be(new Throw(global.Name, 2, "2"));
        local.Should().Be(new Throw(global.Name, 2, "1"));
    }

    [Test]
    public void Number_Filters_Respect_Person_Scope_And_Groups()
    {
        var state = new PassingEditorState("531");
        var three = Number(3, 1, 0);
        var five = Number(5, 0, null);

        PassingSolverFilters.Matches(new AndNode([three, five]), state).Should().BeFalse();
        PassingSolverFilters.Matches(new OrNode([three, five]), state).Should().BeTrue();
    }

    [Test]
    public void Pattern_Passes_Use_The_Landing_Person()
    {
        var state = new PassingEditorState();
        state.InitializeThrowsForFirstEntry();
        state.SetTarget(1, 0, 2).Should().BeTrue();
        var pattern = new NewPatternFilterInformation(
            [Throw.AnyPass],
            new PatternRotation(1),
            true,
            false
        );

        PassingSolverFilters.Matches(new FilterLeaf(pattern), state).Should().BeTrue();
    }

    [Test]
    public void State_Filter_Checks_Future_Occupancy()
    {
        var state = new PassingEditorState("000");
        var free = new EasyStateFilter.StateFilter(false, false);

        PassingSolverFilters.Matches(new FilterLeaf(free), state).Should().BeTrue();
    }

    private static FilterLeaf Number(int height, int amount, int? person) =>
        new(
            new EasyNumberFilter.NumberFilter
            {
                Throw = new Throw(
                    height.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    height,
                    height.ToString(System.Globalization.CultureInfo.InvariantCulture)
                ),
                Amount = amount,
                Type = EasyNumberFilter.NumberFilterType.Exactly,
                JugglerIndex = person,
            }
        );
}
