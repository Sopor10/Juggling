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
        public required int Duration { get; init; }
    }

    /// <summary>Returns the first best rotation, or zero when the pattern cannot be scored.</summary>
    public static int BestRotation(
        IReadOnlyList<int> timeZones,
        IReadOnlyList<IReadOnlyList<int>> heights,
        IReadOnlyList<IReadOnlyList<int?>> targets
    )
    {
        var scores = RethrowsByRotation(timeZones, heights, targets);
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
        IReadOnlyList<IReadOnlyList<int?>> targets
    ) =>
        RethrowsByRotation(timeZones, heights, targets, allRotations: false).FirstOrDefault() ?? [];

    private static HashSet<(int Person, int Beat)>[] RethrowsByRotation(
        IReadOnlyList<int> timeZones,
        IReadOnlyList<IReadOnlyList<int>> heights,
        IReadOnlyList<IReadOnlyList<int?>> targets,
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
            Duration = duration,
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
        var localObjects = context
            .Heights.Select(row => row.Sum(height => (long)height) / (decimal)context.Duration)
            .ToArray();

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

            // Compare the landing with the recipient's own first throws.
            var localLanding = landingTime / context.Stretch;
            if (localLanding < localObjects[target])
                rethrows.Add((target, (int)(localLanding % period)));
        }
        return rethrows;
    }
}
