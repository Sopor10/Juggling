using FluentAssertions;
using FsCheck;
using Microsoft.FSharp.Core;
using Siteswap.Details;
using Siteswap.Details.CausalDiagram;
using Siteswap.Details.Jif;
using Siteswaps.Components.CausalDiagram;
using Siteswaps.Components.Details;
using SiteswapPattern = global::Siteswap.Details.Siteswap;

namespace Siteswaps.Test.CausalDiagram;

public sealed class CausalDiagramEditorJifAdapterTests
{
    [Test]
    public void LocalOnesWithDifferentBeatCountsAndOffsets_MapToValidPassistJif()
    {
        CheckProperty(CausalPatternSeed.Arbitrary, sample =>
        {
            var random = new Random(sample.Value);
            var beatCounts = Enumerable
                .Range(0, random.Next(1, 6))
                .Select(_ => random.Next(1, 7))
                .ToArray();
            var offsets = beatCounts.Select(_ => random.Next(100)).ToArray();
            var cycle = beatCounts.Aggregate(100, (a, b) => a / GreatestCommonDivisor(a, b) * b);
            var state = new CausalDiagramEditorState
            {
                CycleLength = cycle,
                ActiveJugglerId = "P1",
            };
            for (var person = 0; person < beatCounts.Length; person++)
            {
                var id = $"P{person + 1}";
                state.Jugglers.Add(new EditorJuggler(id, $"Jongleur {person + 1}"));
                var count = beatCounts[person];
                var beatDuration = cycle / count;
                var phase = offsets[person] * beatDuration / 100;
                for (var beat = 0; beat < count; beat++)
                {
                    var nodeId = $"{id}-{beat}";
                    state.Throws.Add(
                        new EditorThrow(
                            nodeId,
                            id,
                            beat % 2 == 0 ? "R" : "L",
                            phase + beat * beatDuration
                        )
                    );
                    state.CausalEdges.Add(
                        new EditorCausalEdge(
                            $"e-{nodeId}",
                            nodeId,
                            $"{id}-{(beat + count - 1) % count}",
                            beat == 0 ? -1 : 0
                        )
                    );
                }
            }

            var context =
                $"seed {sample.Value}, beats [{string.Join(",", beatCounts)}], offsets [{string.Join(",", offsets)}]/100";
            var globalBeat = state.GetGlobalBeatDuration();
            foreach (var node in state.Throws)
            {
                var localBeat =
                    state.CycleLength
                    / state.Throws.Count(item => item.JugglerId == node.JugglerId);
                (state.HeightOf(node.Id) * globalBeat).Should().Be(localBeat, context);
            }
            CausalDiagramEditorJifAdapter
                .TryMap(state, out var mapped, out var error)
                .Should()
                .BeTrue("{0}: {1}", context, error);
            mapped.Should().NotBeNull(context);
            mapped!.Valid.Should().BeTrue(context);
            mapped.Repetition!.Period.Should().BePositive(context);
            mapped.Props.Should().HaveCount(beatCounts.Length, context);
            mapped.Throws.Should().NotBeNullOrEmpty(context);
            mapped
                .Throws!.Should()
                .OnlyContain(
                    item =>
                        item.Time >= 0
                        && item.Time < mapped.Repetition.Period
                        && item.Duration > 0
                        && item.From >= 0
                        && item.From < mapped.Limbs!.Count
                        && item.To >= 0
                        && item.To < mapped.Limbs.Count
                        && item.Prop >= 0
                        && item.Prop < mapped.Props!.Count,
                    context
                );
            return true;
        });
    }

    private static int GreatestCommonDivisor(int a, int b) =>
        b == 0 ? a : GreatestCommonDivisor(b, a % b);

    [Test]
    public void DefaultJugglers_UseLocalOnesAndExpandTheHandPeriodForAnimation()
    {
        var state = CausalDiagramEditorPresets
            .All.Single(preset => preset.Id == "jugglers-2")
            .Create();

        foreach (var node in state.Throws)
        {
            state
                .HeightOf(node.Id)
                .Should()
                .Be(
                    1m
                        / state.GetGlobalBeatDuration()
                        * (
                            state.CycleLength
                            / state.Throws.Count(item => item.JugglerId == node.JugglerId)
                        )
                );
            var edge = state.CausalEdges.Single(item => item.FromThrowId == node.Id);
            state
                .Throws.Single(item => item.Id == edge.ToThrowId)
                .JugglerId.Should()
                .Be(node.JugglerId);
        }

        CausalDiagramEditorJifAdapter
            .TryCreateDiagramSet(state, out var diagram, out var error)
            .Should()
            .BeTrue(error);
        CausalDiagramEditorJifAdapter
            .TryMap(state, out var animation, out error)
            .Should()
            .BeTrue(error);
        animation!.Repetition!.Period.Should().BeGreaterThan(diagram!.StepCount);
        animation.Throws!.Count.Should().BeGreaterThan(state.Throws.Count);
    }

