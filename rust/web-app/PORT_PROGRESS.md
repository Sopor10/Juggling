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
| Siteswap generator workflow | Partial | Period, 2–20 jugglers, club range, settings-driven throw ceiling/selection, required throw occurrence filter, shareable query-string state, generated results and detail links run through the Rust generator in a dedicated WASM worker. Multi-juggler results enforce local validity for each juggler. Search is bounded to 100 results per club count and 5 seconds per request. Nested filter-tree editing, results-stage parity, cancellation/cache, and comparison against a second Rust build remain. |
| Feeding workflow | Partial | Rust Feeding page validates a two-person feeder siteswap, shows landing beats, lets the user assign each odd-height pass to B1/B2, and previews counts/throws for the three-person feed. Fedee siteswap generation, interface-aware selection, rotation and full combination diagram remain. |
| Siteswap Lab | Partial | Edit a one-person pattern by beat with height increment/decrement and add/remove beat controls; collision validity updates live and links into Details. Passing editor, causal diagrams, presets, and advanced analysis controls remain unported. |
| Settings and persistence | Partial | Language preference, throw-name toggle, throw display mode, max height, pass-destination preference, and `showThrowingHands` persist under the shared `settings` localStorage key. App-update controls and localized strings are not ported. |
| Details and notation analysis | Partial | Generated links open `/details?s=...`; the route validates one-person siteswap landings and shows beat, throw height, landing beat, and object count. Passing notation and animation are not ported. |
| Causal diagram editor | Partial | Uses the Rust domain builder to render a validated asynchronous siteswap as a causal SVG diagram with throw nodes and causal edges. Direct notation entry validates live; beat controls edit throw heights by one full period to preserve the landing beat and reject invalid edits. 390×844 Playwright E2E verifies rendering, a valid edit, invalid notation feedback, and 44×44 CSS px touch controls. Juggler setup, draggable node/edge editing, presets, synchronization, and JIF import/export remain. |
| Transition graph | Partial | Accepts up to 8 valid siteswaps, calculates directed pairwise transitions through depth 3 with the Rust domain calculator, and renders an SVG graph plus an accessible ordered list. Browser E2E checks two nodes/six edges and invalid-input feedback at 390×844. C# supports depth 5 and up to 16 patterns; remaining parity and query-state restoration are open. |
| Localization (English/German) | Not ported | |
| Accessibility and mobile parity | Browser-checked for current slices | Playwright Chromium at 390×844 verified inline help disclosure and `aria-expanded`, generator filters and URL state, generated result/details navigation, persisted Settings, Siteswap Lab touch editing, Feeding partner assignment, causal diagram editing, transition graph validation, and no browser errors. Diagram edit controls are 44×44 CSS px and were scrolled into the visible mobile viewport before tapping. Regression is split across `e2e/generator-mobile.cjs`, `e2e/diagram-editor.cjs`, and `e2e/transition-graph.cjs`. |
| Deployment/CI cutover | Not ported | Existing Blazor deployment remains the production path. |
