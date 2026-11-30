# Rust web frontend scaffold

This standalone Leptos CSR app is a first Rust replacement shell for the existing
Blazor WebAssembly UI. It deliberately keeps its own manifest and build config;
it does not modify the repository root Cargo configuration or the Blazor app.

## Build and run

Install the WASM target and Trunk, then run:

```sh
rustup target add wasm32-unknown-unknown
cargo install trunk --version 0.22.2 --locked
cd rust/web-app
trunk serve --open
```

The wizard uses the Rust generator in a dedicated Web Worker. Its checked-in
WASM bindings in `public/rust` are generated from `rust/siteswaps-generator`;
refresh them after changing the generator:

```sh
cargo install wasm-bindgen-cli --version 0.2.100 --locked
bash rust/web-app/scripts/build-generator-wasm.sh
```

CI regenerates these files and checks for a clean diff before building the web
app, so a stale checked-in generator binary fails validation.

Create static deployment output with `trunk build --release`. The host must
rewrite application routes to `index.html` so direct navigation to a client-side
route works. Update `Trunk.toml` `public_url` and `manifest.json` scope/start URL
when deploying below a path prefix.

Run the mobile browser regression after building the release bundle:

```sh
npm ci
npx playwright install chromium
python3 e2e/serve-spa.py
# In another terminal:
npm run test:e2e
```

The app shell includes responsive accessible navigation, route handling,
manifest/icons, an offline cache-first static asset service worker with
network-first navigation, update confirmation, and install-prompt UI.
Increment `CACHE_NAME` in `public/sw.js` when changing static asset caching so
the new worker removes stale cache entries on activation.

## Port status

The `/` and `/wizard` routes include the initial generator workflow, `/details`
shows one-person pattern analysis, `/Settings` persists core preferences, and
`/siteswap-lab` edits a basic one-person pattern. Other routes remain visibly
marked placeholders, and the migrated slices do not yet include all existing
Blazor behavior. See `../PORT_PROGRESS.md` for the application-wide tracker.
