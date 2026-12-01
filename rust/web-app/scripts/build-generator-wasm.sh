#!/usr/bin/env bash
set -euo pipefail

repo_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/../../.." && pwd)"
cargo_home="${CARGO_HOME:-${HOME}/.cargo}"
export RUSTFLAGS="${RUSTFLAGS:-} --remap-path-prefix=${repo_root}=/juggling --remap-path-prefix=${cargo_home}=/cargo"
cargo build --manifest-path "$repo_root/rust/siteswaps-generator/Cargo.toml" \
  --release --target wasm32-unknown-unknown
wasm-bindgen --target web \
  --out-dir "$repo_root/rust/web-app/public/rust" \
  --out-name siteswaps_generator \
  "$repo_root/rust/siteswaps-generator/target/wasm32-unknown-unknown/release/siteswaps_generator.wasm"
