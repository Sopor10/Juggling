using Siteswaps.Generator.Components.State;

namespace Siteswaps.Generator.Components.Internal.EasyFilter;

/// <summary>Exact global counts by throw height, independent of the starting beat.</summary>
public static class EasyThrowTableFilter
{
    public record Entry(int Height, int Count);

    public record TableFilter(Entry[] Entries) : IFilterInformation
    {
        public string Display() =>
            string.Join(", ", Entries.Select(e => $"{e.Height} × {e.Count}"));
    }
}
