extern alias JifDetails;
using System.Collections.Immutable;

using FluentAssertions;
using Siteswaps.Generator.Components.Feeding;
using Siteswaps.Generator.Components.SiteswapLab;
using CausalArrow = JifDetails::Siteswap.Details.CausalDiagram.DiagramArrow;
using CausalStartPropsCalculator = JifDetails::Siteswap.Details.CausalDiagram.CausalStartPropsCalculator;
using DiagramSet = JifDetails::Siteswap.Details.CausalDiagram.DiagramSet;
using DiagramThrow = JifDetails::Siteswap.Details.CausalDiagram.DiagramThrow;
using Hand = JifDetails::Siteswap.Details.CausalDiagram.Hand;
using PassingDiagramBuilder = JifDetails::Siteswap.Details.CausalDiagram.PassingDiagramBuilder;
using Person = JifDetails::Siteswap.Details.CausalDiagram.Person;
using Siteswap = JifDetails::Siteswap.Details.Siteswap;
using SiteswapDiagramBuilder = JifDetails::Siteswap.Details.CausalDiagram.SiteswapDiagramBuilder;
using StartProps = JifDetails::Siteswap.Details.CausalDiagram.StartProps;

namespace Siteswaps.Generator.Test.Feeding;

[TestFixture]
public class CausalStartPropsTests
{
    [Test]
    public void Causal_roots_differ_from_existing_inventory_for_three_person_screenshot_pattern()
    {
        var timeZones = new[] { 0, 1, 1 };
        IReadOnlyList<int>[] heights =
        [
            [9, 6, 6, 6, 6],
            [6, 3, 6, 6, 6],
            [6, 6, 6, 6, 6],
        ];
        IReadOnlyList<int>[] targets =
        [
            [1, 0, 0, 0, 0],
            [1, 0, 1, 1, 1],
            [2, 2, 2, 2, 2],
        ];

        var graphCounts = GraphCounts(timeZones, heights, targets);
        var inventory = InventoryFor(timeZones, heights, targets);
        graphCounts["A"].Should().Be(new StartProps(Left: 0, Right: 1));
        graphCounts["B"].Should().Be(new StartProps(Left: 0, Right: 1));
        graphCounts["C"].Should().Be(new StartProps(Left: 0, Right: 1));
        inventory.Values.Sum(count => count.Left + count.Right).Should().Be(9);
        graphCounts.Values.Sum(count => count.Left + count.Right).Should().Be(3);
    }

    [Test]
    public void Causal_roots_differ_from_existing_inventory_for_two_person_feeding()
    {
        var timeZones = new[] { 0, 1 };
        IReadOnlyList<int>[] heights =
        [
            [5, 6],
            [9, 4],
        ];
        IReadOnlyList<int>[] targets =
        [
            [1, 0],
            [0, 1],
        ];

        var graphCounts = GraphCounts(timeZones, heights, targets);
        var inventory = InventoryFor(timeZones, heights, targets);
        graphCounts["A"].Should().Be(new StartProps(Left: 1, Right: 1));
        graphCounts["B"].Should().Be(new StartProps(Left: 0, Right: 0));
        inventory["A"].Should().Be(new ClubHands(Left: 1, Right: 2));
        inventory["B"].Should().Be(new ClubHands(Left: 2, Right: 1));
        graphCounts.Values.Sum(count => count.Left + count.Right).Should().Be(2);
        inventory.Values.Sum(count => count.Left + count.Right).Should().Be(6);
    }

    [TestCase("3", 1)]
    [TestCase("531", 1)]
    [TestCase("97522", 3)]
    [TestCase("441", 1)]
    public void Causal_root_count_is_repeatable_for_valid_siteswaps(
        string notation,
        int expectedRoots
    )
    {
        Siteswap.TryCreate(notation, out var siteswap).Should().BeTrue();
        var diagram = SiteswapDiagramBuilder.Build(siteswap!, numberOfJugglers: 1);
        var graphCounts = CausalStartPropsCalculator.Calculate(
            diagram.Throws,
            diagram.CausalArrows,
            diagram.Jugglers
        );

        graphCounts.Values.Sum(count => count.Left + count.Right).Should().Be(expectedRoots);
    }

    [Test]
    public void No_incoming_arrow_heuristic_misses_clubs_in_closed_causal_cycles()
    {
        Siteswap.TryCreate("2", out var siteswap).Should().BeTrue();
        var diagram = SiteswapDiagramBuilder.Build(siteswap!, numberOfJugglers: 1);
        var inferred = CausalStartPropsCalculator.Calculate(
            diagram.Throws,
            diagram.CausalArrows,
            diagram.Jugglers
        );

        inferred.Values.Sum(count => count.Left + count.Right).Should().Be(0);
        diagram.StartProps["A"].Should().Be(new StartProps(Left: 1, Right: 1));
    }

