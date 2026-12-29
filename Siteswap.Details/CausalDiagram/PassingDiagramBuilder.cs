using System.Collections.Immutable;

namespace Siteswap.Details.CausalDiagram;

/// <summary>Builds the causal event model for a phased, person-to-person passing pattern.</summary>
public static class PassingDiagramBuilder
{
    private sealed record ThrowBuildContext(
        IReadOnlyList<int> TimeZones,
        IReadOnlyList<IReadOnlyList<int>> Heights,
        IReadOnlyList<IReadOnlyList<int>> Targets,
        IReadOnlyList<int> NormalizedTimeZones,
        int TimeStretch,
        int Period,
        int DiagramPatternPeriod,
        ImmutableList<Hand> Hands,
        IReadOnlyList<int> HandOrder,
        IReadOnlySet<int> DisabledHands
    );

    public static DiagramSet Build(
        IReadOnlyList<int> timeZones,
        IReadOnlyList<IReadOnlyList<int>> heights,
        IReadOnlyList<IReadOnlyList<int>> targets,
        IReadOnlyList<int>? handOrder = null,
        IReadOnlySet<int>? disabledHands = null
    )
    {
        ArgumentNullException.ThrowIfNull(timeZones);
        ArgumentNullException.ThrowIfNull(heights);
        ArgumentNullException.ThrowIfNull(targets);
        var period = ValidateDimensions(timeZones, heights, targets);
        ValidateValues(timeZones, heights, targets);

        var distinctZones = timeZones.Distinct().Order().ToArray();
        var timeStretch = Math.Max(1, distinctZones.Length);
        var diagramPatternPeriod = period % 2 == 0 ? period : period * 2;
        var normalizedTimeZones = NormalizeTimeZones(timeZones, distinctZones);
        var jugglers = CreateJugglers(timeZones.Count);
        var order = handOrder ?? Enumerable.Range(0, jugglers.Count * 2).ToArray();
        var disabled = disabledHands ?? new HashSet<int>();
        if (order.Count != jugglers.Count * 2 || !order.Order().SequenceEqual(Enumerable.Range(0, jugglers.Count * 2))
            || disabled.Any(index => index < 0 || index >= order.Count)
            || Enumerable.Range(0, jugglers.Count).Any(person => disabled.Contains(person * 2) && disabled.Contains(person * 2 + 1)))
            throw new ArgumentException("Hand order must contain each hand once and leave at least one hand per juggler.");
        var hands = order.Select(index => new Hand(index % 2 == 0 ? "R" : "L", jugglers[index / 2])).ToImmutableList();
        var throwEntries = CreateThrows(
            new ThrowBuildContext(
                timeZones,
                heights,
                targets,
                normalizedTimeZones,
                timeStretch,
                period,
                diagramPatternPeriod,
                hands,
                order,
                disabled
            )
        );
        if (throwEntries.Count == 0)
            throw new ArgumentException(
                "The pattern must contain at least one positive-height throw.",
                nameof(heights)
            );

        var (causalArrows, ladderArrows) = CreateArrows(throwEntries, hands, timeStretch);
        var nodes = throwEntries.Select(entry => entry.Node).ToList();
        var basePeriod = diagramPatternPeriod * timeStretch;
        var limbPermutation = Enumerable
            .Range(0, timeZones.Count * 2)
            .Select(limb => limb / 2 * 2 + (limb % 2 + diagramPatternPeriod % 2) % 2)
            .ToImmutableList();

        var diagram = new DiagramSet(
            Hands: hands,
            Jugglers: jugglers,
            Throws: nodes.OrderBy(node => node.Time).ToImmutableList(),
            CausalArrows: causalArrows,
            LadderArrows: ladderArrows,
            TimeStretchFactor: timeStretch,
            StepCount: basePeriod,
            LimbPermutation: limbPermutation,
            StartProps: ImmutableDictionary<string, StartProps>.Empty,
            JugglerBeatDurations: jugglers.ToImmutableDictionary(
                juggler => juggler.Name,
                _ => (decimal)timeStretch,
                StringComparer.Ordinal
            )
        );
        return diagram with
        {
            StartProps = CausalStartPropsCalculator.CalculateFromPeriodicCausalDiagram(diagram),
        };
    }

    private static int ValidateDimensions(
        IReadOnlyList<int> timeZones,
        IReadOnlyList<IReadOnlyList<int>> heights,
        IReadOnlyList<IReadOnlyList<int>> targets
    )
    {
        if (
            timeZones.Count == 0
            || heights.Count != timeZones.Count
            || targets.Count != timeZones.Count
        )
            throw new ArgumentException(
                "Time zones, heights, and targets must describe the same non-empty set of jugglers."
            );

        var period = heights[0].Count;
        if (
            period == 0
            || heights.Any(row => row.Count != period)
            || targets.Any(row => row.Count != period)
        )
            throw new ArgumentException(
                "Every juggler must have the same non-empty number of beats."
            );

        return period;
    }

