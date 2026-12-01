using System.Text.RegularExpressions;
using Blazored.LocalStorage;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Webassembly.Components.DesignTests.Home;
using Webassembly.Components.DesignTests.Wizard;

namespace Siteswaps.Test.Design;

/// <summary>
/// Keeps the component markup used by visual design fixtures visible in pull request diffs.
/// These snapshots do not replace browser screenshots; they make component changes an explicit
/// prompt to review the matching visual fixtures.
/// </summary>
public sealed class DesignFixtureMarkupTests
{
    private static readonly Regex _generatedId = new(
        @"(?:stepper|wizard-select)-[0-9a-f]{32}",
        RegexOptions.Compiled | RegexOptions.CultureInvariant
    );
    private static readonly Regex _blazorHandler = new(
        @"\s+blazor:[^\s=>]+(?:=""[^""]*"")?",
        RegexOptions.Compiled | RegexOptions.CultureInvariant
    );

    private static BunitContext CreateContext()
    {
        var context = new BunitContext();
        context.Services.AddLocalization();
        context.Services.AddBlazoredLocalStorage();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        return context;
    }

    [Test]
    public async Task BrandMark_Markup_MatchesSnapshot()
    {
        using var context = CreateContext();
        var cut = context.Render<BrandMark>();
        await VerifyMarkupAsync(cut);
    }

    [Test]
    public async Task WizardHeaderChrome_Markup_MatchesSnapshot()
    {
        using var context = CreateContext();
        var cut = context.Render<HeaderChrome>();
        await VerifyMarkupAsync(cut);
    }

    [Test]
    public async Task WizardStepJugglersPeriod_Markup_MatchesSnapshot()
    {
        using var context = CreateContext();
        var cut = context.Render<StepJugglersPeriod>();
        await VerifyMarkupAsync(cut);
    }

    [Test]
    public async Task WizardStepClubsThrows_Markup_MatchesSnapshot()
    {
        using var context = CreateContext();
        var cut = context.Render<StepClubsThrows>();
        await VerifyMarkupAsync(cut);
    }

    [Test]
    public async Task WizardResults_Markup_MatchesSnapshot()
    {
        using var context = CreateContext();
        var cut = context.Render<Results>();
        await VerifyMarkupAsync(cut);
    }

    private static Task VerifyMarkupAsync<TComponent>(IRenderedComponent<TComponent> cut)
        where TComponent : IComponent
    {
        var ids = new Dictionary<string, string>(StringComparer.Ordinal);
        var nextId = 0;
        var markup = _generatedId.Replace(cut.Markup, match =>
        {
            if (!ids.TryGetValue(match.Value, out var replacement))
            {
                replacement = $"generated-id-{++nextId}";
                ids.Add(match.Value, replacement);
            }

            return replacement;
        });
        markup = _blazorHandler.Replace(markup, string.Empty);
        return Verify(markup);
    }
}