    [Test]
    public void ValidFactoryGeneratedPatternsIncludingThirdPhases_MapToPeriodicJif()
    {
        var testedThirdPhase = false;
        CheckProperty(CausalPatternSeed.Arbitrary, sample =>
        {
            var state = CreateFactoryGeneratedPattern(sample.Value);
            testedThirdPhase |= state.PresetId == "jugglers-3";
            if (
                !CausalDiagramEditorState.TryDecode(state.Encode(), out var decoded)
                || decoded is null
            )
                throw new InvalidOperationException($"Generated state is invalid: {sample}.");

            if (
                !CausalDiagramEditorJifAdapter.TryMap(decoded, out var mapped, out var error)
                || mapped is not { Valid: true, Throws.Count: > 0, Repetition.Period: > 0 }
            )
                throw new InvalidOperationException($"{sample}: {error}");
            var table = CausalDiagramEditorTableAdapter.Map(decoded);
            if (
                table.Rows.Select(row => row.JugglerId).Distinct().Count() != decoded.Jugglers.Count
                || table.Rows.Sum(row => row.Cells.Sum(cell => cell.Count))
                    != decoded.Throws.Count * decoded.Repetitions
            )
                throw new InvalidOperationException(
                    $"{sample}: the editor table lost juggler rows or repeated throws."
                );
            for (var jugglerIndex = 0; jugglerIndex < decoded.Jugglers.Count; jugglerIndex++)
            {
                var juggler = decoded.Jugglers[jugglerIndex];
                var actualTimes = table
                    .Rows.Where(row => row.JugglerId == juggler.Id)
                    .SelectMany(row =>
                        row.Cells.SelectMany(
                            (chips, timeIndex) => chips.Select(_ => table.Times[timeIndex])
                        )
                    )
                    .Order()
                    .ToList();
                var expectedTimes = Enumerable
                    .Range(0, decoded.Repetitions)
                    .SelectMany(cycle =>
                        decoded
                            .Throws.Where(item => item.JugglerId == juggler.Id)
                            .Select(item => item.StartTime + cycle * decoded.CycleLength)
                    )
                    .Order()
                    .ToList();
                if (!actualTimes.SequenceEqual(expectedTimes))
                    throw new InvalidOperationException(
                        $"{sample}: the table changed the timing for {juggler.Name}."
                    );
            }
            return true;
        });
        testedThirdPhase.Should().BeTrue();
    }

    [Test]
    public void EditorTable_PreservesAsynchronousOffsetsAndAllVisibleRepetitions()
    {
        var state = CausalDiagramEditorPresets
            .All.Single(preset => preset.Id == "jugglers-2")
            .Create();
        var table = CausalDiagramEditorTableAdapter.Map(state);

        table.Times.Should().Contain(0.5m);
        table.Times.Should().Contain(state.CycleLength);
        table.Rows.Should().HaveCount(2);
        table
            .Rows.SelectMany(row => row.Cells)
            .Sum(cell => cell.Count)
            .Should()
            .Be(state.Throws.Count * state.Repetitions);
        table.Rows[0].Cells.Any(cell => cell.Count == 0).Should().BeTrue();
        table.Rows[1].Cells.Any(cell => cell.Count == 0).Should().BeTrue();
    }

    [Test]
    public void EditorTable_PreservesSimultaneousEventsOnSeparateHandRows()
    {
        var state = new CausalDiagramEditorState
        {
            CycleLength = 4m,
            Repetitions = 1,
            Jugglers = [new EditorJuggler("A", "Anne"), new EditorJuggler("B", "Ben")],
            Throws =
            [
                new EditorThrow("A-R", "A", "R", 0m),
                new EditorThrow("A-L", "A", "L", 0m),
                new EditorThrow("B-R", "B", "R", 0m),
            ],
            CausalEdges =
            [
                new EditorCausalEdge("A-R-e", "A-R", "B-R"),
                new EditorCausalEdge("A-L-e", "A-L", "B-R"),
            ],
        };

        var table = CausalDiagramEditorTableAdapter.Map(state);
        var timeZero = Array.IndexOf(table.Times.ToArray(), 0m);
        var anneRows = table.Rows.Where(row => row.JugglerId == "A").ToArray();

        anneRows.Should().HaveCount(2);
        anneRows.Select(row => row.Hand).Should().BeEquivalentTo(new[] { "L", "R" });
        anneRows.Sum(row => row.Cells[timeZero].Count).Should().Be(2);
        anneRows.Single(row => row.Hand == "L").Cells[timeZero].Single().Hand.Should().Be("L");
        anneRows.Single(row => row.Hand == "R").Cells[timeZero].Single().Hand.Should().Be("R");
    }

