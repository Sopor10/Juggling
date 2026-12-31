using System.Collections.Immutable;

namespace Siteswap.Details.CausalDiagram;

/// <summary>
/// Calculates cold-start hand inventories from periodic paths through a causal diagram.
/// The older no-incoming-arrow methods remain available for comparison, but cannot account
/// for closed causal loops on their own.
/// </summary>
public static class CausalStartPropsCalculator
{
    private sealed record SuccessorSearch(
        NodeKey SourceKey,
        Hand LandingHand,
        decimal LandingTime,
        bool HasIntegralLandingTime,
        long IntegralLandingTime,
        decimal Period,
        long IntegralPeriod,
        (DiagramThrow Node, int Index, bool HasIntegralTime, long IntegralTime)[] Candidates
    );

    /// <summary>Counts periodic prop paths in the causal diagram and assigns each path to its first hand.</summary>
    public static ImmutableDictionary<string, StartProps> CalculateFromPeriodicCausalDiagram(
        DiagramSet diagram
    ) => AnalyzePeriodicCausalDiagram(diagram).StartProps;

    public static CausalStartPropsResult AnalyzePeriodicCausalDiagram(DiagramSet diagram)
    {
        ArgumentNullException.ThrowIfNull(diagram);
        if (diagram.StepCount <= 0)
            throw new ArgumentOutOfRangeException(
                nameof(diagram),
                "Diagram period must be positive."
            );

        var counts = diagram.Jugglers.ToDictionary(
            person => person.Name,
            _ => new StartProps(Left: 0, Right: 0),
            StringComparer.Ordinal
        );
        var (totalHeight, positiveThrows) = GetPositiveThrows(diagram);
        if (totalHeight % diagram.StepCount != 0)
            throw new InvalidOperationException(
                "A periodic causal diagram must have an integral prop count."
            );
        if (positiveThrows.Length == 0)
            return new CausalStartPropsResult(
                counts.ToImmutableDictionary(StringComparer.Ordinal),
                1,
                0
            );

        var period = (decimal)diagram.StepCount;
        var integralPeriod = (long)diagram.StepCount;
        var handCount = 2m * diagram.TimeStretchFactor;
        var outgoingArrows = diagram
            .CausalArrows.GroupBy(arrow => Key(arrow.From))
            .ToDictionary(group => group.Key, group => group.ToArray());
        var throwsByHand = positiveThrows
            .Select(
                (node, index) =>
                {
                    var hasIntegralTime = TryGetIntegralInt64(node.Time, out var integralTime);
                    return (
                        Node: node,
                        Index: index,
                        HasIntegralTime: hasIntegralTime,
                        IntegralTime: integralTime
                    );
                }
            )
            .GroupBy(item => HandKey(item.Node.Hand))
            .ToDictionary(group => group.Key, group => group.ToArray());

        var successor = new int[positiveThrows.Length];
        var periodShift = new int[positiveThrows.Length];
        for (var index = 0; index < positiveThrows.Length; index++)
        {
            var node = positiveThrows[index];
            var key = Key(node);
            var landingHand = GetLandingHand(node, outgoingArrows);
            var landingTime = GetLandingTime(node, handCount, outgoingArrows);
            if (!throwsByHand.TryGetValue(HandKey(landingHand), out var candidates))
                throw new InvalidOperationException(
                    $"No positive throw exists on landing hand {landingHand.Person.Name}/{landingHand.Name}."
                );

            var hasIntegralLandingTime = TryGetIntegralInt64(
                landingTime,
                out var integralLandingTime
            );
            var next = FindNextSuccessor(
                new SuccessorSearch(
                    key,
                    landingHand,
                    landingTime,
                    hasIntegralLandingTime,
                    integralLandingTime,
                    period,
                    integralPeriod,
                    candidates
                )
            );
            successor[index] = next.Index;
            periodShift[index] = next.Shift;
        }

        // Every physical landing feeds one throw and every throw consumes one landing, so the relation is a permutation.
        var indegrees = new int[positiveThrows.Length];
        foreach (var target in successor)
            indegrees[target]++;
        if (indegrees.Any(degree => degree != 1))
            throw new InvalidOperationException(
                "The periodic causal landing relation is not a permutation of positive throws."
            );

        var visited = new bool[positiveThrows.Length];
        var fullPeriodMultiplier = 1;
        var seedingCompletionTime = 0m;
        var lastInitialThrows = new Dictionary<string, decimal>(StringComparer.Ordinal);
        for (var start = 0; start < positiveThrows.Length; start++)
        {
            if (visited[start])
                continue;

            var cycle = new List<int>();
            var current = start;
            do
            {
                visited[current] = true;
                cycle.Add(current);
                current = successor[current];
            } while (current != start);

            var windings = cycle.Sum(index => periodShift[index]);
            if (windings <= 0)
                throw new InvalidOperationException(
                    "A periodic prop path must advance through time."
                );
            fullPeriodMultiplier = LeastCommonMultiple(fullPeriodMultiplier, windings);

            // A quotient cycle with W period shifts lifts to W prop paths; each starts at its first throw in its W-period window.
            for (var initialShift = 0; initialShift < windings; initialShift++)
            {
                var phase = initialShift;
                var first = cycle
                    .Select(index =>
                    {
                        var eventData = (
                            Index: index,
                            Shift: phase,
                            Time: positiveThrows[index].Time + phase * period
                        );
                        phase = (phase + periodShift[index]) % windings;
                        return eventData;
                    })
                    .MinBy(eventData => eventData.Time);
                seedingCompletionTime = Math.Max(seedingCompletionTime, first.Time);

                var hand = positiveThrows[first.Index].Hand;
                RecordInitialThrow(lastInitialThrows, hand.Person.Name, first.Time);
                var currentCount = counts[hand.Person.Name];
                counts[hand.Person.Name] =
                    hand.Name == "L"
                        ? currentCount with
                        {
                            Left = currentCount.Left + 1,
                        }
                        : currentCount with
                        {
                            Right = currentCount.Right + 1,
                        };
            }
        }

        var startProps = counts.ToImmutableDictionary(StringComparer.Ordinal);
        var propCount = startProps.Values.Sum(count => count.Left + count.Right);
        if (propCount != totalHeight / diagram.StepCount)
            throw new InvalidOperationException(
                $"Periodic causal paths account for {propCount} props, but throw heights require {totalHeight / diagram.StepCount}."
            );

        return CreateResult(
            startProps,
            fullPeriodMultiplier,
            seedingCompletionTime,
            lastInitialThrows
        );
    }

