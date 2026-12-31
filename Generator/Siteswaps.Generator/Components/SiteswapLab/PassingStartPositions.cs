extern alias JifDetails;

namespace Siteswaps.Generator.Components.SiteswapLab;

/// <summary>Scores passing rotations using each recipient’s local throw sequence.</summary>
public static class PassingStartPositions
{
    private sealed record Slot(int Person, int Beat, int Time);

    private sealed class ScoringContext
    {
        public required Slot[] Slots { get; init; }
        public required int[] Phases { get; init; }
        public required IReadOnlyList<IReadOnlyList<int>> Heights { get; init; }
        public required IReadOnlyList<IReadOnlyList<int?>> Targets { get; init; }
        public required int Stretch { get; init; }
        public required IReadOnlyList<int> TimeZones { get; init; }
        public IReadOnlyList<int>? HandOrder { get; init; }
        public IReadOnlySet<int>? DisabledHands { get; init; }
    }

    /// <summary>Returns the first best rotation, or zero when the pattern cannot be scored.</summary>
    public static int BestRotation(
        IReadOnlyList<int> timeZones,
        IReadOnlyList<IReadOnlyList<int>> heights,
        IReadOnlyList<IReadOnlyList<int?>> targets,
        IReadOnlyList<int>? handOrder = null,
        IReadOnlySet<int>? disabledHands = null
    )
    {
        var scores = RethrowsByRotation(timeZones, heights, targets, handOrder, disabledHands);
        if (scores.Length == 0)
            return 0;

        return Enumerable
            .Range(0, scores.Length)
            .OrderBy(i => scores[i].Count)
            .ThenByDescending(i => StartsWithPass(timeZones, heights, targets, i))
            .ThenBy(i => i)
            .First();
    }

    /// <summary>A pass by any juggler at the first active time counts as a pass start.</summary>
    private static bool StartsWithPass(
        IReadOnlyList<int> timeZones,
        IReadOnlyList<IReadOnlyList<int>> heights,
        IReadOnlyList<IReadOnlyList<int?>> targets,
        int rotation
    )
    {
        var period = heights[0].Count;
        var zones = timeZones.Distinct().Order().ToArray();
        var firstTime = int.MaxValue;
        var hasPass = false;
        for (var person = 0; person < timeZones.Count; person++)
        {
            for (var beat = 0; beat < period; beat++)
            {
                var sourceBeat = (beat + rotation) % period;
                if (heights[person][sourceBeat] == 0)
                    continue;
                var time = beat * zones.Length + Array.IndexOf(zones, timeZones[person]);
                var isPass = targets[person][sourceBeat] is int target && target != person;
                if (time < firstTime)
                {
                    firstTime = time;
                    hasPass = isPass;
                }
                else if (time == firstTime)
                    hasPass |= isPass;
            }
        }
        return hasPass;
    }

    /// <summary>Returns the throws that land during the start phase of the current rotation.</summary>
    public static IReadOnlySet<(int Person, int Beat)> Rethrows(
        IReadOnlyList<int> timeZones,
        IReadOnlyList<IReadOnlyList<int>> heights,
        IReadOnlyList<IReadOnlyList<int?>> targets,
        IReadOnlyList<int>? handOrder = null,
        IReadOnlySet<int>? disabledHands = null
    ) =>
        RethrowsByRotation(
                timeZones,
                heights,
                targets,
                handOrder,
                disabledHands,
                allRotations: false
            )
            .FirstOrDefault()
        ?? [];