    private static void ValidateValues(
        IReadOnlyList<int> timeZones,
        IReadOnlyList<IReadOnlyList<int>> heights,
        IReadOnlyList<IReadOnlyList<int>> targets
    )
    {
        if (timeZones.Any(zone => zone < 0))
            throw new ArgumentOutOfRangeException(
                nameof(timeZones),
                "Time zones cannot be negative."
            );
        if (targets.SelectMany(row => row).Any(target => target < 0 || target >= timeZones.Count))
            throw new ArgumentOutOfRangeException(
                nameof(targets),
                "Every throw must target a known juggler."
            );
        if (heights.SelectMany(row => row).Any(height => height < 0))
            throw new ArgumentOutOfRangeException(
                nameof(heights),
                "Throw heights cannot be negative."
            );
    }

    private static int[] NormalizeTimeZones(IReadOnlyList<int> timeZones, int[] distinctZones) =>
        timeZones.Select(zone => Array.IndexOf(distinctZones, zone)).ToArray();

    private static ImmutableList<Person> CreateJugglers(int count) =>
        Enumerable
            .Range(0, count)
            .Select(index => new Person(((char)('A' + index)).ToString()))
            .ToImmutableList();

    private static ImmutableList<Hand> CreateHands(ImmutableList<Person> jugglers) =>
        Enumerable
            .Range(0, jugglers.Count)
            .SelectMany(person =>
                new[] { new Hand("R", jugglers[person]), new Hand("L", jugglers[person]) }
            )
            .ToImmutableList();

    private static List<(DiagramThrow Node, int Height)> CreateThrows(ThrowBuildContext context)
    {
        var nodes = new List<(DiagramThrow Node, int Height)>();
        for (var person = 0; person < context.TimeZones.Count; person++)
        {
            for (var beat = 0; beat < context.DiagramPatternPeriod; beat++)
            {
                var height = context.Heights[person][beat % context.Period];
                if (height == 0)
                    continue;
                nodes.Add(
                    CreateThrow(
                        person,
                        beat,
                        height,
                        context.Targets,
                        context.NormalizedTimeZones,
                        context.TimeStretch,
                        context.Hands,
                        context.HandOrder,
                        context.DisabledHands
                    )
                );
            }
        }

        return nodes;
    }

    private static (DiagramThrow Node, int Height) CreateThrow(
        int person,
        int beat,
        int height,
        IReadOnlyList<IReadOnlyList<int>> targets,
        IReadOnlyList<int> normalizedTimeZones,
        int timeStretch,
        ImmutableList<Hand> hands,
        IReadOnlyList<int> handOrder,
        IReadOnlySet<int> disabledHands
    )
    {
        var targetPerson = targets[person][beat % targets[person].Count];
        var time = beat * timeStretch + normalizedTimeZones[person];
        var landingTimeZone = (normalizedTimeZones[person] + height) % timeStretch;
        if (landingTimeZone != normalizedTimeZones[targetPerson])
            throw new ArgumentException(
                $"Throw from juggler {person} at beat {beat} cannot land in the selected juggler's time zone.",
                nameof(targets)
            );

        var landingLocalBeat =
            beat
            + (normalizedTimeZones[person] + height - normalizedTimeZones[targetPerson])
                / timeStretch;
        int LimbAt(int owner, int localBeat)
        {
            var available = Enumerable.Range(0, handOrder.Count)
                .Where(index => handOrder[index] / 2 == owner && !disabledHands.Contains(handOrder[index]))
                .ToArray();
            return available[localBeat % available.Length];
        }
        var fromLimb = LimbAt(person, beat);
        var toLimb = LimbAt(targetPerson, landingLocalBeat);
        return (new DiagramThrow(hands[fromLimb], time, toLimb), height);
    }

    private static (
        ImmutableList<DiagramArrow> Causal,
        ImmutableList<DiagramArrow> Ladder
    ) CreateArrows(
        IEnumerable<(DiagramThrow Node, int Height)> nodes,
        ImmutableList<Hand> hands,
        int timeStretch
    )
    {
        var causalArrows = ImmutableList.CreateBuilder<DiagramArrow>();
        var ladderArrows = ImmutableList.CreateBuilder<DiagramArrow>();
        foreach (var (node, height) in nodes)
        {
            var toLimb = node.ToLimb
                ?? throw new InvalidOperationException(
                    "Every throw must identify its destination limb."
                );
            var toHand = hands[toLimb];
            var causalStep = height - 2 * timeStretch;
            causalArrows.Add(
                new DiagramArrow(
                    node,
                    new DiagramThrow(toHand, node.Time + causalStep),
                    causalStep,
                    toHand.Person,
                    OrbitIndex: -1
                )
            );
            ladderArrows.Add(
                new DiagramArrow(
                    node,
                    new DiagramThrow(toHand, node.Time + height),
                    height,
                    toHand.Person,
                    OrbitIndex: -1
                )
            );
        }

        return (causalArrows.ToImmutable(), ladderArrows.ToImmutable());
    }
}