    private static CausalStartPropsResult CreateResult(
        ImmutableDictionary<string, StartProps> starts,
        int multiplier,
        decimal completion,
        Dictionary<string, decimal> times
    ) =>
        new(starts, multiplier, completion)
        {
            LastInitialThrowTimes = times.ToImmutableDictionary(StringComparer.Ordinal),
        };

    private static void RecordInitialThrow(
        Dictionary<string, decimal> times,
        string person,
        decimal time
    ) => times[person] = Math.Max(times.GetValueOrDefault(person), time);

    private static (int TotalHeight, DiagramThrow[] PositiveThrows) GetPositiveThrows(
        DiagramSet diagram
    )
    {
        var causalArrowsBySource = diagram
            .CausalArrows.GroupBy(arrow => arrow.From)
            .ToDictionary(group => group.Key, group => group.ToArray());
        var positiveThrowList = new List<DiagramThrow>(diagram.Throws.Count);
        var totalHeight = 0;
        foreach (var node in diagram.Throws)
        {
            var height = diagram.HeightOf(node, causalArrowsBySource);
            if (height is not int throwHeight)
                continue;

            totalHeight = checked(totalHeight + throwHeight);
            if (throwHeight > 0)
                positiveThrowList.Add(node);
        }

        return (totalHeight, positiveThrowList.ToArray());
    }

