using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.JSInterop;
using Siteswaps.Generator.Components.Internal.EasyFilter;
using Siteswaps.Generator.Components.State;
using Siteswaps.Generator.Components.State.FilterTrees;
using Siteswaps.Generator.Components.WizardPage;
using Siteswaps.Generator.Core.Generator;

namespace Siteswaps.Generator.Components.Rust;

internal static class RustSiteswapGeneration
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static async IAsyncEnumerable<Siteswap> GenerateAsync(
        WizardState state,
        IJSRuntime js,
        [System.Runtime.CompilerServices.EnumeratorCancellation]
            CancellationToken cancellationToken = default
    )
    {
        var module = await js.InvokeAsync<IJSObjectReference>(
            "import",
            cancellationToken,
            "./_content/Siteswaps.Generator/rust/rustInterop.js"
        );
        try
        {
            foreach (var request in CreateRequests(state))
            {
                cancellationToken.ThrowIfCancellationRequested();
                var json = JsonSerializer.Serialize(request, JsonOptions);
                var requestId = Guid.NewGuid().ToString("N");
                using var registration = cancellationToken.Register(() =>
                    _ = CancelAsync(module, requestId)
                );
                var rows = await module.InvokeAsync<int[][]>(
                    "generate",
                    cancellationToken,
                    json,
                    requestId
                );
                foreach (var row in rows)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    yield return Siteswap.CreateFromCorrect(row);
                }
            }
        }
        finally
        {
            await module.DisposeAsync();
        }
    }

    private static async Task CancelAsync(IJSObjectReference module, string requestId) =>
        await module.InvokeVoidAsync("cancel", requestId);

    private static IEnumerable<Request> CreateRequests(WizardState state)
    {
        if (state.AllowedThrows.Count == 0)
            yield break;
        var useLiteral = state.ShowThrowNames is false;
        var allowed = state
            .AllowedThrows.SelectMany(t =>
                t.GetHeightForJugglers(state.NumberOfJugglers, useLiteral)
            )
            .ToHashSet();
        if (allowed.Count == 0)
            yield break;
        var min = allowed.Min();
        var max = allowed.Max();

        for (var balls = state.Clubs.MinNumber; balls <= state.Clubs.MaxNumber; balls++)
        {
            var children = new List<Filter>();
            if (state.FilterTree.Root is { } root)
                children.Add(root.Visit(new FilterConverter(state, min, max, useLiteral)));
            for (var height = min; height <= max; height++)
                if (!allowed.Contains(height))
                    children.Add(
                        new Filter("numberCount", Numbers: [height], Amount: 0, Mode: "exact")
                    );

            yield return new Request(
                new Config(state.Period.Value, balls, min, max, 1000, 15_000),
                new Filter("all", Filters: children)
            );
        }
    }

    private sealed class FilterConverter(WizardState state, int min, int max, bool useLiteral)
        : IFilterVisitor<Filter>
    {
        public Filter Visit(AndNode node) =>
            new("all", Filters: node.Children.Select(x => x.Visit(this)).ToList());

        public Filter Visit(OrNode node) =>
            new("any", Filters: node.Children.Select(x => x.Visit(this)).ToList());

        public Filter Visit(FilterLeaf node) =>
            WizardFilterTree.Unwrap(node.Filter) switch
            {
                InterfaceFilterInformation interfaceFilter => new Filter(
                    "interface",
                    Landing: ToSlots(interfaceFilter.Landing),
                    Throws: interfaceFilter.Throws is { } throws ? ToSlots(throws) : null,
                    Jugglers: state.NumberOfJugglers,
                    AllowRotation: interfaceFilter.AllowRotation
                ),
                NewPatternFilterInformation pattern => Pattern(pattern),
                EasyNumberFilter.NumberFilter number => Number(number),
                EasyStateFilter.StateFilter stateFilter => new Filter(
                    "state",
                    Values: stateFilter.Items.Select(x => (int)x).ToList(),
                    MaxHeight: max
                ),
                _ => throw new ArgumentOutOfRangeException(
                    nameof(node),
                    node.Filter,
                    "Unsupported wizard filter type."
                ),
            };

        private Filter Number(EasyNumberFilter.NumberFilter number)
        {
            var heights = number
                .Throw.GetHeightForJugglers(state.NumberOfJugglers, useLiteral)
                .ToList();
            var mode = number.Type switch
            {
                EasyNumberFilter.NumberFilterType.Exactly => "exact",
                EasyNumberFilter.NumberFilterType.AtLeast => "atLeast",
                _ => "atMost",
            };
            if (
                number.JugglerIndex is { } juggler
                && juggler >= 0
                && juggler < state.NumberOfJugglers
            )
                return new Filter(
                    "personalizedNumber",
                    Numbers: heights,
                    Amount: number.Amount,
                    Mode: mode,
                    Jugglers: state.NumberOfJugglers,
                    From: juggler
                );
            return new Filter("numberCount", Numbers: heights, Amount: number.Amount, Mode: mode);
        }

        private Filter Pattern(NewPatternFilterInformation p)
        {
            var raw = ToSlots(p.Pattern);
            var slots = Enumerable.Repeat(new List<int> { -1 }, state.Period.Value).ToList();
            for (var i = 0; i < raw.Count; i++)
            {
                var position = p.PatternRotation.Value switch
                {
                    -3 => i,
                    -2 => i,
                    -1 => i * state.NumberOfJugglers % slots.Count,
                    _ => (p.PatternRotation.Value + i * state.NumberOfJugglers) % slots.Count,
                };
                if (position < slots.Count)
                    slots[position] = raw[i];
            }
            var mode = p.PatternRotation.Value switch
            {
                -3 => "absolute",
                >= 0 => "juggler",
                _ => "global",
            };
            var pattern = new Filter(
                "pattern",
                Slots: slots,
                Jugglers: state.NumberOfJugglers,
                Mode: mode,
                Rotation: 0,
                MinHeight: min,
                MaxHeight: max
            );
            if (!p.IsIncludePattern)
                pattern = new Filter("not", NestedFilter: pattern);
            if (p.IsValidLocally)
                pattern = new Filter(
                    "all",
                    Filters:
                    [
                        pattern,
                        new Filter(
                            "locallyValid",
                            Jugglers: state.NumberOfJugglers,
                            Juggler: p.PatternRotation.Value
                        ),
                    ]
                );
            return pattern;
        }

        private List<List<int>> ToSlots(IEnumerable<Throw> throws) =>
            throws
                .Select(t =>
                    t.Height switch
                    {
                        -1 => new List<int> { -1 },
                        -2 => new List<int> { -2 },
                        -3 => new List<int> { -3 },
                        _ => t.GetHeightForJugglers(state.NumberOfJugglers, useLiteral).ToList(),
                    }
                )
                .ToList();
    }

    private sealed record Request(Config Config, Filter Filter);

    private sealed record Config(int Period, int Balls, int Min, int Max, int Limit, int TimeoutMs);

    private sealed record Filter(
        [property: JsonPropertyName("type")] string Type,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
            List<Filter>? Filters = null,
        [property: JsonPropertyName("filter")]
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
            Filter? NestedFilter = null,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
            List<int>? Numbers = null,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Amount = null,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Mode = null,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
            int? Jugglers = null,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? From = null,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
            int? MaxHeight = null,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
            List<List<int>>? Slots = null,
        [property: JsonPropertyName("rotation")]
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
            int? Rotation = null,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
            int? MinHeight = null,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
            List<List<int>>? Landing = null,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
            List<List<int>>? Throws = null,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
            bool? AllowRotation = null,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
            List<int>? Values = null,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Juggler = null
    );
}
