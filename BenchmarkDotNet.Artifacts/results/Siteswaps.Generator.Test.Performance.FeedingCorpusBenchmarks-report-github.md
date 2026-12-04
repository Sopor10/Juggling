```

BenchmarkDotNet v0.16.0-preview.2, Linux Ubuntu 24.04.3 LTS (Noble Numbat) (container)
AMD EPYC-Rome Processor 3.60GHz, 6 CPU, 6 logical and 6 physical cores
Memory: 7.75 GB Total, 0.79 GB Available
.NET SDK 11.0.100
  [Host] : .NET 11.0.0 (11.0.0, 11.0.26.53018), X64 RyuJIT x86-64-v3

Job=Dry  IterationCount=1  LaunchCount=1  
RunStrategy=ColdStart  UnrollFactor=1  

```
| Method             | feedingSampleCount | Mean | Error |
|------------------- |------------------- |-----:|------:|
| BuildFeedingCorpus | 200                |   NA |    NA |

Benchmarks with issues:
  FeedingCorpusBenchmarks.BuildFeedingCorpus: Dry(IterationCount=1, LaunchCount=1, RunStrategy=ColdStart, UnrollFactor=1) [feedingSampleCount=200]