    private static (int Index, int Shift) FindNextSuccessor(SuccessorSearch search)
    {
        var nextIndex = -1;
        var nextShift = 0;
        var hasNext = false;
        var hasDuplicateNext = false;
        var usedIntegralPath =
            search.HasIntegralLandingTime
            && TryFindIntegralSuccessor(
                search.IntegralLandingTime,
                search.IntegralPeriod,
                search.Candidates,
                out nextIndex,
                out nextShift,
                out hasNext,
                out hasDuplicateNext
            );
        if (!usedIntegralPath)
        {
            nextIndex = -1;
            nextShift = 0;
            var nextTime = decimal.MaxValue;
            hasNext = false;
            hasDuplicateNext = false;
            foreach (var candidate in search.Candidates)
            {
                var shift = decimal.ToInt32(
                    decimal.Ceiling((search.LandingTime - candidate.Node.Time) / search.Period)
                );
                shift = Math.Max(0, shift);
                var time = candidate.Node.Time + shift * search.Period;
                if (!hasNext || time < nextTime)
                {
                    nextIndex = candidate.Index;
                    nextShift = shift;
                    nextTime = time;
                    hasNext = true;
                    hasDuplicateNext = false;
                }
                else if (time == nextTime)
                {
                    hasDuplicateNext = true;
                }
            }
        }
        if (!hasNext)
            throw new InvalidOperationException(
                $"No positive throw exists on landing hand {search.LandingHand.Person.Name}/{search.LandingHand.Name}."
            );
        if (hasDuplicateNext)
            throw new InvalidOperationException(
                $"Landing from {search.SourceKey} has more than one next throw on its target hand."
            );

        return (nextIndex, nextShift);
    }

    private static bool TryFindIntegralSuccessor(
        long landingTime,
        long integralPeriod,
        (DiagramThrow Node, int Index, bool HasIntegralTime, long IntegralTime)[] candidates,
        out int nextIndex,
        out int nextShift,
        out bool hasNext,
        out bool hasDuplicateNext
    )
    {
        nextIndex = -1;
        nextShift = 0;
        hasNext = false;
        hasDuplicateNext = false;
        long nextTime = long.MaxValue;

        foreach (var candidate in candidates)
        {
            if (
                !candidate.HasIntegralTime
                || !TryGetIntegralShift(
                    landingTime,
                    candidate.IntegralTime,
                    integralPeriod,
                    out var candidateShift
                )
            )
                return false;

            var shift = Math.Max(0, candidateShift);
            long time;
            try
            {
                time = checked(candidate.IntegralTime + checked((long)shift * integralPeriod));
            }
            catch (OverflowException)
            {
                return false;
            }

            if (!hasNext || time < nextTime)
            {
                nextIndex = candidate.Index;
                nextShift = shift;
                nextTime = time;
                hasNext = true;
                hasDuplicateNext = false;
            }
            else if (time == nextTime)
            {
                hasDuplicateNext = true;
            }
        }

        return true;
    }

    private static bool TryGetIntegralShift(
        long landing,
        long candidate,
        long integralPeriod,
        out int shift
    )
    {
        shift = 0;
        if (landing <= candidate)
        {
            try
            {
                var distance = checked(candidate - landing);
                if (distance == 0)
                    return true;

                var negativeShiftMagnitude = distance / integralPeriod;
                return negativeShiftMagnitude <= 2_147_483_648L;
            }
            catch (OverflowException)
            {
                return false;
            }
        }

        try
        {
            var difference = checked(landing - candidate);
            var integralShift = difference / integralPeriod;
            if (difference % integralPeriod != 0)
                integralShift = checked(integralShift + 1);
            shift = checked((int)integralShift);
            return true;
        }
        catch (OverflowException)
        {
            return false;
        }
    }

    private static bool TryGetIntegralInt64(decimal value, out long result)
    {
        try
        {
            result = decimal.ToInt64(value);
            return (decimal)result == value;
        }
        catch (OverflowException)
        {
            result = 0;
            return false;
        }
    }

    private static int LeastCommonMultiple(int left, int right) =>
        checked(left / GreatestCommonDivisor(left, right) * right);

    private static int GreatestCommonDivisor(int left, int right)
    {
        while (right != 0)
            (left, right) = (right, left % right);
        return Math.Abs(left);
    }

    private static Hand GetLandingHand(
        DiagramThrow node,
        IReadOnlyDictionary<NodeKey, DiagramArrow[]> outgoingArrows
    )
    {
        if (outgoingArrows.TryGetValue(Key(node), out var arrows) && arrows.Length == 1)
            return arrows[0].To.Hand;

        throw new InvalidOperationException($"Throw at {node.Time} has no causal target hand.");
    }

