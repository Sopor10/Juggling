using BenchmarkDotNet.Attributes;
using Siteswaps.Generator.Core.Generator;

namespace Siteswaps.Generator.Benchmarks;

[MemoryDiagnoser]
public class SiteswapValidityBenchmarks
{
    private Siteswap _siteswap = Siteswap.CreateFromCorrect(1);

    [Params(3, 10, 64)]
    public int Period { get; set; }

    [GlobalSetup]
    public void Setup() =>
        _siteswap = Siteswap.CreateFromCorrect(Enumerable.Repeat(1, Period).ToArray());

    [Benchmark(Baseline = true)]
    public bool HashSetBaseline() =>
        _siteswap
            .Items.Select((height, index) => (height + index) % _siteswap.Items.Length)
            .ToHashSet()
            .Count == _siteswap.Items.Length;

    [Benchmark]
    public bool ProductionIsValid() => _siteswap.IsValid();
}
