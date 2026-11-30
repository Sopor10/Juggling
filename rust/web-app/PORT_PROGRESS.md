# Rust frontend port tracker

Scaffold baseline: Leptos CSR 0.8, leptos_router, Trunk 0.22.2. This does not
replace or edit the existing Blazor deployment yet.

| Area | Status | Notes |
| --- | --- | --- |
| Leptos + Trunk build skeleton | Built | `cargo check --target wasm32-unknown-unknown` and `trunk build --release` pass. |
| Shared shell and responsive navigation | Scaffolded | Native links, keyboard focus, 44px menu target, narrow-screen disclosure. |
| Client-side route map | Scaffolded | All 8 existing paths are registered; `/` and `/wizard` now render the generator slice. |
| PWA manifest and icons | Scaffolded | Reuses existing brand icon assets. |
| Service worker/offline/update/install | Scaffolded | Runtime asset cache, network-first navigation fallback, user-confirmed update. |
| Siteswap generator workflow | Partial | Period, club range, throw selection, generated results and detail links work through the Rust generator in a dedicated WASM worker. Search is bounded to 100 results per club count and 5 seconds per request. Juggler setup, filter editors, and Rust/C# comparison remain on the Wizard backlog. |
| Feeding workflow | Not ported | |
| Siteswap Lab | Partial | Edit a one-person pattern by beat with height increment/decrement and add/remove beat controls; collision validity updates live and links into Details. Passing editor, causal diagrams, presets, and advanced analysis controls remain unported. |
| Settings and persistence | Partial | Language preference, throw-name toggle, throw display mode, max height, pass-destination preference, and `showThrowingHands` persist under the shared `settings` localStorage key. App-update controls and localized strings are not ported. |
| Details and notation analysis | Partial | Generated links open `/details?s=...`; the route validates one-person siteswap landings and shows beat, throw height, landing beat, and object count. Passing notation and animation are not ported. |
| Causal diagram editor | Not ported | |
| Transition graph | Not ported | |
| Localization (English/German) | Not ported | |
| Accessibility and mobile parity | Browser-checked for generator/details/settings/lab slices | Playwright Chromium at 390×844 verified inline help disclosure and `aria-expanded`, tapped the throw 0 chip (`aria-pressed` false → true → false, 59.2×44 CSS px), generated 300 patterns, opened a five-beat detail analysis, preserved settings through reload, and tapped a Siteswap Lab throw control (44×44 CSS px); Lab collision/add-beat interaction passed with no browser errors. Regression is `e2e/generator-mobile.cjs`. |
| Deployment/CI cutover | Not ported | Existing Blazor deployment remains the production path. |
