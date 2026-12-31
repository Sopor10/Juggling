using System.Globalization;
using Siteswaps.Generator.Components.State;

namespace Siteswaps.Generator.Components.Internal.EasyFilter;

/// <summary>A sequence of global throws, matched at any cyclic rotation. A negative height leaves a slot open.</summary>
public static class EasyThrowTableFilter
{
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
