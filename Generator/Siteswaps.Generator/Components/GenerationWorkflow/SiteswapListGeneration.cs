using System.Runtime.CompilerServices;
using Microsoft.JSInterop;
using Siteswaps.Generator.Components.Rust;
using Siteswaps.Generator.Components.State;
using Siteswaps.Generator.Components.WizardPage;
using Siteswaps.Generator.Core.Generator;

namespace Siteswaps.Generator.Components.GenerationWorkflow;

/// <summary>
/// Shared Siteswap list generation used by the wizard and other hosts (e.g. feeding).
/// Supports full-list and streaming generation — no selection UI.
/// </summary>
public static class SiteswapListGeneration
{
    public static async Task<IReadOnlyList<Siteswap>> GenerateAsync(
        WizardState state,
        CancellationToken cancellationToken = default
    ) => await GenerateCoreAsync(state, null, cancellationToken);

    public static async Task<IReadOnlyList<Siteswap>> GenerateAsync(
        WizardState state,
        IJSRuntime jsRuntime,
        CancellationToken cancellationToken = default
    ) => await GenerateCoreAsync(state, jsRuntime, cancellationToken);

    private static async Task<IReadOnlyList<Siteswap>> GenerateCoreAsync(
        WizardState state,
        IJSRuntime? jsRuntime,
        CancellationToken cancellationToken
    )
    {
        var results = new List<Siteswap>();
        await foreach (var siteswap in GenerateStreamCoreAsync(state, jsRuntime, cancellationToken))
        {
            results.Add(siteswap);
        }

        return results;
    }

    public static IAsyncEnumerable<Siteswap> GenerateStreamAsync(
        WizardState state,
        CancellationToken cancellationToken = default
    ) => GenerateStreamCoreAsync(state, null, cancellationToken);

    public static IAsyncEnumerable<Siteswap> GenerateStreamAsync(
        WizardState state,
        IJSRuntime jsRuntime,
        CancellationToken cancellationToken = default
    ) => GenerateStreamCoreAsync(state, jsRuntime, cancellationToken);

    private static async IAsyncEnumerable<Siteswap> GenerateStreamCoreAsync(
        WizardState state,
        IJSRuntime? jsRuntime,
        [EnumeratorCancellation] CancellationToken cancellationToken
    )
    {
        if (jsRuntime is not null)
        {
            await foreach (
                var siteswap in RustSiteswapGeneration.GenerateAsync(
                    state,
                    jsRuntime,
                    cancellationToken
                )
            )
                yield return siteswap;
            yield break;
        }

        var generators = FilterTranslation.CreateGenerators(state);

        foreach (var generator in generators)
        {
            cancellationToken.ThrowIfCancellationRequested();

            await foreach (var siteswap in generator.GenerateAsync(cancellationToken))
            {
                yield return siteswap;
            }
        }
    }
}
