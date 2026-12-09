namespace Siteswaps.Components.CausalDiagram;

internal sealed record SetupJugglerSettings(
    string Id,
    string Name,
    int BeatCount,
    string HandOrder,
    decimal PhaseOffset
);

internal sealed record SetupDraft(string PresetId, SetupJugglerSettings[] Jugglers);
