using FluentAssertions;
using Siteswaps.Generator.Components.Feeding;
using Siteswaps.Generator.Components.Internal.EasyFilter;
using Siteswaps.Generator.Components.SiteswapLab;
using Siteswaps.Generator.Components.State;
using Siteswaps.Generator.Components.State.FilterTrees;
using Siteswaps.Generator.Components.WizardPage;
using Siteswaps.Generator.Core.Generator.Filter;

namespace Siteswaps.Generator.Test.Components.SiteswapLab;

[TestFixture]
public class PassingSolverFiltersTests
{
    [Test]
    public void Exhaustive_Search_Continues_Beyond_The_Old_Step_Limit()
    {
        var state = new PassingEditorState("000000000");
        var slots = Enumerable
            .Range(0, state.Period)
            .Select(beat => new PassingThrowSlot(0, beat))
            .ToHashSet();

        var count = PassingBacktrackingSolver
            .Generate(
                state,
                slots,
                null,
                fromScratch: true,
                allowedHeights: Enumerable.Range(0, 9).ToHashSet()
            )
            .OfType<PassingThrowValue[][]>()
            .Take(100_000)
            .Count();

        count.Should().Be(100_000);
    }

    [Test]
    public void Random_Search_Returns_Varied_Results_That_Match_The_Filter()
    {
        var state = new PassingEditorState("000");
        var slots = Enumerable
            .Range(0, state.Period)
            .Select(beat => new PassingThrowSlot(0, beat))
            .ToHashSet();
        var filter = Number(0, 1, null);
        var results = PassingBacktrackingSolver
            .Generate(
                state,
                slots,
                filter,
                fromScratch: true,
                allowedHeights: new HashSet<int> { 0, 1, 2, 3 },
                randomize: true
            )
            .OfType<PassingThrowValue[][]>()
            .Take(30)
            .ToArray();

        results.Should().HaveCount(30);
        results
            .Select(row => string.Join(",", row[0].Select(cell => cell.Height)))
            .Distinct()
            .Should()
            .HaveCountGreaterThan(1);
        results.Should().OnlyContain(result => result[0].Count(cell => cell.Height == 0) == 1);
    }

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

    [Test]
    public void Local_State_Filter_Counts_Incoming_Passes_For_The_Recipient()
    {
        var state = new PassingEditorState();
        var throws = state
            .People.Select(
                (_, person) =>
                    Enumerable.Repeat(new PassingThrowValue(0, person), state.Period).ToArray()
            )
            .ToArray();
        throws[0][0] = new PassingThrowValue(1, 1);
        state.RestoreThrows(throws);
        var occupied = new EasyStateFilter.StateFilter([StateValue.Occupied]);

        PassingSolverFilters
            .Matches(new FilterLeaf(occupied with { JugglerIndex = 1 }), state)
            .Should()
            .BeTrue();
        PassingSolverFilters
            .Matches(new FilterLeaf(occupied with { JugglerIndex = 2 }), state)
            .Should()
            .BeFalse();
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