    [Test]
    public void Natural_remainder_fills_closed_cycle_for_siteswap_two()
    {
        Siteswap.TryCreate("2", out var siteswap).Should().BeTrue();
        var diagram = SiteswapDiagramBuilder.Build(siteswap!, numberOfJugglers: 1);
        var inferred = CausalStartPropsCalculator.CalculateWithNaturalRemainder(
            diagram.Throws,
            diagram.CausalArrows,
            diagram.Jugglers,
            (int)siteswap!.NumberOfObjects()
        );

        inferred.Should().BeEquivalentTo(diagram.StartProps);
    }

    [Test]
    public void Periodic_analysis_preserves_decimal_fallback_for_fractional_and_large_times()
    {
        foreach (var time in new[] { 0.25m, (decimal)long.MaxValue })
        {
            var diagram = SingleThrowPeriodicDiagram(time);
            var result = CausalStartPropsCalculator.AnalyzePeriodicCausalDiagram(diagram);

            result
                .StartProps.Should()
                .BeEquivalentTo(
                    new Dictionary<string, StartProps> { ["A"] = new(Left: 0, Right: 1) }
                );
            result.FullPeriodMultiplier.Should().Be(1);
            result.SeedingCompletionTime.Should().Be(time);
        }
    }

    [Test]
    public void Periodic_analysis_preserves_int_minimum_shift_boundary()
    {
        foreach (
            var (period, atBoundaryTime, belowBoundaryTime) in new[]
            {
                (1, 2_147_483_650m, 2_147_483_651m),
                (3, 6_442_450_946m, 6_442_450_949m),
            }
        )
        {
            var atBoundary = () =>
                CausalStartPropsCalculator.AnalyzePeriodicCausalDiagram(
                    NegativeShiftBoundaryDiagram(atBoundaryTime, period)
                );
            atBoundary.Should().Throw<InvalidOperationException>();

            var belowBoundary = () =>
                CausalStartPropsCalculator.AnalyzePeriodicCausalDiagram(
                    NegativeShiftBoundaryDiagram(belowBoundaryTime, period)
                );
            belowBoundary.Should().Throw<OverflowException>();
        }
    }

    [Test]
    public void Periodic_analysis_falls_back_when_adjusted_integral_time_exceeds_int64()
    {
        var time = (decimal)long.MaxValue - 2m;
        var period = int.MaxValue;
        var diagram = SingleThrowPeriodicDiagram(time, period, period - 2);

        var result = CausalStartPropsCalculator.AnalyzePeriodicCausalDiagram(diagram);

        result
            .StartProps.Should()
            .BeEquivalentTo(new Dictionary<string, StartProps> { ["A"] = new(Left: 0, Right: 1) });
        result.FullPeriodMultiplier.Should().Be(1);
        result.SeedingCompletionTime.Should().Be(time);
    }

    [Test]
    public void Periodic_analysis_keeps_duplicate_successor_detection_for_large_candidate_groups()
    {
        var diagram = RepeatedCandidateDiagram();

        var analyze = () => CausalStartPropsCalculator.AnalyzePeriodicCausalDiagram(diagram);

        analyze
            .Should()
            .Throw<InvalidOperationException>()
            .WithMessage("Landing from * has more than one next throw on its target hand.");
    }

    [Test]
    public void Periodic_analysis_keeps_decimal_search_for_unsorted_out_of_period_candidates()
    {
        var diagram = RepeatedCandidateDiagram([
            3.875m,
            1.625m,
            3.375m,
            1.125m,
            0.875m,
            0.625m,
            0.375m,
            0.125m,
            0m,
        ]);

        var result = CausalStartPropsCalculator.AnalyzePeriodicCausalDiagram(diagram);

        result
            .StartProps.Should()
            .BeEquivalentTo(new Dictionary<string, StartProps> { ["A"] = new(Left: 0, Right: 9) });
        result.FullPeriodMultiplier.Should().Be(1);
    }

    private static DiagramSet RepeatedCandidateDiagram(IEnumerable<decimal> times)
    {
        var person = new Person("A");
        var hand = new Hand("R", person);
        var throws = times.Select(time => new DiagramThrow(hand, time)).ToImmutableList();
        var arrows = throws
            .Select(node => new CausalArrow(node, node, Step: 0, person, OrbitIndex: 0))
            .ToImmutableList();
        return new DiagramSet(
            Hands: ImmutableList.Create(hand),
            Jugglers: ImmutableList.Create(person),
            Throws: throws,
            CausalArrows: arrows,
            LadderArrows: ImmutableList<CausalArrow>.Empty,
            TimeStretchFactor: 1,
            StepCount: 2,
            LimbPermutation: ImmutableList<int>.Empty,
            StartProps: ImmutableDictionary<string, StartProps>.Empty
        );
    }

