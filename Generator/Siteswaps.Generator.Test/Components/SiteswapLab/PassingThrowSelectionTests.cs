using FluentAssertions;
using Siteswaps.Generator.Components.Internal.EasyFilter;
using Siteswaps.Generator.Components.SiteswapLab;
using Siteswaps.Generator.Components.State;
using Siteswaps.Generator.Components.State.FilterTrees;

namespace Siteswaps.Generator.Test.Components.SiteswapLab;

[TestFixture]
public class PassingThrowSelectionTests
{
    [Test]
    public void Named_And_Unnamed_Throws_Toggle_As_Groups()
    {
        var options = PassingThrowSelection.Options(8, 3, true).ToArray();
        var tak = options
            .Where(option => PassingThrowSelection.GroupName(option, 3) == "Tak")
            .ToArray();
        var unnamed = options
            .Where(option => PassingThrowSelection.GroupName(option, 3) == "0.x")
            .ToArray();
        tak.Should().HaveCount(2);
        unnamed.Should().HaveCount(2);
        var selected = new HashSet<PassingThrowOption>();
        PassingThrowSelection.ToggleGroup(selected, tak);
        selected.Should().BeEquivalentTo(tak);
        PassingThrowSelection.ToggleGroup(selected, tak);
        selected.Should().BeEmpty();
    }

    [Test]
    public void Defaults_Enable_Sync_Passes_Only_For_One_Zone()
    {
        var single = PassingThrowSelection.Defaults(12, 1);
        var multiple = PassingThrowSelection.Defaults(12, 2);

        single
            .Should()
            .BeEquivalentTo(
                new PassingThrowOption[]
                {
                    new(false, 1),
                    new(false, 2),
                    new(false, 3),
                    new(false, 4),
                    new(true, 3),
                    new(true, 4),
                }
            );
        multiple.Should().Contain(new PassingThrowOption(false, 2));
        multiple.Should().Contain(new PassingThrowOption(true, 3));
        multiple.Should().NotContain(new PassingThrowOption(true, 2));
        PassingThrowSelection
            .Options(12, 2, false)
            .Select(option => option.Height)
            .Should()
            .Equal(0, 2, 4, 6, 8, 10, 12);
    }

    [Test]
    public void Changing_Zones_Preserves_Local_Self_Choices_And_Applies_Sync_Pass_Defaults()
    {
        var selected = PassingThrowSelection.Defaults(12, 1);
        selected.Remove(new(false, 3));
        var multiple = PassingThrowSelection.ChangeTimeZones(selected, 12, 1, 2);
        multiple.Should().NotContain(new PassingThrowOption(false, 6));
        multiple.Should().Contain(new PassingThrowOption(false, 4));
        multiple.Should().NotContain(new PassingThrowOption(true, 4));
        var single = PassingThrowSelection.ChangeTimeZones(multiple, 12, 2, 1);
        single.Should().NotContain(new PassingThrowOption(false, 3));
        single.Should().Contain(new PassingThrowOption(true, 3));
        single.Should().Contain(new PassingThrowOption(true, 4));
    }

    [Test]
    public void Switching_Unchanged_Defaults_To_One_Zone_Uses_Synchronous_Defaults()
    {
        var multiple = PassingThrowSelection.Defaults(13, 2);
        PassingThrowSelection
            .ChangeTimeZones(multiple, 13, 2, 1)
            .Should()
            .BeEquivalentTo(PassingThrowSelection.Defaults(13, 1));
    }

    [Test]
    public void Names_Distinguish_Synchronous_Passes_And_Local_Throws()
    {
        PassingThrowSelection.Name(0, 2).Should().Be("0");
        PassingThrowSelection.Name(2, 2).Should().Be("Zip");
        PassingThrowSelection.Name(3, 2, isPass: true).Should().Be("Tak");
        PassingThrowSelection.Name(5, 2, isPass: true).Should().Be("Zap");
        PassingThrowSelection.Name(2, 2, isPass: true).Should().Be("1p");
        PassingThrowSelection.Name(6, 2, isPass: true).Should().Be("3p");
        PassingThrowSelection.Name(10, 2).Should().Be("Triple");
        PassingThrowSelection.Name(12, 2).Should().Be("Quad");
    }

