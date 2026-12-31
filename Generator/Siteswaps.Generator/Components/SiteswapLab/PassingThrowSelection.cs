namespace Siteswaps.Generator.Components.SiteswapLab;

/// <summary>A height can be allowed independently for a self and for a pass.</summary>
public readonly record struct PassingThrowOption(bool IsPass, int Height);

internal sealed record PassingThrowRules(
    IReadOnlySet<PassingThrowOption> Options,
    bool AllowFeedeePasses
);

internal static class PassingThrowSelection
{
    public static IEnumerable<PassingThrowOption> Options(int maxHeight, int timeZones, bool isPass)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(timeZones, 1);
        for (var height = isPass ? 1 : 0; height <= maxHeight; height++)
            if (isPass || height % timeZones == 0)
                yield return new(isPass, height);
    }

    public static HashSet<PassingThrowOption> Defaults(int maxHeight, int timeZones)
    {
        if (timeZones == 1)
            return Options(maxHeight, timeZones, false)
                .Where(option => option.Height is >= 1 and <= 4)
                .Concat(
                    Options(maxHeight, timeZones, true).Where(option => option.Height is 3 or 4)
                )
                .ToHashSet();

        return Options(maxHeight, timeZones, false)
            .Concat(
                Options(maxHeight, timeZones, true).Where(option => option.Height % timeZones != 0)
            )
            .ToHashSet();
    }

    public static HashSet<PassingThrowOption> ChangeTimeZones(
        IReadOnlySet<PassingThrowOption> selected,
        int maxHeight,
        int previousZones,
        int zones
    )
    {
        var result = Defaults(maxHeight, zones);
        if (selected.SetEquals(Defaults(maxHeight, previousZones)))
            return result;
        var available = Options(maxHeight, previousZones, false)
            .Concat(Options(maxHeight, previousZones, true))
            .ToHashSet();
        foreach (var old in available)
        {
            var scaled = old.Height * zones;
            if (scaled % previousZones != 0)
                continue;
            var next = new PassingThrowOption(old.IsPass, scaled / previousZones);
            if (next.Height > maxHeight || (next.IsPass && next.Height == 0))
                continue;
            // Crossing the one-zone boundary applies the sync-pass default.
            if (
                old.IsPass
                && old.Height % previousZones == 0
                && (previousZones == 1) != (zones == 1)
            )
                continue;
            if (selected.Contains(old))
                result.Add(next);
            else
                result.Remove(next);
        }
        return result;
    }

    public static string GroupName(PassingThrowOption option, int timeZones)
    {
        var zones = Math.Max(1, timeZones);
        return Name(option.Height, zones, option.IsPass)
            ?? (
                option.Height > 0 && option.Height < zones
                    ? "0.x"
                    : (option.Height / (double)zones).ToString(
                        "0.##",
                        System.Globalization.CultureInfo.InvariantCulture
                    )
            );
    }

    public static void ToggleGroup(
        HashSet<PassingThrowOption> selected,
        IReadOnlyList<PassingThrowOption> options
    )
    {
        if (options.All(selected.Contains))
            selected.ExceptWith(options);
        else
            selected.UnionWith(options);
    }

    public static string? Name(int height, int timeZones, bool isPass = false)
    {
        var zones = Math.Max(1, timeZones);
        var whole = height / zones;
        var remainder = height % zones;
        if (isPass && remainder == 0 && whole > 0)
            return $"{whole}p";
        if (height == 0)
            return "0";
        if (remainder != 0 && whole == 1)
            return "Tak";
        if (remainder != 0 && whole == 2)
            return "Zap";
        return whole switch
        {
            1 => "Zip",
            2 => "Hold",
            3 => "Single",
            4 => "Double",
            5 => "Triple",
            6 => "Quad",
            _ => null,
        };
    }

    // A is the feeder. The remaining jugglers are the feedees.
    public static bool AllowsFeedeeRoute(int source, int target, bool allowFeedeePasses) =>
        allowFeedeePasses || source == 0 || target == 0 || source == target;

    public static bool Allows(
        IReadOnlySet<PassingThrowOption> selection,
        int source,
        int target,
        int height
    ) => selection.Contains(new(source != target, height));
}