    [Test]
    public void Polyrhythm23_MapsToPassistWithHandAssignmentsFromLandingTimes()
    {
        var state = CausalDiagramEditorState.CreateFeedingPattern(2, 3, "custom");

        CausalDiagramEditorJifAdapter
            .TryMap(state, out var mapped, out var error)
            .Should()
            .BeTrue(error);
        mapped.Should().NotBeNull();
        mapped!.Props.Should().HaveCount(2);
        mapped
            .Throws!.OrderBy(item => item.Time)
            .Take(5)
            .Select(item => item.From)
            .Should()
            .Equal(0, 1, 2, 3, 1);
        mapped
            .Throws!.OrderBy(item => item.Time)
            .Take(5)
            .Select(item => item.To)
            .Should()
            .Equal(3, 2, 1, 0, 2);
    }

    [Test]
    public void OtherCompletePolyrhythmFactoryPatterns_MapToPassist()
    {
        foreach (
            var state in new[]
            {
                CausalDiagramEditorState.CreateFeedingPattern(3, 3, "feeding-3-3"),
                CausalDiagramEditorState.CreateFeedingPattern(5, 3, "feeding-5-3"),
            }
        )
            CausalDiagramEditorJifAdapter
                .TryMap(state, out _, out var error)
                .Should()
                .BeTrue(error);
    }

    [Test]
    public void TemporaryMultipleIncomingArrowsKeepTheDiagramEditableButPauseAnimation()
    {
        var state = CausalDiagramEditorState.CreateSiteswapPattern("531");
        var edgeIndex = state.CausalEdges.FindIndex(edge => edge.FromThrowId == "A4");
        state.CausalEdges[edgeIndex] = state.CausalEdges[edgeIndex] with
        {
            ToThrowId = "A3",
            CycleOffset = 0,
        };

        CausalDiagramEditorState.TryDecode(state.Encode(), out _).Should().BeTrue();
        CausalDiagramEditorJifAdapter.TryMap(state, out _, out var error).Should().BeFalse();
        error.Should().Contain("mehrere eingehende Pfeile");
    }

    [Test]
    public void JugglerWithoutThrowsPausesAnimationWithoutThrowing()
    {
        var state = CausalDiagramEditorState.CreateFeedingPattern(2, 3, "custom");
        state.Jugglers.Add(new EditorJuggler("J3", "Jongleur 3"));

        CausalDiagramEditorJifAdapter.TryMap(state, out _, out var error).Should().BeFalse();
        error.Should().Contain("mindestens einen Wurf");
    }

    [Test]
    public void Siteswap3_ManualHandAssignmentIsAuthoritativeInGenericMapping()
    {
        var state = CausalDiagramEditorState.CreateSiteswapPattern("3");
        state.Throws[0] = state.Throws[0] with { Hand = "L" };

        CausalDiagramEditorJifAdapter
            .TryMap(state, out var mapped, out var error)
            .Should()
            .BeTrue(error);
        mapped.Should().NotBeNull();
        mapped!.Throws!.OrderBy(item => item.Time).First().From.Should().Be(0);
    }

    [Test]
    public void DiagramHandSequenceDrivesPassistLimbAssignments()
    {
        var state = new CausalDiagramEditorState
        {
            PresetId = "custom",
            ActiveJugglerId = "P1",
            CycleLength = 4m,
            Jugglers = [new("P1", "A"), new("P2", "B")],
            Throws =
            [
                new("P1-1", "P1", "R", 0m),
                new("P1-2", "P1", "L", 1m),
                new("P1-3", "P1", "R", 2m),
                new("P1-4", "P1", "L", 3m),
                new("P2-1", "P2", "R", 0.5m),
                new("P2-2", "P2", "R", 1.5m),
                new("P2-3", "P2", "L", 2.5m),
                new("P2-4", "P2", "L", 3.5m),
            ],
            CausalEdges =
            [
                new("e1", "P1-1", "P2-1"),
                new("e2", "P1-2", "P2-2"),
                new("e3", "P1-3", "P2-3"),
                new("e4", "P1-4", "P2-4"),
                new("e5", "P2-1", "P1-2"),
                new("e6", "P2-2", "P1-3"),
                new("e7", "P2-3", "P1-4"),
                new("e8", "P2-4", "P1-1", 1),
            ],
        };

        var chronological = state.Throws.OrderBy(node => node.StartTime).ToArray();
        chronological
            .Select(node => state.HeightOf(node.Id))
            .Should()
            .OnlyContain(height => height == 5m);
        CausalDiagramEditorJifAdapter
            .TryMap(state, out var mapped, out var error)
            .Should()
            .BeTrue(error);
        mapped!
            .Throws!.OrderBy(item => item.Time)
            .Take(8)
            .Select(item => item.From)
            .Should()
            .Equal(0, 1, 2, 1, 0, 3, 2, 3);
        mapped
            .Throws!.OrderBy(item => item.Time)
            .Take(8)
            .Select(item => item.To)
            .Should()
            .Equal(3, 2, 3, 0, 1, 2, 1, 0);
    }