    [Test]
    public void Feedee_Routes_Require_The_Opt_In()
    {
        PassingThrowSelection.AllowsFeedeeRoute(1, 2, false).Should().BeFalse();
        PassingThrowSelection.AllowsFeedeeRoute(2, 1, false).Should().BeFalse();
        PassingThrowSelection.AllowsFeedeeRoute(0, 1, false).Should().BeTrue();
        PassingThrowSelection.AllowsFeedeeRoute(1, 0, false).Should().BeTrue();
        PassingThrowSelection.AllowsFeedeeRoute(1, 1, false).Should().BeTrue();
        PassingThrowSelection.AllowsFeedeeRoute(1, 2, true).Should().BeTrue();
    }

    [Test]
    public void Search_Requires_Opt_In_For_A_Pass_Between_Feedees()
    {
        var state = new PassingEditorState();
        while (state.Period > 1)
            state.RemoveBeat();
        state.InitializeTimeZones([0, 0, 0]);
        var slots = Enumerable
            .Range(0, 3)
            .Select(person => new PassingThrowSlot(person, 0))
            .ToHashSet();
        var filter = new FilterLeaf(
            new EasyNumberFilter.NumberFilter
            {
                Amount = 1,
                Type = EasyNumberFilter.NumberFilterType.Exactly,
                Throw = Throw.AnyPass,
                JugglerIndex = 1,
                PassTargetIndex = 2,
            }
        );
        var options = new HashSet<PassingThrowOption> { new(false, 0), new(true, 1) };
        var without = PassingBacktrackingSolver
            .Generate(
                state,
                slots,
                filter,
                fromScratch: true,
                throwRules: new PassingThrowRules(options, false)
            )
            .OfType<PassingThrowValue[][]>()
            .ToArray();
        var with = PassingBacktrackingSolver
            .Generate(
                state,
                slots,
                filter,
                fromScratch: true,
                throwRules: new PassingThrowRules(options, true)
            )
            .OfType<PassingThrowValue[][]>()
            .Take(1)
            .ToArray();
        without.Should().BeEmpty();
        with.Should().ContainSingle();
    }

    [Test]
    public void Same_Height_Can_Be_Allowed_For_Self_Or_Pass_Independently()
    {
        var options = new HashSet<PassingThrowOption> { new(false, 2) };
        PassingThrowSelection.Allows(options, 0, 0, 2).Should().BeTrue();
        PassingThrowSelection.Allows(options, 0, 1, 2).Should().BeFalse();
        options.Add(new(true, 2));
        PassingThrowSelection.Allows(options, 0, 1, 2).Should().BeTrue();
        PassingThrowSelection.Allows(options, 0, 0, 3).Should().BeFalse();
    }

    [Test]
    public void Targeted_Pass_Filter_Checks_Height_And_Recipient()
    {
        var state = new PassingEditorState();
        var values = state
            .People.Select(
                (_, person) =>
                    Enumerable.Repeat(new PassingThrowValue(0, person), state.Period).ToArray()
            )
            .ToArray();
        values[0][0] = new PassingThrowValue(2, 1);
        values[0][1] = new PassingThrowValue(2, 0);
        values[0][2] = new PassingThrowValue(2, 2);
        state.RestoreThrows(values);
        var filter = new EasyNumberFilter.NumberFilter
        {
            Amount = 1,
            Type = EasyNumberFilter.NumberFilterType.Exactly,
            Throw = new Throw("Single", 2, "Single"),
            JugglerIndex = 0,
            PassTargetIndex = 1,
            PassOnly = true,
        };
        PassingSolverFilters.Matches(new FilterLeaf(filter), state).Should().BeTrue();
        PassingSolverFilters
            .Matches(new FilterLeaf(filter with { Amount = 3 }), state)
            .Should()
            .BeFalse();
        PassingSolverFilters
            .Matches(new FilterLeaf(filter with { PassTargetIndex = 2 }), state)
            .Should()
            .BeTrue();
        PassingSolverFilters
            .Matches(
                new FilterLeaf(filter with { Throw = new Throw("Double", 4, "Double") }),
                state
            )
            .Should()
            .BeFalse();
    }

    [Test]
    public void Search_Respects_Self_And_Pass_Selections()
    {
        var state = new PassingEditorState("000");
        var slots = Enumerable
            .Range(0, state.Period)
            .Select(beat => new PassingThrowSlot(0, beat))
            .ToHashSet();
        var results = PassingBacktrackingSolver
            .Generate(
                state,
                slots,
                null,
                fromScratch: true,
                throwRules: new PassingThrowRules(
                    new HashSet<PassingThrowOption> { new(false, 0) },
                    true
                )
            )
            .OfType<PassingThrowValue[][]>()
            .ToArray();
        results.Should().ContainSingle();
        results[0][0].Should().OnlyContain(cell => cell.Height == 0 && cell.TargetPerson == 0);
    }
}
