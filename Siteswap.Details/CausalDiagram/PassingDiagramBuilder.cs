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
        PassingHandSchedule HandSchedule,
        bool UseGlobalHandOrder
    );

    public static DiagramSet Build(
        IReadOnlyList<int> timeZones,
        IReadOnlyList<IReadOnlyList<int>> heights,
        IReadOnlyList<IReadOnlyList<int>> targets,
        IReadOnlyList<int>? handOrder = null,
        IReadOnlySet<int>? disabledHands = null,
        bool useGlobalHandOrder = false
    )
    {
        ArgumentNullException.ThrowIfNull(timeZones);
        ArgumentNullException.ThrowIfNull(heights);
        ArgumentNullException.ThrowIfNull(targets);
        var period = ValidateDimensions(timeZones, heights, targets);
        ValidateValues(timeZones, heights, targets);

        var distinctZones = timeZones.Distinct().Order().ToArray();
        var timeStretch = Math.Max(1, distinctZones.Length);
        var normalizedTimeZones = NormalizeTimeZones(timeZones, distinctZones);
        var jugglers = CreateJugglers(timeZones.Count);
        var order = handOrder
            ?? (
                useGlobalHandOrder
                    ? PassingHandSchedule.NormalOrder(timeZones)
                    : Enumerable.Range(0, jugglers.Count * 2).ToArray()
            );
        var disabled = disabledHands ?? new HashSet<int>();
        if (
            order.Count != jugglers.Count * 2
            || !order.Order().SequenceEqual(Enumerable.Range(0, jugglers.Count * 2))
            || disabled.Any(index => index < 0 || index >= order.Count)
            || Enumerable
                .Range(0, jugglers.Count)
                .Any(person => disabled.Contains(person * 2) && disabled.Contains(person * 2 + 1))
        )
            throw new ArgumentException(
                "Hand order must contain each hand once and leave at least one hand per juggler."
            );
        var schedule = new PassingHandSchedule(timeZones, order, disabled, useGlobalHandOrder);
        var diagramPatternPeriod = checked(
            period * (schedule.HandPeriod / GreatestCommonDivisor(period, schedule.HandPeriod))
        );
        var hands = order
            .Select(index => new Hand(index % 2 == 0 ? "R" : "L", jugglers[index / 2]))
            .ToImmutableList();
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
                schedule,
                useGlobalHandOrder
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
        var limbPermutation = Enumerable.Range(0, hands.Count).ToImmutableList();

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

    private static int GreatestCommonDivisor(int a, int b) =>
        b == 0 ? a : GreatestCommonDivisor(b, a % b);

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
                nodes.Add(CreateThrow(person, beat, height, context));
            }
        }

        return nodes;
    }

    private static (DiagramThrow Node, int Height) CreateThrow(
        int person,
        int beat,
        int height,
        ThrowBuildContext context
    )
    {
        var targets = context.Targets;
        var normalizedTimeZones = context.NormalizedTimeZones;
        var timeStretch = context.TimeStretch;
        var hands = context.Hands;
        var handOrder = context.HandOrder;
        var time = beat * timeStretch + normalizedTimeZones[person];
        var preferred = targets[person][beat % targets[person].Count];
        var targetPerson = context.UseGlobalHandOrder
            ? context.HandSchedule.LandingSlot(person, height, preferred)
            : preferred;
        if (
            (normalizedTimeZones[person] + height) % timeStretch
            != normalizedTimeZones[targetPerson]
        )
            throw new ArgumentException("The selected target cannot catch at the landing time.");
        var landingLocalBeat =
            beat
            + (normalizedTimeZones[person] + height - normalizedTimeZones[targetPerson])
                / timeStretch;
        var fromLimb = IndexOfHand(context.HandSchedule.HandAt(person, beat));
        var toLimb = IndexOfHand(context.HandSchedule.HandAt(targetPerson, landingLocalBeat));
        int IndexOfHand(int hand) => Array.IndexOf(handOrder.ToArray(), hand);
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
