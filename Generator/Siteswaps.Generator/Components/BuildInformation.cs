using System.Reflection;

namespace Siteswaps.Generator.Components;

internal static class BuildInformation
{
    private static readonly Dictionary<string, string?> Metadata = typeof(BuildInformation)
        .Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
        .ToDictionary(attribute => attribute.Key, attribute => attribute.Value);

    public static string? Commit => Get("BuildCommit");

    public static string? Run => Get("BuildRun");

    public static string? Date => Get("BuildDate");

    private static string? Get(string key) =>
        Metadata.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value)
            ? value
            : null;
}
