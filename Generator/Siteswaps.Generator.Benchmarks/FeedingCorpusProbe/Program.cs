using System.Diagnostics;
using Siteswaps.Generator.Test.Feeding;

foreach (var count in new[] { 200, 2_000 })
{
    for (var warmup = 0; warmup < 5; warmup++)
        Build(count);

    var elapsed = new double[10];
    var allocated = new long[10];
    var gen0 = new int[10];
    var gen1 = new int[10];
    var gen2 = new int[10];
    for (var i = 0; i < elapsed.Length; i++)
    {
        var beforeBytes = GC.GetTotalAllocatedBytes(precise: true);
        gen0[i] = GC.CollectionCount(0);
        gen1[i] = GC.CollectionCount(1);
        gen2[i] = GC.CollectionCount(2);
        var timer = Stopwatch.StartNew();
        var result = Build(count);
        timer.Stop();
        GC.KeepAlive(result);
        elapsed[i] = timer.Elapsed.TotalMilliseconds;
        allocated[i] = GC.GetTotalAllocatedBytes(precise: true) - beforeBytes;
        gen0[i] = GC.CollectionCount(0) - gen0[i];
        gen1[i] = GC.CollectionCount(1) - gen1[i];
        gen2[i] = GC.CollectionCount(2) - gen2[i];
    }

    Array.Sort(elapsed);
    Array.Sort(allocated);
    Console.WriteLine(
        $"count={count} elapsedMedianMs={elapsed[elapsed.Length / 2]:F3} elapsedRangeMs={elapsed[0]:F3}-{elapsed[^1]:F3} allocatedMedianMB={allocated[allocated.Length / 2] / 1024d / 1024:F2} gen0Total={gen0.Sum()} gen1Total={gen1.Sum()} gen2Total={gen2.Sum()}"
    );

    var corpus = Enumerable.Range(0, count).Select(FeedingPattern.Create).ToArray();
    // NOSONAR — this probe deliberately forces a full collection to measure retained corpus memory.
    GC.Collect(); // NOSONAR — this probe deliberately forces full collections for retained-memory measurement.
    GC.WaitForPendingFinalizers();
    GC.Collect(); // NOSONAR — paired with the preceding collection to measure retained corpus memory.
    var retained = GC.GetTotalMemory(forceFullCollection: true); // NOSONAR — see intentional measurement above.
    Console.WriteLine(
        $"count={count} retainedAfterFullGcMB={retained / 1024d / 1024:F2} corpusPatterns={corpus.Length} throwCount={corpus.Sum(pattern => pattern.Diagram.Throws.Count)}"
    );
    GC.KeepAlive(corpus);
}

static FeedingPattern[] Build(int count) =>
    Enumerable.Range(0, count).Select(FeedingPattern.Create).ToArray();
