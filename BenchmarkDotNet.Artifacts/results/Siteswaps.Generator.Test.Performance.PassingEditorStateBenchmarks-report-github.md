```

BenchmarkDotNet v0.16.0-preview.2, Linux Ubuntu 24.04.3 LTS (Noble Numbat) (container)
AMD EPYC-Rome Processor 3.60GHz, 6 CPU, 6 logical and 6 physical cores
Memory: 7.75 GB Total, 1.17 GB Available
.NET SDK 11.0.100
  [Host]   : .NET 11.0.0 (11.0.0, 11.0.26.53018), X64 RyuJIT x86-64-v3
  ShortRun : .NET 11.0.0 (11.0.0, 11.0.26.53018), X64 RyuJIT x86-64-v3

Job=ShortRun  IterationCount=3  LaunchCount=1  
WarmupCount=3  

```
| Method                          | People | Period | ZoneCount | Mean      | Error     | StdDev    | Gen0    | Gen1   | Allocated |
|-------------------------------- |------- |------- |---------- |----------:|----------:|----------:|--------:|-------:|----------:|
| **InitializeAndNormalizeTimeZones** | **3**      | **2**      | **2**         |  **4.202 μs** |  **6.289 μs** | **0.3447 μs** |  **1.4687** | **0.0038** |  **12.01 KB** |
| **InitializeAndNormalizeTimeZones** | **3**      | **2**      | **3**         |  **2.101 μs** |  **1.288 μs** | **0.0706 μs** |  **0.7935** |      **-** |   **6.51 KB** |
| **InitializeAndNormalizeTimeZones** | **3**      | **5**      | **2**         |  **8.386 μs** |  **4.233 μs** | **0.2320 μs** |  **3.2349** | **0.0153** |  **26.55 KB** |
| **InitializeAndNormalizeTimeZones** | **3**      | **5**      | **3**         |  **4.102 μs** |  **2.462 μs** | **0.1349 μs** |  **1.5640** |      **-** |   **12.8 KB** |
| **InitializeAndNormalizeTimeZones** | **5**      | **2**      | **2**         | **33.382 μs** | **21.678 μs** | **1.1882 μs** | **10.0708** |      **-** |  **82.75 KB** |
| **InitializeAndNormalizeTimeZones** | **5**      | **2**      | **3**         | **21.106 μs** |  **8.642 μs** | **0.4737 μs** |  **7.1106** | **0.0305** |  **58.16 KB** |
| **InitializeAndNormalizeTimeZones** | **5**      | **5**      | **2**         | **70.910 μs** | **12.828 μs** | **0.7032 μs** | **24.5361** | **0.1221** | **200.88 KB** |
| **InitializeAndNormalizeTimeZones** | **5**      | **5**      | **3**         | **48.865 μs** | **24.142 μs** | **1.3233 μs** | **17.0288** | **0.1221** |  **139.4 KB** |