    private static HashSet<(int Person, int Beat)>[] RethrowsByRotation(
        IReadOnlyList<int> timeZones,
        IReadOnlyList<IReadOnlyList<int>> heights,
        IReadOnlyList<IReadOnlyList<int?>> targets,
        IReadOnlyList<int>? handOrder,
        IReadOnlySet<int>? disabledHands,
        bool allRotations = true
    )
    {
        if (
            timeZones.Count == 0
            || heights.Count != timeZones.Count
            || targets.Count != timeZones.Count
        )
            return [];
        var period = heights[0].Count;
        if (
            period == 0
            || heights.Any(row => row.Count != period)
            || targets.Any(row => row.Count != period)
            || heights.SelectMany(row => row).Any(h => h < 0)
        )
            return [];

        var zones = timeZones.Distinct().Order().ToArray();
        var stretch = zones.Length;
        var phases = timeZones.Select(zone => Array.IndexOf(zones, zone)).ToArray();
        var slots = Enumerable
            .Range(0, timeZones.Count)
            .SelectMany(person =>
                Enumerable
                    .Range(0, period)
                    .Select(beat => new Slot(person, beat, beat * stretch + phases[person]))
            )
            .OrderBy(slot => slot.Time)
            .ThenBy(slot => slot.Person)
            .ToArray();
        var total = heights.SelectMany(row => row).Sum(h => (long)h);
        var duration = period * stretch;
        if (total % duration != 0)
            return [];

        var context = new ScoringContext
        {
            Slots = slots,
            Phases = phases,
            Heights = heights,
            Targets = targets,
            Stretch = stretch,
            TimeZones = timeZones,
            HandOrder = handOrder,
            DisabledHands = disabledHands,
        };
        var scores = new HashSet<(int Person, int Beat)>[allRotations ? period : 1];
        for (var rotation = 0; rotation < scores.Length; rotation++)
        {
            var score = ScoreRotation(context, rotation);
            if (score is null)
                return [];
            scores[rotation] = score;
        }
        return scores;
    }

    private static HashSet<(int Person, int Beat)>? ScoreRotation(
        ScoringContext context,
        int rotation
    )
    {
        var rethrows = new HashSet<(int Person, int Beat)>();
        var period = context.Heights[0].Count;
        var starts = StartingInventory(context, rotation);
        if (starts is null)
            return null;

        foreach (var slot in context.Slots)
        {
            var beat = (slot.Beat + rotation) % period;
            var height = context.Heights[slot.Person][beat];
            if (height == 0)
                continue;

            if (
                context.Targets[slot.Person][beat] is not int target
                || target < 0
                || target >= context.Phases.Length
            )
                return null;

            var landingTime = (long)slot.Time + height;
            if (landingTime % context.Stretch != context.Phases[target])
                return null;

            var start = starts[((char)('A' + target)).ToString()];
            var localLanding = landingTime / context.Stretch;
            if (localLanding < (long)start.Left + start.Right)
                rethrows.Add((slot.Person, slot.Beat));
        }
        return rethrows;
    }

    private static System.Collections.Immutable.ImmutableDictionary<
        string,
        JifDetails::Siteswap.Details.CausalDiagram.StartProps
    >? StartingInventory(ScoringContext context, int rotation)
    {
        var period = context.Heights[0].Count;
        var heights = context
            .Heights.Select(row =>
                (IReadOnlyList<int>)
                    Enumerable
                        .Range(0, period)
                        .Select(beat => row[(beat + rotation) % period])
                        .ToArray()
            )
            .ToArray();
        var targets = new IReadOnlyList<int>[context.Targets.Count];
        for (var person = 0; person < targets.Length; person++)
        {
            var row = new int[period];
            for (var beat = 0; beat < period; beat++)
            {
                var sourceBeat = (beat + rotation) % period;
                if (heights[person][beat] > 0 && context.Targets[person][sourceBeat] is not int)
                    return null;
                row[beat] = context.Targets[person][sourceBeat] ?? person;
            }
            targets[person] = row;
        }

        if (heights.All(row => row.All(height => height == 0)))
            return null;

        try
        {
            return JifDetails::Siteswap
                .Details.CausalDiagram.PassingDiagramBuilder.Build(
                    context.TimeZones,
                    heights,
                    targets,
                    context.HandOrder,
                    context.DisabledHands
                )
                .StartProps;
        }
        catch (Exception exception)
            when (exception is ArgumentException or InvalidOperationException)
        {
            return null;
        }
    }
}
