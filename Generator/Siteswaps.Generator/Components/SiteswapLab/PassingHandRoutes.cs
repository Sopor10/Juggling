namespace Siteswaps.Generator.Components.SiteswapLab;

public static class PassingHandRoutes
{
    /// <summary>Returns the hand ID (even right, odd left) used at a local beat.</summary>
    public static int? HandAt(
        int person,
        int beat,
        IReadOnlyList<int> order,
        IReadOnlySet<int> disabled
    )
    {
        if (beat < 0)
            return null;
        var hands = order.Where(hand => hand / 2 == person && !disabled.Contains(hand)).ToArray();
        return hands.Length == 0 ? null : hands[beat % hands.Length];
    }

    /// <summary>Returns Passist-style crossing or straight notation for a throw.</summary>
    public static string? Route(
        IReadOnlyList<int> timeZones,
        IReadOnlyList<int> order,
        IReadOnlySet<int> disabled,
        int person,
        int beat,
        int height,
        int? target
    )
    {
        if (
            height <= 0
            || target is not int destination
            || person < 0
            || person >= timeZones.Count
            || destination < 0
            || destination >= timeZones.Count
        )
            return null;
        var zones = timeZones.Distinct().Order().ToArray();
        var sourcePhase = Array.IndexOf(zones, timeZones[person]);
        var targetPhase = Array.IndexOf(zones, timeZones[destination]);
        var elapsed = sourcePhase + height - targetPhase;
        if (elapsed < 0 || elapsed % zones.Length != 0)
            return null;
        var from = HandAt(person, beat, order, disabled);
        var to = HandAt(destination, beat + elapsed / zones.Length, order, disabled);
        if (from is null || to is null)
            return null;
        var sameHand = from.Value % 2 == to.Value % 2;
        var crossing = person == destination ? !sameHand : sameHand;
        return crossing ? "x" : "||";
    }
}
