# Rust siteswaps generator performance report

## Scope

The Rust backtracker now handles the full filter contract used by the Blazor
wizard. This comparison uses `LargeNoFilter` (`period=7, balls=8, min=2,
max=13`) and emits the same 8,946 patterns in both implementations.

## Measurements

Measurements were made on the same Linux x86_64 VM:

| Runtime/path | Median | Results |
| --- | ---: | ---: |
| .NET 11.0 generator, five-run QuickBench median | 32.8 ms | 8,946 |
| Rust native release CLI, generator's internal timer | 7.854 ms | 8,946 |
| Rust WASM in Node 22 / V8, five warm calls, JSON serialization and parse included | 3.90 ms | 8,946 |

## Comparison with namlit/siteswap_generator

The upstream [namlit/siteswap_generator](https://github.com/namlit/siteswap_generator)
Android project was added at source revision
[`214a777`](https://github.com/namlit/siteswap_generator/commit/214a77790fdab944ac4014b589634bede227c99b).
To compare the generator itself without Android startup or UI overhead, its
`siteswaplib` Java sources were compiled directly with OpenJDK 17. The benchmark
used an empty filter list, one juggler, `period=7, balls=8, min=2, max=13`,
two warm-up generations, then seven timed generations in one JVM. The median
was **3.61 ms**, producing **8,946** results on every run. The same in-process
Rust release harness measured a **1.05 ms** median and also produced **8,946**
results. These are generator-call timings; they exclude process startup and
text formatting. Java materializes `Siteswap` objects, while Rust returns
integer rows, so allocation and representation costs are not identical.
NamLit's app defaults include passing filters; they were intentionally disabled
here to match the unfiltered workload above.

This gives Rust about **3.4× the throughput** of namlit's Java core on this
input (roughly **71% less elapsed time**). This is a single workload on this VM,
not a claim about Android performance or all filter configurations. The source
project is GPL-3.0; only its unmodified source was cloned under `/tmp` for this
measurement, and no upstream code was copied into this repository.

The warm WASM call measured about **8.4× the .NET throughput** in this
scenario (about 742% faster by elapsed-time ratio). That exceeds the hoped-for
200% improvement on this generator workload. It is not a complete UI timing:
the WASM measurement excludes worker creation/compilation and the conversion
from returned integer rows into C# `Siteswap` objects. The .NET number includes
materializing the generated Siteswap list, so the comparison is indicative,
not a perfectly matched microbenchmark.

The browser E2E generation path passed for default wizard inputs and an
impossible number filter during validation. Later reruns in this VM crashed at
page startup while available memory was under 1 GiB; a direct Playwright
microbenchmark of a long result list also crashed Chromium's renderer. No
browser-worker latency is claimed. The WASM runtime result uses V8 but runs
under Node rather than a browser tab.

## Correctness evidence

The C# adapter compares ordered outputs from Rust and the .NET generator.
Eight checked-in unfiltered golden-master inputs pass. Filter parity tests also
pass for number counts, global patterns, personalized numbers, state patterns,
and interfaces. The browser E2E tests pass for the default wizard generation
and impossible-number-filter cases.

## Reproduction

```sh
cargo build --release --manifest-path rust/siteswaps-generator/Cargo.toml
rust/siteswaps-generator/target/release/siteswaps-gen 7 8 2 13 100000
dotnet run --project Generator/Siteswaps.Generator.Benchmarks -- --quick --scenario LargeNoFilter
dotnet test Generator/Siteswaps.Generator.Test/Siteswaps.Generator.Test.csproj --filter FullyQualifiedName~RustGenerator
```

The namlit Java core benchmark can be reproduced by compiling the files in
`app/src/main/java/siteswaplib` (excluding `NamedSiteswap.java` and
`NamedSiteswaps.java`, which require AndroidX annotations) and invoking
`SiteswapGenerator` with an empty `FilterList`; use the exact workload and
warm-up/sample counts described above.