    private static decimal GetLandingTime(
        DiagramThrow node,
        decimal handCount,
        IReadOnlyDictionary<NodeKey, DiagramArrow[]> outgoingArrows
    ) =>
        outgoingArrows.TryGetValue(Key(node), out var arrows) && arrows.Length == 1
            ? arrows[0].To.Time + handCount
            : throw new InvalidOperationException($"Throw at {node.Time} has no causal target.");

    private static (string Person, string Hand) HandKey(Hand hand) => (hand.Person.Name, hand.Name);

    /// <summary>
    /// Completes the causal-root estimate with the remaining clubs, assigned in natural
    /// hand order: jugglers alphabetically from top to bottom, right hand before left.
    /// </summary>
    public static ImmutableDictionary<string, StartProps> CalculateWithNaturalRemainder(
        IReadOnlyList<DiagramThrow> throws,
        IReadOnlyList<DiagramArrow> causalArrows,
        IReadOnlyList<Person> jugglers,
        int totalProps
    )
    {
        ArgumentOutOfRangeException.ThrowIfNegative(totalProps);
        var counts = Calculate(throws, causalArrows, jugglers)
            .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);
        var remainder = totalProps - counts.Values.Sum(count => count.Left + count.Right);
        // Preserve overfull root estimates; there is no remainder to distribute.
        if (remainder <= 0)
            return counts.ToImmutableDictionary(StringComparer.Ordinal);

        var hands = jugglers
            .OrderBy(juggler => juggler.Name, StringComparer.Ordinal)
            .SelectMany(juggler =>
                new[] { (juggler.Name, IsRight: true), (juggler.Name, IsRight: false) }
            )
            .ToArray();
        for (var index = 0; index < remainder; index++)
        {
            var (juggler, isRight) = hands[index % hands.Length];
            var current = counts[juggler];
            counts[juggler] = isRight
                ? current with
                {
                    Right = current.Right + 1,
                }
                : current with
                {
                    Left = current.Left + 1,
                };
        }

        return counts.ToImmutableDictionary(StringComparer.Ordinal);
    }

    public static ImmutableDictionary<string, StartProps> Calculate(
        IReadOnlyList<DiagramThrow> throws,
        IReadOnlyList<DiagramArrow> causalArrows,
        IReadOnlyList<Person> jugglers
    )
    {
        ArgumentNullException.ThrowIfNull(throws);
        ArgumentNullException.ThrowIfNull(causalArrows);
        ArgumentNullException.ThrowIfNull(jugglers);

        var incoming = causalArrows
            .Select(arrow => new NodeKey(arrow.To.Time, arrow.ToJuggler.Name, arrow.To.Hand.Name))
            .ToHashSet();
        var outgoing = causalArrows.Select(arrow => Key(arrow.From)).ToHashSet();
        var counts = jugglers.ToDictionary(
            juggler => juggler.Name,
            _ => new StartProps(Left: 0, Right: 0),
            StringComparer.Ordinal
        );

        foreach (var node in throws)
        {
            if (!outgoing.Contains(Key(node)) || incoming.Contains(Key(node)))
                continue;

            var current = counts[node.Hand.Person.Name];
            counts[node.Hand.Person.Name] =
                node.Hand.Name == "L"
                    ? current with
                    {
                        Left = current.Left + 1,
                    }
                    : current with
                    {
                        Right = current.Right + 1,
                    };
        }

        return counts.ToImmutableDictionary(StringComparer.Ordinal);
    }

    private static NodeKey Key(DiagramThrow node) =>
        new(node.Time, node.Hand.Person.Name, node.Hand.Name);

    private readonly record struct NodeKey(decimal Time, string Juggler, string Hand);
}

public sealed record CausalStartPropsResult(
    ImmutableDictionary<string, StartProps> StartProps,
    int FullPeriodMultiplier,
    decimal SeedingCompletionTime
)
{
    /// <summary>Time of the last initial prop's first throw for each juggler.</summary>
    public ImmutableDictionary<string, decimal> LastInitialThrowTimes { get; init; } =
        ImmutableDictionary<string, decimal>.Empty;
}
