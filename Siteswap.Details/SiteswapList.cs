using System.Collections.Immutable;
using Siteswap.Details.StateDiagram;
using Siteswap.Details.StateDiagram.Graph;

namespace Siteswap.Details;

public class SiteswapList(ImmutableHashSet<Siteswap> items)
{
    public SiteswapList(params Siteswap[] s)
        : this(s.ToImmutableHashSet()) { }

    public Graph<Siteswap, Transition> TransitionGraph(int length)
    {
        HashSet<Siteswap> nodes = [];
        HashSet<Edge<Siteswap, Transition>> edges = [];

        for (int i = 1; i <= length; i++)
        {
            foreach (var from in items)
            {
                foreach (var to in items.Except([from]))
                {
                    nodes.Add(from);
                    nodes.Add(to);
                    foreach (var possibleTransition in from.PossibleTransitions(to, i))
                    {
                        edges.Add(new Edge<Siteswap, Transition>(from, to, possibleTransition));
                    }
                }
            }
        }

        return new Graph<Siteswap, Transition>(nodes, edges);
    }

    public static SiteswapList FromString(string siteswapsString)
    {
        return new SiteswapList(
            siteswapsString
                .Split(",")
                .Select(x =>
                {
                    if (Siteswap.TryCreate(x, out var s) is false)
                    {
                        throw new ArgumentException($"Invalid siteswap: {x}");
                    }

                    return s;
                })
                .ToArray()
        );
    }
}