    private static DiagramSet RepeatedCandidateDiagram()
    {
        var person = new Person("A");
        var hand = new Hand("R", person);
        var node = new DiagramThrow(hand, 0m);
        var repeatedThrows = Enumerable.Repeat(node, 9).ToImmutableList();
        var arrow = new CausalArrow(node, node, Step: 0, person, OrbitIndex: 0);
        return new DiagramSet(
            Hands: ImmutableList.Create(hand),
            Jugglers: ImmutableList.Create(person),
            Throws: repeatedThrows,
            CausalArrows: ImmutableList.Create(arrow),
            LadderArrows: ImmutableList<CausalArrow>.Empty,
            TimeStretchFactor: 1,
            StepCount: 2,
            LimbPermutation: ImmutableList<int>.Empty,
            StartProps: ImmutableDictionary<string, StartProps>.Empty
        );
    }

    private static DiagramSet NegativeShiftBoundaryDiagram(decimal candidateTime, int period)
    {
        var person = new Person("A");
        var left = new Hand("L", person);
        var right = new Hand("R", person);
        var leftThrow = new DiagramThrow(left, 0m);
        var rightThrow = new DiagramThrow(right, 0m);
        var laterRightThrow = new DiagramThrow(right, candidateTime);
        var arrows = ImmutableList.Create(
            new CausalArrow(leftThrow, rightThrow, Step: 0, person, OrbitIndex: 0),
            new CausalArrow(rightThrow, leftThrow, Step: 0, person, OrbitIndex: 0),
            new CausalArrow(laterRightThrow, leftThrow, Step: 0, person, OrbitIndex: 0)
        );
        return new DiagramSet(
            Hands: ImmutableList.Create(left, right),
            Jugglers: ImmutableList.Create(person),
            Throws: ImmutableList.Create(leftThrow, rightThrow, laterRightThrow),
            CausalArrows: arrows,
            LadderArrows: ImmutableList<CausalArrow>.Empty,
            TimeStretchFactor: 1,
            StepCount: period,
            LimbPermutation: ImmutableList<int>.Empty,
            StartProps: ImmutableDictionary<string, StartProps>.Empty
        );
    }

    private static DiagramSet SingleThrowPeriodicDiagram(decimal time, int period = 2, int step = 0)
    {
        var person = new Person("A");
        var hand = new Hand("R", person);
        var node = new DiagramThrow(hand, time);
        var arrow = new CausalArrow(node, node, Step: step, person, OrbitIndex: 0);
        return new DiagramSet(
            Hands: ImmutableList.Create(hand),
            Jugglers: ImmutableList.Create(person),
            Throws: ImmutableList.Create(node),
            CausalArrows: ImmutableList.Create(arrow),
            LadderArrows: ImmutableList<CausalArrow>.Empty,
            TimeStretchFactor: 1,
            StepCount: period,
            LimbPermutation: ImmutableList<int>.Empty,
            StartProps: ImmutableDictionary<string, StartProps>.Empty
        );
    }

    private static ImmutableDictionary<string, StartProps> GraphCounts(
        int[] timeZones,
        IReadOnlyList<int>[] heights,
        IReadOnlyList<int>[] targets
    )
    {
        var diagram = PassingDiagramBuilder.Build(timeZones, heights, targets);
        return CausalStartPropsCalculator.Calculate(
            diagram.Throws,
            diagram.CausalArrows,
            diagram.Jugglers
        );
    }

    private static Dictionary<string, ClubHands> InventoryFor(
        int[] timeZones,
        IReadOnlyList<int>[] heights,
        IReadOnlyList<int>[] targets
    )
    {
        var period = heights[0].Count;
        var state = new PassingEditorState(string.Concat(Enumerable.Repeat('3', period)));
        state.SetPersonCount(timeZones.Length);
        for (var person = 0; person < timeZones.Length; person++)
        {
            while (state.People[person].TimeZone != timeZones[person])
                state.CycleTimeZone(person);
        }

        for (var person = 0; person < timeZones.Length; person++)
        {
            for (var beat = 0; beat < period; beat++)
                state.SetHeight(person, beat, heights[person][beat]);
        }

        for (var person = 0; person < timeZones.Length; person++)
        {
            for (var beat = 0; beat < period; beat++)
                state.SetTarget(person, beat, targets[person][beat]).Should().BeTrue();
        }

        return state
            .People.Select((person, index) => (person.Name, Clubs: state.StartingClubsFor(index)))
            .ToDictionary(entry => entry.Name, entry => entry.Clubs);
    }
}
