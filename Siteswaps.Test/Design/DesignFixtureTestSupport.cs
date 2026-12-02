using System.Text.RegularExpressions;
using Blazored.LocalStorage;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace Siteswaps.Test.Design;

internal static class DesignFixtureTestSupport
{
    private static readonly Regex GeneratedId = new(
        @"(?:(?:stepper|wizard-select)-[0-9a-f]{32}|dualrange-[0-9]+)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant
    );

    private static readonly Regex BlazorHandler = new(
        @"\s+blazor:[^\s=>]+(?:=""[^""]*"")?",
        RegexOptions.Compiled | RegexOptions.CultureInvariant
    );

    public static BunitContext CreateContext()
    {
        var context = new BunitContext();
        context.Services.AddLocalization();
        context.Services.AddBlazoredLocalStorage();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        return context;
    }

    public static Task VerifyHtmlAsync<TComponent>(IRenderedComponent<TComponent> cut)
        where TComponent : IComponent => VerifyHtmlAsync(cut.Markup);

    public static Task VerifyHtmlAsync(string markup)
    {
        var ids = new Dictionary<string, string>(StringComparer.Ordinal);
        var nextId = 0;
        var stableMarkup = GeneratedId.Replace(markup, match =>
        {
            if (!ids.TryGetValue(match.Value, out var replacement))
            {
                replacement = $"generated-id-{++nextId}";
                ids.Add(match.Value, replacement);
            }

            return replacement;
        });
        stableMarkup = BlazorHandler.Replace(stableMarkup, string.Empty);

        var settings = new VerifySettings();
        settings.AutoVerify();
        return Verify(new Target("html", stableMarkup), settings);
    }
}
