using System.Globalization;
using Siteswaps.Components.Details;

namespace Siteswaps.Components.CausalDiagram;

/// <summary>Projects editor throws onto a shared time grid, preserving asynchronous offsets.</summary>
public static class CausalDiagramEditorTableAdapter
{
    public sealed record Row(string Juggler, IReadOnlyList<DetailViewModel.ThrowChip?> Cells);

    public sealed record Table(IReadOnlyList<decimal> Times, IReadOnlyList<Row> Rows);

    public static Table Map(CausalDiagramEditorState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        var cycleLength = Math.Max(0m, state.CycleLength);
        var repetitions = Math.Max(1, state.Repetitions);
        var jugglersById = new Dictionary<string, EditorJuggler>(StringComparer.Ordinal);
        foreach (var juggler in state.Jugglers)
            jugglersById.TryAdd(juggler.Id, juggler);

        var throwsById = new Dictionary<string, EditorThrow>(StringComparer.Ordinal);
        foreach (var item in state.Throws)
            throwsById.TryAdd(item.Id, item);

        var edgesByFromThrowId = new Dictionary<string, EditorCausalEdge>(StringComparer.Ordinal);
        foreach (var edge in state.CausalEdges)
            edgesByFromThrowId.TryAdd(edge.FromThrowId, edge);

        var events = state
            .Throws.Where(item => jugglersById.ContainsKey(item.JugglerId))
            .SelectMany(item =>
            {
                var juggler = jugglersById[item.JugglerId];
                string? targetJugglerId = null;
                if (
                    edgesByFromThrowId.TryGetValue(item.Id, out var edge)
                    && throwsById.TryGetValue(edge.ToThrowId, out var target)
                )
                    targetJugglerId = target.JugglerId;

                var kind =
                    targetJugglerId is not null && targetJugglerId != juggler.Id
                        ? Siteswap.Details.PassOrSelf.Pass
                        : Siteswap.Details.PassOrSelf.Self;
                var heightLabel =
                    state
                        .HeightOf(item.Id)
                        ?.ToString("0.##", CultureInfo.InvariantCulture) ?? "—";

                return Enumerable.Range(0, repetitions).Select(cycle =>
                    (
                        JugglerId: juggler.Id,
                        Time: item.StartTime + cycle * cycleLength,
                        Chip: new DetailViewModel.ThrowChip(heightLabel, kind, Hand: item.Hand)
                    )
                );
            })
            .ToList();

        var times = events.Select(item => item.Time).Distinct().Order().ToList();
        var rows = state
            .Jugglers.Select(juggler => new Row(
                juggler.Name,
                times
                    .Select(time =>
                        events
                            .Where(item => item.JugglerId == juggler.Id && item.Time == time)
                            .Select(item => item.Chip)
                            .FirstOrDefault()
                    )
                    .ToList()
            ))
            .ToList();
        return new Table(times, rows);
    }
}
