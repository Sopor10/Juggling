using System.Text.Json.Serialization;

namespace Siteswaps.Components.Diagram;

internal sealed record StateGraphNetworkNode(string Id, string Label, bool Visited, bool Current);

internal sealed record StateGraphNetworkEdge(
    string Id,
    string From,
    string To,
    string Label,
    bool Chosen
);

internal sealed record StateGraphNetworkChoice(string To, int Value);

internal sealed record StateGraphNetworkData(
    StateGraphNetworkNode[] Nodes,
    StateGraphNetworkEdge[] Edges,
    StateGraphNetworkChoice[] Outgoing,
    string Current
);

// Keep the JSON metadata available in trimmed WebAssembly builds.
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(StateGraphNetworkData))]
[JsonSerializable(typeof(DiagramDesignDecisions))]
internal sealed partial class StateGraphNetworkJsonContext : JsonSerializerContext;
