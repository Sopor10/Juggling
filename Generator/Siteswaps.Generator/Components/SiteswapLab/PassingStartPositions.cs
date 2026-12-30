extern alias JifDetails;

namespace Siteswaps.Generator.Components.SiteswapLab;

/// <summary>Scores passing rotations using the siteswap ground-state rethrow rule.</summary>
public static class PassingStartPositions
{
    private sealed record Slot(int Person, int Beat, int Time);

    /// <summary>Returns the first best rotation, or zero when the pattern cannot be scored.</summary>
    public static int BestRotation(
        IReadOnlyList<int> timeZones,
        IReadOnlyList<IReadOnlyList<int>> heights,
        IReadOnlyList<IReadOnlyList<int?>> targets)
    {
        var scores = RethrowsByRotation(timeZones, heights, targets);
        return scores.Length == 0 ? 0 : Enumerable.Range(0, scores.Length).MinBy(i => scores[i].Count);
    }

    /// <summary>Returns the throws that land during the start phase of the current rotation.</summary>
    public static IReadOnlySet<(int Person, int Beat)> Rethrows(
        IReadOnlyList<int> timeZones,
        IReadOnlyList<IReadOnlyList<int>> heights,
        IReadOnlyList<IReadOnlyList<int?>> targets) =>
        RethrowsByRotation(timeZones, heights, targets, allRotations: false).FirstOrDefault() ?? [];

    private static HashSet<(int Person, int Beat)>[] RethrowsByRotation(
        IReadOnlyList<int> timeZones,
        IReadOnlyList<IReadOnlyList<int>> heights,
        IReadOnlyList<IReadOnlyList<int?>> targets,
        bool allRotations = true)
    {
        if (timeZones.Count == 0 || heights.Count != timeZones.Count || targets.Count != timeZones.Count)
            return [];
        var period = heights[0].Count;
        if (period == 0 || heights.Any(row => row.Count != period)
            || targets.Any(row => row.Count != period) || heights.SelectMany(row => row).Any(h => h < 0))
            return [];

        var zones = timeZones.Distinct().Order().ToArray();
        var stretch = zones.Length;
        var phases = timeZones.Select(zone => Array.IndexOf(zones, zone)).ToArray();
        var slots = Enumerable.Range(0, timeZones.Count)
            .SelectMany(person => Enumerable.Range(0, period)
                .Select(beat => new Slot(person, beat, beat * stretch + phases[person])))
            .OrderBy(slot => slot.Time).ThenBy(slot => slot.Person).ToArray();
        var indices = slots.Select((slot, index) => (slot, index))
            .ToDictionary(item => (item.slot.Person, item.slot.Beat), item => item.index);
        var total = heights.SelectMany(row => row).Sum(h => (long)h);
        var duration = period * stretch;
        if (total % duration != 0)
            return [];
        var objects = total / duration;

        var scores = new HashSet<(int Person, int Beat)>[allRotations ? period : 1];
        for (var rotation = 0; rotation < scores.Length; rotation++)
        {
            var rethrows = new HashSet<(int Person, int Beat)>();
            foreach (var slot in slots)
            {
                var beat = (slot.Beat + rotation) % period;
                var height = heights[slot.Person][beat];
                var index = indices[(slot.Person, slot.Beat)];
                long landingIndex;
                if (height == 0)
                    landingIndex = index;
                else
                {
                    if (targets[slot.Person][beat] is not int target || target < 0 || target >= timeZones.Count)
                        return [];
                    var landingTime = (long)slot.Time + height;
                    if (landingTime % stretch != phases[target])
                        return [];
                    var cycle = landingTime / duration;
                    var landingBeat = (int)(landingTime % duration) / stretch;
                    landingIndex = cycle * slots.Length + indices[(target, landingBeat)];
                }
                if (JifDetails::Siteswap.Details.Siteswap.IsRethrowAt(index, landingIndex - index, objects))
                    rethrows.Add((slot.Person, slot.Beat));
            }
            scores[rotation] = rethrows;
        }
        return scores;
    }
}
