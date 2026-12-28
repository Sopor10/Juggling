using System.Text;
using System.Text.RegularExpressions;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Siteswaps.Jif.Components.Storage;

namespace Siteswaps.Test.Design;

internal static class DesignFixtureTestSupport
{
    private static readonly Regex GeneratedId = new(
        @"(?:(?:stepper|wizard-select|pd-arrow)-[0-9a-f]{32}|dualrange-[0-9]+)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant
    );

    private static readonly Regex BlazorHandler = new(
        @"\s+(?:blazor:[^\s=>]+(?:=""[^""]*"")?|b-[a-z0-9]+(?=[\s>]))",
        RegexOptions.Compiled | RegexOptions.CultureInvariant
    );

    private static readonly Regex HtmlInterTagWhitespace = new(
        @">\s+<",
        RegexOptions.Compiled | RegexOptions.CultureInvariant
    );

    private static readonly Regex HtmlWhitespaceBeforeTag = new(
        @"(?<=\S)\r?\n[ \t]*(?=<)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant
    );

    private static readonly Regex HtmlWhitespaceAfterTag = new(
        @"(?<=>)\r?\n[ \t]*(?=\S)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant
    );

    private static readonly Action<StringBuilder> HtmlScrubber = builder =>
    {
        var ids = new Dictionary<string, string>(StringComparer.Ordinal);
        var nextId = 0;
        var stableMarkup = GeneratedId.Replace(builder.ToString(), match =>
        {
            if (!ids.TryGetValue(match.Value, out var replacement))
            {
                replacement = $"generated-id-{++nextId}";
                ids.Add(match.Value, replacement);
            }

            return replacement;
        });

        stableMarkup = BlazorHandler.Replace(stableMarkup, string.Empty);
        stableMarkup = HtmlInterTagWhitespace.Replace(stableMarkup, "><");
        stableMarkup = HtmlWhitespaceBeforeTag.Replace(stableMarkup, " ");
        builder.Clear().Append(HtmlWhitespaceAfterTag.Replace(stableMarkup, " "));
    };

    public static BunitContext CreateContext()
    {
        var context = new BunitContext();
        context.Services.AddLocalization();
        context.Services.AddScoped<IBrowserLocalStorage, BrowserLocalStorage>();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        return context;
    }

    public static Task VerifyHtmlAsync<TComponent>(IRenderedComponent<TComponent> cut)
        where TComponent : IComponent => VerifyHtmlAsync(cut.Markup);

    public static Task VerifyHtmlAsync(string markup, string? methodName = null)
    {
        var settings = new VerifySettings();
        settings.AddScrubber(HtmlScrubber);
        if (methodName is not null)
        {
            settings.UseMethodName(methodName);
        }
        return Verify(new Target("html", markup), settings);
    }
}