    [Test]
    public void Siteswap531_MapsToJifUsingTheSameDiagramSetPath()
    {
        var state = CausalDiagramEditorState.CreateSiteswap531();

        CausalDiagramEditorJifAdapter
            .TryCreateDiagramSet(state, out var diagram, out var error)
            .Should()
            .BeTrue(error);
        diagram.Should().NotBeNull();
        diagram!.CausalArrows.Should().HaveCount(6);
        diagram
            .StepCount.Should()
            .Be(SiteswapDiagramBuilder.ComputeSteps(new SiteswapPattern(5, 3, 1), 2));

        CausalDiagramEditorJifAdapter
            .TryMap(state, out var mapped, out error)
            .Should()
            .BeTrue(error);
        mapped.Should().NotBeNull();
        var expectedDiagram = SiteswapDiagramBuilder.Build(new SiteswapPattern(5, 3, 1), 1);
        var expected = JifMapper.Map(
            expectedDiagram,
            propType: "club",
            patternType: "passingSiteswap"
        );
        mapped!.Should().BeEquivalentTo(expected);
    }

    [Test]
    public void Siteswap3_UsesAlternatingLandingLimbsAndThreeClubOrbit()
    {
        var state = CausalDiagramEditorState.CreateSiteswapPattern("3");
        CausalDiagramEditorJifAdapter
            .TryCreateDiagramSet(state, out var diagram, out var error)
            .Should()
            .BeTrue(error);
        diagram.Should().NotBeNull();
        diagram!.StepCount.Should().Be(6);
        diagram.Throws.Should().HaveCount(6);
        diagram.Throws.Select(item => item.ToLimb).Should().ContainInOrder(1, 0, 1, 0, 1, 0);
        diagram
            .Throws.Select(item => item.Hand.Name)
            .Should()
            .ContainInOrder("R", "L", "R", "L", "R", "L");

        CausalDiagramEditorJifAdapter
            .TryMap(state, out var mapped, out error)
            .Should()
            .BeTrue(error);
        mapped.Should().NotBeNull();
        var expectedDiagram = SiteswapDiagramBuilder.Build(new SiteswapPattern(3), 1);
        var expected = JifMapper.Map(
            expectedDiagram,
            propType: "club",
            patternType: "passingSiteswap"
        );
        mapped!.Props.Should().HaveCount(3);
        mapped.Repetition!.Period.Should().Be(expected.Repetition!.Period);
        mapped.Repetition.PropPermutation.Should().Equal(expected.Repetition!.PropPermutation!);
        mapped.Repetition.LimbPermutation.Should().Equal(expected.Repetition.LimbPermutation!);
        mapped.Throws.Should().BeEquivalentTo(expected.Throws);
        mapped.Throws.Select(item => item.From).Should().Contain(0).And.Contain(1);
        mapped.Throws.Select(item => item.To).Should().Contain(0).And.Contain(1);
    }

