extern alias JifDetails;
using BenchmarkDotNet.Attributes;
using CausalStartPropsCalculator = JifDetails::Siteswap.Details.CausalDiagram.CausalStartPropsCalculator;
using DiagramSet = JifDetails::Siteswap.Details.CausalDiagram.DiagramSet;
using PassingDiagramBuilder = JifDetails::Siteswap.Details.CausalDiagram.PassingDiagramBuilder;

namespace Siteswaps.Generator.Test.Performance;

[MemoryDiagnoser]
public class CausalStartPropsBenchmarks
{
    private IReadOnlyList<int> timeZones = [];
    private IReadOnlyList<IReadOnlyList<int>> heights = [];
    private IReadOnlyList<IReadOnlyList<int>> targets = [];
    private DiagramSet? diagram;

    [Params(2, 4, 5)]
    public int JugglerCount { get; set; }

    [Params(2, 4, 5)]
    public int Period { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        timeZones = Enumerable.Range(0, JugglerCount).ToArray();
        heights = Enumerable
            .Range(0, JugglerCount)
            .Select(_ => (IReadOnlyList<int>)Enumerable.Repeat(1, Period).ToArray())
            .ToArray();
        targets = Enumerable
            .Range(0, JugglerCount)
            .Select(person =>
                (IReadOnlyList<int>)Enumerable.Repeat((person + 1) % JugglerCount, Period).ToArray()
            )
            .ToArray();
        diagram = PassingDiagramBuilder.Build(timeZones, heights, targets);
    }

    [Benchmark]
    public int AnalyzePrebuiltDiagram()
    {
        var currentDiagram = diagram ?? throw new InvalidOperationException("Setup was not run.");
        var result = CausalStartPropsCalculator.AnalyzePeriodicCausalDiagram(currentDiagram);
        return result.StartProps.Count;
    }

    [Benchmark]
    public int BuildAndAnalyzeDiagram()
    {
        var result = PassingDiagramBuilder.Build(timeZones, heights, targets);
        return result.Throws.Count + result.StartProps.Count;
    }

    [Benchmark]
    public int ReadEveryThrowHeight()
    {
        var currentDiagram = diagram ?? throw new InvalidOperationException("Setup was not run.");
        var totalHeight = 0;
        foreach (var node in currentDiagram.Throws)
            totalHeight += currentDiagram.HeightOf(node) ?? 0;
        return totalHeight;
    }
}
