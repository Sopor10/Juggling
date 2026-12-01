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
impossible number filter during validation. Some earlier direct long-result
list experiments crashed Chromium while available memory was under 1 GiB. A
later dedicated worker timing, recorded below, succeeded; it times worker output
without rendering all 8,946 patterns as DOM nodes. The earlier WASM runtime
measurement uses V8 under Node, rather than a browser tab.

## Real-browser measurements (Chromium)

A Playwright run on 2026-12-01 measured the built release app in headless
Chromium 159.0.8154.6 on this Linux x86_64 VM (Rust 1.100.1, Node 22.22.2).
It used the same `LargeNoFilter` request and verified 8,946 outputs on every
sample. The warm worker measurement called the app's `rustInterop.generate`
path, so each timed sample includes `postMessage`, the Rust worker call, JSON
parsing in the worker, structured cloning of all returned integer rows, and the
response message. One initial call initialized/compiled the worker and took
33.1 ms. Across 11 subsequent calls, the median round trip was **5.8 ms**,
with a range of **4.7–7.3 ms**.

The full Rust Wizard was also timed separately with its default inputs. Across
five runs it generated and rendered 122 patterns in a median of **61.8 ms**
(range **57.9–77.9 ms**). This is an end-to-end UI measurement, but it is a
different, much smaller result set and must not be compared directly with the
8,946-pattern generator microbenchmark.

The browser worker's 5.8 ms and the .NET QuickBench's 32.8 ms give an
illustrative 5.7x elapsed-time ratio for this input. This is not a controlled
Rust-versus-C# browser comparison: the .NET result is a native generator
benchmark that materializes .NET `Siteswap` objects, while the browser call
runs in Chromium and returns serialized integer rows through a worker. There is
no C# generator executing in the same browser runtime for a like-for-like
comparison. Therefore the result confirms low single-digit millisecond warm
Rust worker latency in Chromium, but does not establish a formal end-to-end
200% browser speedup over C#. Worker startup/compilation is also visible in the
first-call 33.1 ms and is excluded from the warm median.

For reproduction, run `trunk build --release` in `rust/web-app`, start
`python3 e2e/serve-spa.py`, then use Playwright to open `/` and call the worker
interop with this request 12 times (discard the first call):

```js
const times = await page.evaluate(async () => {
  const { generate } = await import(new URL('/public/rust/rustInterop.js', location.href).href);
  const request = JSON.stringify({ config: {
    period: 7, balls: 8, min: 2, max: 13, limit: 100000, timeoutMs: 15000
  } });
  const samples = [];
  for (let i = 0; i < 12; i++) {
    const start = performance.now();
    const rows = await generate(request, `sample-${i}`);
    samples.push({ elapsedMs: performance.now() - start, count: rows.length });
  }
  return samples;
});
if (times.some(sample => sample.count !== 8946)) throw new Error('unexpected result count');
// Discard times[0], sort the remaining 11 elapsedMs values, and report the middle value.
```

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
