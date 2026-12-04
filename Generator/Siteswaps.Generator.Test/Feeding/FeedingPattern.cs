extern alias JifDetails;
using System.Runtime.CompilerServices;

using Siteswaps.Generator.Components;
using Siteswaps.Generator.Components.SiteswapLab;
using CausalStartPropsCalculator = JifDetails::Siteswap.Details.CausalDiagram.CausalStartPropsCalculator;
using CausalStartPropsResult = JifDetails::Siteswap.Details.CausalDiagram.CausalStartPropsResult;
using DiagramSet = JifDetails::Siteswap.Details.CausalDiagram.DiagramSet;
using DiagramThrow = JifDetails::Siteswap.Details.CausalDiagram.DiagramThrow;
using PassingDiagramBuilder = JifDetails::Siteswap.Details.CausalDiagram.PassingDiagramBuilder;

namespace Siteswaps.Generator.Test.Feeding;

internal sealed record FeedingPattern(
    int Seed,
    int PersonCount,
    int Period,
    PassingEditorState State,
    DiagramSet Diagram
)
{
    private static readonly ConditionalWeakTable<
        FeedingPattern,
        Lazy<CausalStartPropsResult>
    > CausalAnalyses = new();
    private static readonly ConditionalWeakTable<
        DiagramSet,
        IReadOnlyDictionary<DiagramThrow, int>
    > ThrowHeightIndexes = new();

    public CausalStartPropsResult CausalAnalysis =>
        CausalAnalyses
            .GetValue(this, pattern => new Lazy<CausalStartPropsResult>(() =>
                CausalStartPropsCalculator.AnalyzePeriodicCausalDiagram(pattern.Diagram)
            ))
            .Value;

    public IReadOnlyDictionary<DiagramThrow, int> ThrowHeights =>
        ThrowHeightIndexes.GetValue(Diagram, diagram =>
        {
            var heights = new Dictionary<DiagramThrow, int>(ReferenceEqualityComparer.Instance);
            foreach (var (throwNode, height) in diagram.GetThrowHeights())
                heights.Add(throwNode, height ?? 0);
            return heights;
        });

    public override string ToString() =>
        $"people={PersonCount}, period={Period}, zones=[{string.Join(',', State.People.Select(person => person.TimeZone))}], "
        + $"heights=[{string.Join(';', State.People.Select(person => string.Join(',', person.Cells.Select(cell => cell.Height))))}], "
        + $"targets=[{string.Join(';', State.People.Select(person => string.Join(',', person.Cells.Select(cell => cell.TargetPerson))))}]";

    public static FeedingPattern Create(int seed)
    {
        var random = new Random(seed);
        var personCount = random.Next(3, 6);
        var period = random.Next(2, 6);
        var zoneCount = random.Next(2, Math.Min(4, personCount) + 1);

        var zones = Enumerable.Range(0, personCount).Select(person => person % zoneCount).ToArray();
        Shuffle(zones, random);

        var targets = Enumerable.Range(0, personCount).Select(_ => new int[period]).ToArray();
        var heights = Enumerable.Range(0, personCount).Select(_ => new int[period]).ToArray();
        var allSlots = Enumerable.Range(0, personCount * period).ToArray();
        var activeSlots = Enumerable
            .Range(0, personCount)
            .Select(person => person * period + random.Next(period))
            .ToHashSet();
        var remainingSlots = allSlots.Where(slot => !activeSlots.Contains(slot)).ToArray();
        Shuffle(remainingSlots, random);
        var extraActiveCount = random.Next(remainingSlots.Length + 1);
        foreach (var slot in remainingSlots.Take(extraActiveCount))
            activeSlots.Add(slot);

        var sources = activeSlots.Order().ToArray();
        var destinations = sources.ToArray();
        Shuffle(destinations, random);

        for (var index = 0; index < sources.Length; index++)
        {
            var source = sources[index];
            var sourcePerson = source / period;
            var sourceBeat = source % period;
            var targetPerson = destinations[index] / period;
            var targetBeat = destinations[index] % period;
            targets[sourcePerson][sourceBeat] = targetPerson;

            // Choose the smallest non-negative height that lands on the permuted slot.
            var beatDelta = PositiveModulo(targetBeat - sourceBeat, period);
            var height = beatDelta * zoneCount + zones[targetPerson] - zones[sourcePerson];
            while (height < 1)
                height += zoneCount * period;
            heights[sourcePerson][sourceBeat] = height;
        }

        var state = new PassingEditorState(
            new string('3', period),
            maxThrowHeight: SettingsDto.MaxMaxHeight
        );
        state.SetPersonCount(personCount);
        for (var person = 0; person < personCount; person++)
        {
            var cycles =
                (zones[person] - state.People[person].TimeZone + personCount) % personCount;
            for (var cycle = 0; cycle < cycles; cycle++)
            {
                state.CycleTimeZone(person);
            }
        }
        for (var person = 0; person < personCount; person++)
        {
            for (var beat = 0; beat < period; beat++)
            {
                state.SetHeight(person, beat, heights[person][beat]);
                var targetPerson = heights[person][beat] == 0 ? person : targets[person][beat];
                if (!state.SetTarget(person, beat, targetPerson))
                {
                    var reason =
                        heights[person][beat] == 0
                            ? $"Empty slot {person}/{beat} should target itself."
                            : $"Generated landing for {person}/{beat} must be zone-compatible.";
                    throw new InvalidOperationException(reason);
                }
            }
        }

        var diagram = PassingDiagramBuilder.Build(
            zones,
            heights.Select(row => (IReadOnlyList<int>)row).ToArray(),
            targets.Select(row => (IReadOnlyList<int>)row).ToArray()
        );
        return new FeedingPattern(seed, personCount, period, state, diagram);
    }

    private static int PositiveModulo(int value, int modulo) => (value % modulo + modulo) % modulo;

    private static void Shuffle<T>(T[] values, Random random)
    {
        for (var i = values.Length - 1; i > 0; i--)
        {
            var other = random.Next(i + 1);
            (values[i], values[other]) = (values[other], values[i]);
        }
    }
}
