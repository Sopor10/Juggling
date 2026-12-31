using System.Globalization;
using Siteswaps.Generator.Components.State;

namespace Siteswaps.Generator.Components.Internal.EasyFilter;

/// <summary>A sequence of global throws, matched at any cyclic rotation. A negative height leaves a slot open.</summary>
public static class EasyThrowTableFilter
{
    internal static TableFilter? Decode(
        string kind,
        int[]? heights,
        int[]? targets,
        Func<int, bool> validHeight
    )
    {
        if (
            heights is not { Length: > 0 and <= 200 }
            || !heights.All(h => h == -1 || (h >= 0 && validHeight(h)))
        )
            return null;
        if (
            targets is not null
            && (targets.Length != heights.Length || targets.Any(t => t < -1 || t >= 20))
        )
            return null;
        return new TableFilter(
            kind == "sequence-table" ? heights.Select(h => h == 0 ? -1 : h).ToArray() : heights,
            targets
        );
    }

    public record TableFilter(int[] Heights, int[]? Targets = null) : IFilterInformation
    {
        public string Display() =>
            string.Join(
                ", ",
                Heights.Select(h => h < 0 ? "-" : h.ToString(CultureInfo.InvariantCulture))
            );

        public NewPatternFilterInformation ToPattern() =>
            new(
                Heights
                    .Select(h =>
                        h < 0
                            ? Throw.Empty
                            : new Throw(
                                h.ToString(CultureInfo.InvariantCulture),
                                h,
                                h.ToString(CultureInfo.InvariantCulture)
                            )
                    )
                    .ToList(),
                PatternRotation.Global,
                true,
                false
            );
    }
}
