```

BenchmarkDotNet v0.16.0-preview.2, Linux Ubuntu 24.04.3 LTS (Noble Numbat) (container)
AMD EPYC-Rome Processor 3.60GHz, 6 CPU, 6 logical and 6 physical cores
Memory: 7.75 GB Total, 1.56 GB Available
.NET SDK 11.0.100
  [Host]   : .NET 11.0.0 (11.0.0, 11.0.26.53018), X64 RyuJIT x86-64-v3
  ShortRun : .NET 11.0.0 (11.0.0, 11.0.26.53018), X64 RyuJIT x86-64-v3

Job=ShortRun  IterationCount=3  LaunchCount=1  
WarmupCount=3  

```
| Method                 | JugglerCount | Period | Mean      | Error      | StdDev    | Gen0   | Gen1   | Allocated |
|----------------------- |------------- |------- |----------:|-----------:|----------:|-------:|-------:|----------:|
| **AnalyzePrebuiltDiagram** | **2**            | **2**      |  **3.989 μs** |  **0.1830 μs** | **0.0100 μs** | **0.7019** |      **-** |   **5.74 KB** |
| **AnalyzePrebuiltDiagram** | **2**            | **4**      |  **7.427 μs** | **11.8002 μs** | **0.6468 μs** | **1.1063** | **0.0076** |   **9.09 KB** |
| **AnalyzePrebuiltDiagram** | **2**            | **5**      | **16.763 μs** |  **0.1332 μs** | **0.0073 μs** | **2.1667** | **0.0305** |  **17.88 KB** |
| **AnalyzePrebuiltDiagram** | **4**            | **2**      |  **7.255 μs** |  **3.7626 μs** | **0.2062 μs** | **1.2665** |      **-** |  **10.45 KB** |
| **AnalyzePrebuiltDiagram** | **4**            | **4**      | **11.936 μs** |  **8.8065 μs** | **0.4827 μs** | **1.6632** | **0.0153** |  **13.64 KB** |
| **AnalyzePrebuiltDiagram** | **4**            | **5**      | **29.363 μs** |  **4.9529 μs** | **0.2715 μs** | **4.3945** | **0.1221** |  **36.04 KB** |
| **AnalyzePrebuiltDiagram** | **5**            | **2**      |  **8.813 μs** |  **7.3885 μs** | **0.4050 μs** | **1.4038** | **0.0153** |  **11.55 KB** |
| **AnalyzePrebuiltDiagram** | **5**            | **4**      | **16.742 μs** |  **4.2031 μs** | **0.2304 μs** | **2.3193** | **0.0305** |  **19.19 KB** |
| **AnalyzePrebuiltDiagram** | **5**            | **5**      | **37.778 μs** | **38.4666 μs** | **2.1085 μs** | **4.8828** | **0.1831** |  **40.29 KB** |
