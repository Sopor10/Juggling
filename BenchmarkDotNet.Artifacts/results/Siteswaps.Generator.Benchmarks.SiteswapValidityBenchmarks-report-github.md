```

BenchmarkDotNet v0.16.0-preview.2, Linux Ubuntu 24.04.3 LTS (Noble Numbat) (container)
AMD EPYC-Rome Processor 3.60GHz, 6 CPU, 6 logical and 6 physical cores
Memory: 7.75 GB Total, 0.77 GB Available
.NET SDK 11.0.100
  [Host]   : .NET 11.0.0 (11.0.0, 11.0.26.53018), X64 RyuJIT x86-64-v3
  ShortRun : .NET 11.0.0 (11.0.0, 11.0.26.53018), X64 RyuJIT x86-64-v3

Job=ShortRun  IterationCount=3  LaunchCount=1  
WarmupCount=3  

```
| Method            | Period | Mean        | Error      | StdDev    | Ratio | Gen0   | Gen1   | Allocated | Alloc Ratio |
|------------------ |------- |------------:|-----------:|----------:|------:|-------:|-------:|----------:|------------:|
| **HashSetBaseline**   | **3**      |    **89.12 ns** |  **46.956 ns** |  **2.574 ns** |  **1.00** | **0.0391** |      **-** |     **328 B** |        **1.00** |
| ProductionIsValid | 3      |    10.83 ns |   8.700 ns |  0.477 ns |  0.12 |      - |      - |         - |        0.00 |
|                   |        |             |            |           |       |        |        |           |             |
| **HashSetBaseline**   | **10**     |   **254.93 ns** | **145.339 ns** |  **7.967 ns** |  **1.00** | **0.0982** |      **-** |     **824 B** |        **1.00** |
| ProductionIsValid | 10     |    34.57 ns |  33.363 ns |  1.829 ns |  0.14 |      - |      - |         - |        0.00 |
|                   |        |             |            |           |       |        |        |           |             |
| **HashSetBaseline**   | **64**     | **1,052.94 ns** | **436.995 ns** | **23.953 ns** |  **1.00** | **0.3529** | **0.0019** |    **2952 B** |        **1.00** |
| ProductionIsValid | 64     |   207.92 ns |   3.009 ns |  0.165 ns |  0.20 |      - |      - |         - |        0.00 |