    [Test]
    public void Siteswap756_UsesHandExactPeriodAndClosesCombinedLimbAndPropOrbit()
    {
        var state = CausalDiagramEditorState.CreateSiteswapPattern("756");
        var siteswap = new SiteswapPattern(7, 5, 6);
        var diagram = SiteswapDiagramBuilder.Build(siteswap, numberOfJugglers: 1);
        diagram.StepCount.Should().Be(12);
        diagram.Throws.Should().HaveCount(12);
        diagram
            .Throws.Take(6)
            .Select(item => item.Hand.Name)
            .Should()
            .Equal("R", "L", "R", "L", "R", "L");
        diagram
            .Throws.Skip(6)
            .Select(item => item.Hand.Name)
            .Should()
            .Equal("R", "L", "R", "L", "R", "L");
        diagram
            .Throws.Take(6)
            .Select(item => diagram.HeightOf(item))
            .Should()
            .Equal(diagram.Throws.Skip(6).Select(item => diagram.HeightOf(item)));
        diagram
            .Throws.Take(6)
            .Select(item => item.ToLimb)
            .Should()
            .Equal(diagram.Throws.Skip(6).Select(item => item.ToLimb));

        CausalDiagramEditorJifAdapter
            .TryMap(state, out var mapped, out var error)
            .Should()
            .BeTrue(error);
        mapped.Should().NotBeNull();
        mapped!.Repetition.Should().NotBeNull();
        var expected = JifMapper.Map(diagram, propType: "club", patternType: "passingSiteswap");
        mapped.Repetition!.Period.Should().Be(expected.Repetition!.Period);
        mapped.Repetition.Period.Should().BeGreaterThanOrEqualTo(diagram.StepCount);
        (mapped.Repetition.Period % 6).Should().Be(0);
        mapped.Repetition.LimbPermutation.Should().Equal(expected.Repetition.LimbPermutation!);
        mapped.Repetition.PropPermutation.Should().Equal(expected.Repetition.PropPermutation!);
        mapped.Repetition.LimbPermutation.Should().HaveCount(2);
        mapped.Repetition.PropPermutation.Should().HaveCount(mapped.Props!.Count);
        mapped.Throws.Should().NotBeEmpty();
    }

    [Test]
    public void IncompleteGraph_ReturnsUnavailableReasonWithoutThrowing()
    {
        var state = CausalDiagramEditorState.CreateEmpty();
        CausalDiagramEditorJifAdapter
            .TryMap(state, out var mapped, out var error)
            .Should()
            .BeFalse();
        mapped.Should().BeNull();
        error.Should().NotBeNullOrWhiteSpace();
    }

    private static CausalDiagramEditorState CreateFactoryGeneratedPattern(int seed)
    {
        var random = new Random(seed);
        CausalDiagramEditorState state;
        var variant = random.Next(4);
        if (variant == 0)
            return CausalDiagramEditorPresets
                .All.Single(preset => preset.Id == "jugglers-3")
                .Create();
        if (variant == 1)
        {
            var validSiteswaps = new[] { "3", "4", "5", "531", "441", "423", "97531", "756" };
            state = CausalDiagramEditorState.CreateSiteswapPattern(
                validSiteswaps[random.Next(validSiteswaps.Length)]
            );
        }
        else if (variant == 2)
        {
            state = CausalDiagramEditorState.CreateFeedingPattern(
                random.Next(2, 9),
                random.Next(2, 9),
                "custom"
            );
        }
        else
        {
            var jugglerCount = random.Next(2, 6);
            var beatsPerJuggler = random.Next(2, 9);
            state = new CausalDiagramEditorState
            {
                PresetId = "custom",
                ActiveJugglerId = "P1",
                CycleLength = beatsPerJuggler,
                Repetitions = 2,
                Jugglers = Enumerable
                    .Range(0, jugglerCount)
                    .Select(index => new EditorJuggler(
                        $"P{index + 1}",
                        ((char)('A' + index)).ToString()
                    ))
                    .ToList(),
            };
            foreach (var juggler in state.Jugglers)
                for (var beat = 0; beat < beatsPerJuggler; beat++)
                {
                    var id = $"{juggler.Id}-{beat + 1}";
                    state.Throws.Add(
                        new EditorThrow(id, juggler.Id, beat % 2 == 0 ? "R" : "L", beat)
                    );
                    state.CausalEdges.Add(new EditorCausalEdge($"self-{id}", id, id, 1));
                }
        }
        return state;
    }

    private static void CheckProperty<T>(Arbitrary<T> arbitrary, Func<T, bool> property)
    {
        var fsCheckProperty = FsCheck.FSharp.Prop.ForAll(
            arbitrary,
            FuncConvert.ToFSharpFunc(new Converter<T, bool>(property))
        );
        Check.One(Config.QuickThrowOnFailure, fsCheckProperty);
    }

    private sealed record CausalPatternSeed(int Value)
    {
        public override string ToString() => $"causal pattern seed {Value}";

        public static Arbitrary<CausalPatternSeed> Arbitrary { get; } =
            new DelegateArbitrary<CausalPatternSeed>(
                FsCheck.Fluent.Gen.Select(
                    FsCheck.Fluent.Gen.Choose(0, int.MaxValue),
                    value => new CausalPatternSeed(value)
                )
            );
    }

    private sealed class DelegateArbitrary<T>(Gen<T> generator) : Arbitrary<T>
    {
        public override Gen<T> Generator => generator;

        public override IEnumerable<T> Shrinker(T value) => [];
    }
}
