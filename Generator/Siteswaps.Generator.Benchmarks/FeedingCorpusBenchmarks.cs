using BenchmarkDotNet.Attributes;
using Siteswaps.Generator.Test.Feeding;

namespace Siteswaps.Generator.Test.Performance;

[MemoryDiagnoser]
public class FeedingCorpusBenchmarks
{
    [Benchmark]
    [Arguments(200)]
    [Arguments(2_000)]
    public long BuildFeedingCorpus(int feedingSampleCount)
    {
        var totalThrows = 0L;
        for (var seed = 0; seed < feedingSampleCount; seed++)
            totalThrows += FeedingPattern.Create(seed).Diagram.Throws.Count;
        return totalThrows;
    }
}
