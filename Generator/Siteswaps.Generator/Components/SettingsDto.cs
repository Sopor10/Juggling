using Siteswaps.Generator.Core.Generator;

namespace Siteswaps.Generator.Components;

/// <summary>Persisted user preferences (localStorage key "settings").</summary>
public record SettingsDto
{
    public const int MinMaxHeight = ThrowHeightLimits.Minimum;
    public const int MaxMaxHeight = ThrowHeightLimits.Maximum;

    public bool ShowThrowNames { get; set; } = true;
    public int MaxHeight { get; set; } = ThrowHeightLimits.DefaultMaximum;

    /// <summary>Local, Global, or Name — default Global.</summary>
    public string ThrowDisplayMode { get; set; } = "Global";
    public bool ShowPassDestinations { get; set; }

    /// <summary>
    /// UI culture: <c>de</c> or <c>en</c>. Empty until the user saves a preference;
    /// the runtime then follows the browser language.
    /// </summary>
    public string Culture { get; set; } = "";

    public static int ClampMaxHeight(int maxHeight) => ThrowHeightLimits.ClampMaximum(maxHeight);
}
