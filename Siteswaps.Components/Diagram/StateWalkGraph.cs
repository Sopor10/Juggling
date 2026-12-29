using Siteswap.Details.StateDiagram;
using Siteswap.Details.StateDiagram.Graph;

namespace Siteswaps.Components.Diagram;

internal sealed class StateWalkGraph
{
    internal sealed record Point(State State, double X, double Y);

    internal sealed record Line(
        Edge<State, int> Edge,
        string Path,
        double LabelX,
        double LabelY,
        bool Chosen
    );

    public IReadOnlyList<Point> Nodes { get; }
    public IReadOnlyList<Line> Lines { get; }
    public int Height { get; }

    public StateWalkGraph(StateGraphWalk walk)
    {
        var outgoing = walk.CanExtend ? walk.TransitionsAt(walk.Steps.Count).ToArray() : [];
        var edges = walk.Steps.Concat(outgoing).Distinct().ToArray();
        var states = new[] { walk.Start }
            .Concat(walk.Steps.Select(e => e.N2))
            .Concat(outgoing.Select(e => e.N2))
            .Distinct()
            .ToArray();
        Nodes = states.Select(Position).ToArray();
        Height = states.Length == 1 ? 120 : 230 + (states.Length - 2) / 2 * 110;
        var positions = Nodes.ToDictionary(p => p.State);
        Lines = edges
            .Select(edge =>
                MakeLine(edge, positions[edge.N1], positions[edge.N2], walk.Steps.Contains(edge))
            )
            .ToArray();
    }

    private static Point Position(State state, int index)
    {
        if (index == 0)
            return new Point(state, 180, 62);

        var x = (index - 1) % 2 == 0 ? 75 : 285;
        return new Point(state, x, 172 + (index - 1) / 2 * 110);
    }

    private static Line MakeLine(Edge<State, int> edge, Point from, Point to, bool chosen)
    {
        if (from == to)
            return new(
                edge,
                $"M {from.X - 20} {from.Y - 19} C {from.X - 55} {from.Y - 55}, {from.X + 55} {from.Y - 55}, {from.X + 20} {from.Y - 19}",
                from.X,
                from.Y - 40,
                chosen
            );

        var dx = to.X - from.X;
        var dy = to.Y - from.Y;
        var length = Math.Sqrt(dx * dx + dy * dy);
        var ux = dx / length;
        var uy = dy / length;
        // Intersect the line with the node's rectangular boundary.
        var inset = Math.Min(51 / Math.Max(Math.Abs(ux), .001), 23 / Math.Max(Math.Abs(uy), .001));
        var sx = from.X + ux * inset;
        var sy = from.Y + uy * inset;
        var ex = to.X - ux * (inset + 3);
        var ey = to.Y - uy * (inset + 3);
        var mx = (sx + ex) / 2 - uy * 12;
        var my = (sy + ey) / 2 + ux * 12;
        return new(
            edge,
            string.Create(
                System.Globalization.CultureInfo.InvariantCulture,
                $"M {sx} {sy} Q {mx} {my} {ex} {ey}"
            ),
            mx,
            my,
            chosen
        );
    }
}
