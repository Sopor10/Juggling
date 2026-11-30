# Rust generator package

The Rust crate contains the siteswap backtracker, wizard filter predicates, a
native CLI used by the C# golden-master tests, and the WASM entry point used by
the Blazor UI.

## Toolchain

Install stable Rust and the browser target, then install the matching
`wasm-bindgen` CLI version from `Cargo.toml`:

```sh
rustup toolchain install stable
rustup target add wasm32-unknown-unknown
cargo install wasm-bindgen-cli --version 0.2.100 --locked
```

## Build the browser asset

```sh
cargo build --release --target wasm32-unknown-unknown --manifest-path rust/siteswaps-generator/Cargo.toml
wasm-bindgen --target web --out-dir Generator/Siteswaps.Generator/wwwroot/rust --out-name siteswaps_generator rust/siteswaps-generator/target/wasm32-unknown-unknown/release/siteswaps_generator.wasm
```

The generated JS glue and `.wasm` file are checked in under the Generator
Razor class library's `wwwroot/rust` directory so normal .NET builds do not
need Rust installed.

## Native golden-master adapter

```sh
cargo build --release --manifest-path rust/siteswaps-generator/Cargo.toml
dotnet test Generator/Siteswaps.Generator.Test/Siteswaps.Generator.Test.csproj --filter FullyQualifiedName~RustGenerator
```
