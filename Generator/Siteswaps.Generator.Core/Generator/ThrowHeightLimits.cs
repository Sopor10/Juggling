namespace Siteswaps.Generator.Core.Generator;

/// <summary>Domain limits for throw heights accepted by the generator.</summary>
public static class ThrowHeightLimits
{
    public const int Minimum = 1;
    public const int Maximum = 50;
    public const int DefaultMaximum = 13;

    public static int ClampMaximum(int maxHeight) => Math.Clamp(maxHeight, Minimum, Maximum);
}
