using NUnit.Framework;

// Allow up to four E2E fixture classes to share the host concurrently.
[assembly: LevelOfParallelism(4)]
[assembly: Parallelizable(ParallelScope.Fixtures)]
