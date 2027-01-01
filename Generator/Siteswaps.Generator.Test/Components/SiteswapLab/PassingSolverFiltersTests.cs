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
    [TestCase(-1, 1, 0)]
    [TestCase(-1, 2, null)]
    [TestCase(2, 2, 0)]
    [TestCase(2, 1, null)]
    public void Table_Pass_Target_Matches_The_Displayed_Default_Or_Explicit_Selection(
        int selectedTarget,
        int actualTarget,
        int? expectedRotation
    )
    {
        var table = new EasyThrowTableFilter.TableFilter([5, -1, -1], [selectedTarget, -1, -1]);
        PassingThrowValue[][] values =
        [
            [new(5, actualTarget)],
            [new(2, 1)],
            [new(2, 2)],
        ];

        PassingSolverFilters.TableRotation(table, values, [0, 1, 1]).Should().Be(expectedRotation);
    }

    [Test]
    public void Shared_Table_Resolves_Default_Targets_Before_Generation()
    {
        var state = new PassingEditorState();
        var table = new EasyThrowTableFilter.TableFilter(
            [5, -1, -1, 7, -1, -1, 9, -1, -1],
            [-1, -1, -1, -1, -1, -1, 2, -1, -1]
        );

        var expanded = PassingSolverFilters.ExpandTablesForGeneration(new FilterLeaf(table), state);

        WizardFilterTree
            .Leaves(new FilterTree(expanded))
            .Select(leaf => WizardFilterTree.Unwrap(leaf.Filter))
            .OfType<EasyThrowTableFilter.TableFilter>()
            .Should()
            .ContainSingle()
            .Which.Targets.Should()
            .Equal(1, -1, -1, 1, -1, -1, 2, -1, -1);
    }

    [Test]
    public void Multiple_Sparse_Tables_And_Pass_Counts_Find_A_Shared_Solution()
    {
        var state = new PassingEditorState();
        var first = Enumerable.Repeat(-1, 15).ToArray();
        first[1] = 9;
        first[5] = 5;
        var second = Enumerable.Repeat(-1, 15).ToArray();
        second[9] = 5;
        second[10] = 4;
        var targets = Enumerable.Repeat(-1, 15).ToArray();
        targets[9] = 2;
        var filters = new AndNode([
            new FilterLeaf(new EasyThrowTableFilter.TableFilter(first)),
            new FilterLeaf(new EasyThrowTableFilter.TableFilter(second, targets)),
            new FilterLeaf(
                new EasyNumberFilter.NumberFilter
                {
                    Throw = Throw.AnyPass,
                    Amount = 1,
                    Type = EasyNumberFilter.NumberFilterType.AtLeast,
                    JugglerIndex = 1,
                }
            ),
            new FilterLeaf(
                new EasyNumberFilter.NumberFilter
                {
                    Throw = Throw.AnyPass,
                    Amount = 1,
                    Type = EasyNumberFilter.NumberFilterType.AtLeast,
                    JugglerIndex = 2,
                }
            ),
        ]);
        var slots = Enumerable
            .Range(0, 3)
            .SelectMany(person =>
                Enumerable.Range(0, 5).Select(beat => new PassingThrowSlot(person, beat))
            )
            .ToHashSet();
        var result = PassingBacktrackingSolver
            .Generate(
                state,
                slots,
                filters,
                fromScratch: true,
                randomize: true,
                throwRules: new(PassingThrowSelection.Defaults(13, 2), false)
            )
            .Take(100)
            .OfType<PassingThrowValue[][]>()
            .FirstOrDefault();
        result.Should().NotBeNull();
        PassingSolverFilters.Matches(filters, state).Should().BeTrue();
    }

    [Test]
    public void Sparse_Shared_Table_Finds_A_Result_With_Feeder_Only_Passes()
    {
        var state = new PassingEditorState();
        var heights = Enumerable.Repeat(-1, 15).ToArray();
        heights[1] = 9;
        heights[5] = 5;
        var filter = new FilterLeaf(new EasyThrowTableFilter.TableFilter(heights));
        var slots = Enumerable
            .Range(0, 3)
            .SelectMany(person =>
                Enumerable.Range(0, 5).Select(beat => new PassingThrowSlot(person, beat))
            )
            .ToHashSet();
        var rules = new PassingThrowRules(PassingThrowSelection.Defaults(13, 2), false);
        var result = PassingBacktrackingSolver
            .Generate(state, slots, filter, fromScratch: true, randomize: true, throwRules: rules)
            .Take(100)
            .OfType<PassingThrowValue[][]>()
            .FirstOrDefault();
        result.Should().NotBeNull();
        PassingSolverFilters.TableRotation(new(heights), result!, [0, 1, 1]).Should().HaveValue();
    }

    [Test]
    public void Table_Expands_To_Rows_With_A_Shared_Rotation_Constraint()
    {
        var state = new PassingEditorState();
        var table = new EasyThrowTableFilter.TableFilter([0, 9, -1, -1, 5, -1]);
        var expanded = PassingSolverFilters.ExpandTablesForGeneration(new FilterLeaf(table), state);
        var rows = ((AndNode)expanded!)
            .Children.Cast<FilterLeaf>()
            .Where(leaf => leaf.Filter is NewPatternFilterInformation)
            .Select(leaf => (NewPatternFilterInformation)leaf.Filter)
            .ToArray();

        rows.Should().HaveCount(2);
        rows[0].PatternRotation.Value.Should().Be(0);
        rows[0].Pattern[0].Height.Should().Be(0);
        rows[0].Pattern[1].Height.Should().Be(-1);
        rows[1].PatternRotation.Value.Should().Be(1);
        rows[1].Pattern[0].Height.Should().Be(9);
        ((AndNode)expanded!)
            .Children.OfType<FilterLeaf>()
            .Should()
            .ContainSingle(leaf => leaf.Filter is EasyThrowTableFilter.TableFilter);
        table.Heights.Should().Equal(0, 9, -1, -1, 5, -1);
    }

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
    public void Table_Filter_Leaves_Zero_Slots_Open_And_Finds_Partial_Results()
    {
        var state = new PassingEditorState();
        var heights = Enumerable.Repeat(-1, 15).ToArray();
        heights[1] = 9;
        heights[5] = 5;
        var table = new FilterLeaf(new EasyThrowTableFilter.TableFilter(heights));
        var filters = new AndNode([
            new FilterLeaf(
                new EasyNumberFilter.NumberFilter
                {
                    Throw = Throw.AnyPass,
                    Amount = 1,
                    Type = EasyNumberFilter.NumberFilterType.AtLeast,
                    JugglerIndex = 1,
                }
            ),
            new FilterLeaf(
                new EasyNumberFilter.NumberFilter
                {
                    Throw = Throw.AnyPass,
                    Amount = 1,
                    Type = EasyNumberFilter.NumberFilterType.AtLeast,
                    JugglerIndex = 2,
                }
            ),
            table,
        ]);
        var slots = Enumerable
            .Range(0, 3)
            .SelectMany(person =>
                Enumerable.Range(0, 5).Select(beat => new PassingThrowSlot(person, beat))
            )
            .ToHashSet();
        var results = PassingBacktrackingSolver
            .Generate(
                state,
                slots,
                filters,
                fromScratch: true,
                allowedHeights: Enumerable.Range(0, 14).ToHashSet(),
                throwRules: new PassingThrowRules(PassingThrowSelection.Defaults(13, 2), false)
            )
            .Take(10000)
            .OfType<PassingThrowValue[][]>()
            .Take(3)
            .ToArray();

        results.Should().HaveCount(3);
        PassingSolverFilters.Matches(filters, state).Should().BeTrue();
        foreach (var result in results)
        {
            result[1].Select(cell => cell.Height).Should().Contain(9);
            result[2].Select(cell => cell.Height).Should().Contain(5);
        }
    }

    [Test]
    public void Table_Rotation_Keeps_Throws_In_Their_Juggler_Rows()
    {
        PassingThrowValue[][] values =
        [
            [new(5, 0), new(2, 0)],
            [new(2, 1), new(2, 1)],
            [new(2, 2), new(9, 2)],
        ];
        var table = new EasyThrowTableFilter.TableFilter([-1, 9, -1, -1, -1, 5]);
        PassingSolverFilters.TableRotation(table, values, [0, 1, 1]).Should().BeNull();
    }

    [Test]
    public void Table_Filter_Distinguishes_Zero_From_Free_Slots()
    {
        var state = new PassingEditorState("531");
        var free = new FilterLeaf(new EasyThrowTableFilter.TableFilter([-1, 3, -1]));
        var zero = new FilterLeaf(new EasyThrowTableFilter.TableFilter([-1, 0, -1]));

        PassingSolverFilters.Matches(free, state).Should().BeTrue();
        PassingSolverFilters.Matches(zero, state).Should().BeFalse();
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
