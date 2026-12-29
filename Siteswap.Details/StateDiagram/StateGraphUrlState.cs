using System.Globalization;
using System.Numerics;

namespace Siteswap.Details.StateDiagram;

/// <summary>Restores a graph walk from the values in a shared URL.</summary>
public static class StateGraphUrlState
{
    public static bool TryRestore(
        string? objects,
        string? max,
        string? start,
        string? throws,
        out StateGraphWalk walk
    )
    {
        walk = new StateGraphWalk(State.GroundState(3), 5);
        if (
            !TryNumber(objects, 3, out var balls)
            || !TryNumber(max, 5, out var height)
            || height is < 1 or > 12
            || balls < 1
            || balls > height
        )
            return false;

        var ground = State.GroundState(balls);
        if (
            !TryNumber(start, (int)ground.Value, out var initial)
            || initial < 0
            || initial >= 1 << height
            || BitOperations.PopCount((uint)initial) != balls
        )
            return false;

        var restored = new StateGraphWalk(new State((uint)initial), height);
        if (!TryApplyThrows(restored, throws, height))
            return false;

        walk = restored;
        return true;
    }

    private static bool TryApplyThrows(StateGraphWalk restored, string? throws, int height)
    {
        if (string.IsNullOrEmpty(throws))
            return true;

        if (throws.Length > StateGraphWalk.MaxLength * 3)
            return false;

        var values = throws.Split(',');
        if (values.Length > StateGraphWalk.MaxLength)
            return false;

        foreach (var text in values)
        {
            if (
                !int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var value)
                || value > height
                || !restored.CanExtend
                || !restored.TransitionsAt(restored.Steps.Count).Any(edge => edge.Data == value)
            )
                return false;
            restored.Select(restored.Steps.Count, value);
        }

        return true;
    }

    private static bool TryNumber(string? text, int fallback, out int value)
    {
        value = fallback;
        return text is null
            || int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value);
    }
}
