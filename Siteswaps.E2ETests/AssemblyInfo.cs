using NUnit.Framework;

// Limit concurrent WebAssembly runtimes on small CI runners.
[assembly: LevelOfParallelism(2)]
[assembly: Parallelizable(ParallelScope.Fixtures)]
