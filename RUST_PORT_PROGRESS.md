# Full Rust port progress

## Goal

Replace the complete C#/.NET Juggling application with a Rust implementation,
including domain and generator logic, every user-facing UI flow, the MCP server,
tests, and the build/deployment path. Keep the current .NET implementation as a
behavioral reference until each Rust replacement has parity evidence. The port
is complete only when supported user workflows run without a .NET runtime or
C# application code.

## Starting point

- Current branch: `rust-generator-experiment`, based on `origin/main`.
- Existing siteswaps generator is ported to Rust with native CLI and WASM.
- Blazor calls Rust WASM, offers a C#/Rust engine switch, and computes both generators concurrently in a side-by-side comparison mode. The broader UI remains C#/Razor while the standalone Rust UI gains parity.
- Existing .NET test suites and GitHub workflows remain the behavioral and CI
  reference.
- PR #1356 is open for the generator port and comparison UI; the broader Rust
  application port extends beyond that PR's current title and scope.

## Progress checklist

| Area | Status | Notes |
| --- | --- | --- |
| Repository architecture inventory | Complete | 341 C# files, 74 Razor files, 96 test files; 8 routes, MCP surface and deployment mapped. |
| Siteswap domain model, notation, transitions, orbits | Partial | Foundational values, canonical rotation, orbit generation, StateGraph, Transition primitives, inter-siteswap search, vanilla/passing diagram generation, and JIF mapping exist. Full JIF causal-diagram import now matches C# fixtures for vanilla 531 and the three-person Passing pattern. 56 Rust domain tests pass. |
| Generator, filters, state graphs | Partial | Rust siteswaps generator, filter contract, DSL compiler, and state graph foundations exist; parity and remaining graph/filter cases remain. |
| Filter DSL parser and AST | Partial | Rust AST/parser, function registry, semantic validation, and generator filter compilation are implemented and connected to MCP GenerateSiteswaps. |
| Causal diagrams and editor model | Partial | Core diagrams, standard/passing builders, full DiagramSet JIF export, and a JIF-to-causal-diagram importer for complete documents with jugglers, limbs, and positive whole-number throws are ported; C# 531 and three-person Passing snapshots are parity-tested. The Rust editor still imports JIF descriptions only for vanilla patterns and does not display arbitrary imported diagrams. Fractional durations, prop animation metadata, malformed references, full multi-juggler editing, drag/presets, malformed HighJack `588825`, and exact .NET decimal precision remain parity gaps. |
| Browser UI and navigation | Partial | Leptos maps all eight paths; Wizard, Details, Settings, Siteswap Lab, Feeding, causal editor, and transition graph have functional slices, with current-route English/German localization. Details now shows each juggler's local pattern and average with query-controlled 44×44 juggler controls. A recursive visual DSL builder composes nested AND/OR groups and NOT predicates. Ten phone-width Playwright flows cover generation, filters, multi-juggler Details, Feeding, Lab, diagram, graph, localization, PWA, and animation. Full workflow parity remains. |
| Feeding and passing workflows | Partial | Siteswap Lab supports throw/beat editing and collision feedback; Feeding validates feeder landings, assigns odd passes to two partners, and previews three-person feeds. Basic fedee generation via interface filters and a static combined causal diagram via PassingDiagramBuilder are implemented. C# starting-club simulation is ported; feeder rotation shifts throw and partner assignments together and invalidates generated results. C# `78627` club counts and `756 -> 567 -> 756` rotation semantics are tested. User selection among interface options and animated Passist view remain. |
| MCP server and tool protocol | Partial | rmcp/Axum matches all 13 tools, 204 resources, six prompts, JSON text result format, no outputSchema, and stateless HTTP behavior; the non-root Docker image builds locally and in PR CI. Production publishing/cutover remains. 29 MCP tests pass. |
| Persistence, settings, URL state, PWA | Partial | Rust Settings persists preferences under the existing `settings` localStorage key; share URLs support nested DSL expressions and transition graphs. Settings exposes update checks/install confirmation, the PWA has install/update controls, and a mobile offline E2E confirms deep-link reload and Rust generation after assets are cached; complete lifecycle parity remains. |
| Test suite and golden-master parity | Partial | 8 C# golden-master generator cases and filter parity pass; domain/MCP/DSL/web-app have 56/29/12/22 Rust tests; ten mobile E2E flows cover generation/filter DSL and recursive visual builder, multi-juggler Details, Settings, Lab, Feeding rotation and starting-club parity, direct diagram editing/JIF, transition graph, localization, PWA controls/offline, and Details animation. Remaining workflow parity suites are needed. |
| Build, CI, packaging, deployment | Partial | Rust CI checks formatting/tests, WASM app and now builds a pinned non-root Rust MCP container. Local container build and MCP initialize request succeed. Production Pages, preview deployment, and MCP publishing/cutover still use .NET. |
| Performance and correctness reports | Partial | Native/.NET, Node WASM, and real Chromium worker/UI measurements are documented; warm browser worker p50 is 5.8 ms for 8,946 outputs. A controlled end-to-end C# browser comparison is unavailable, so the 200% browser gain is not formally proven. |

## Inventory details

- `Siteswap.Details`: 46 authored C# files, 16 relevant test files; core values,
  notation, cyclic arrays, transitions, state graphs, orbits, causal diagrams,
  JIF adapters and editor integration. MoreLinq is the only direct runtime
  package dependency called out by the audit.
- Browser UI: 8 routes and 63 app/shared Razor components, plus JavaScript
  interop for browser history, local storage, clipboard, pointer/touch editing,
  visualization, install/update, and offline behavior.
- MCP: HTTP transport with 12+ tools, resources, six prompts, and a Pidgin-based
  filter DSL. It consumes generator and domain behavior. Current implementation
  is ASP.NET Core/.NET 11.
- Operations: .NET Aspire AppHost, Docker MCP image, GitHub Pages/PR preview,
  service worker, and .NET-based CI all need Rust replacements.

## Active slices

- `rust/siteswaps-domain`: foundational domain values, state-graph primitives,
  inter-siteswap transition search, causal diagram values, standard siteswap
  diagram generation, and vanilla JIF mapping are implemented; passing diagrams
  and UI rendering/editing remain.
- `rust/web-app`: Leptos/Trunk shell with route placeholders and PWA groundwork
  (implementation delegated; route behavior remains unported).
- `rust/siteswaps-mcp`: rmcp/Axum transport, 204 resources, six prompts,
  resource access, GenerateSiteswaps with DSL, ValidateSiteswap, and
  GetLocalSiteswap, AnalyzeSiteswap, NormalizeSiteswap, CalculateTransitions,
  GenerateStateGraph, GenerateCausalDiagram, GenerateTransitionGraph,
  SimulateThrow, SwapPositions, ListAllResources, and GetResource are
  implemented; verify full protocol parity and deployment.
- `rust/siteswaps-filter-dsl`: standalone recursive-descent parser and typed AST
  plus function registry, validation, and compilation to the Rust generator's
  filter tree, added by the primary agent and used by MCP GenerateSiteswaps.

## Work log

- 2026-11-30: Set the full-port goal; started a 15-minute heartbeat process;
  completed independent architecture audits for domain, UI, and MCP/operations;
  delegated the first three isolated Rust implementation slices. Added the
  Filter DSL parser/validator/compiler (12 focused tests pass). Domain agent
  ported core values and state graph primitives; MCP agent added 204 resources,
  six prompts, and generator/filter integration; UI agent scaffolded the eight
  route shell and PWA. Added MCP validation and local-siteswap tools; domain
  (53 tests), MCP (27 tests), filter DSL (12 tests), generator build, and the
  Leptos WASM check, Trunk release build, and mobile browser E2E pass. Added a PR CI job for Rust
  crates. Implemented canonical rotation, core causal diagram/standard diagram
  generation, full vanilla/passing JIF mapping and prop permutations, and more
  MCP tools. The invalid C# HighJack fixture `588825` still cannot pass Rust's
  validated Siteswap constructor, and f64 timestamps may differ from decimal.
  MCP live audit confirms all resource metadata/content and tool/prompt contracts;
  the Rust server is stateless like .NET, with only additive rmcp response fields.
  Re-ran the C# golden-master adapter: all 8 generator cases and the filter
  parity case pass. The 390px mobile browser test now covers the Rust worker,
  generated Details links, persisted Settings, and Lab editing/validity. Local
  validation on commit `101d7f63` passes: C# generator parity 9/9, domain 53,
  MCP 27, DSL 12, CSharpier, all Rust format checks, and `git diff --check`.
  Full route parity and deployment cutover remain; PR validation is running.
- 2026-12-01: Fixed PR Rust CI setup by supplying the required `toolchain: stable`
  input to the SHA-pinned rust-toolchain action. The prior Rust job had failed
  before compilation because that input was missing. Expanded Leptos UI slices:
  Wizard now supports 2–20 jugglers, local-validity filtering, required throw
  counts and URL state; Feeding supports partner assignment and feed preview;
  diagram editor renders/edits a causal SVG; transition graph calculates
  pairwise transitions and renders SVG plus an accessible list. Added mobile
  E2E coverage at 390×844 for these flows, all locally passing with no browser
  errors. Current Rust web-app tests pass 12/12; WASM check, Trunk release build, and all five mobile E2E flows pass. Transition graph matches C# limits of depth 5 and 16 siteswaps, with query restoration. Production and MCP deployment remain .NET.
- 2026-12-01: Added a multi-stage Rust MCP Dockerfile, non-root runtime, repository
  build context, and container run instructions. Local Docker image build succeeds
  and a Streamable HTTP `initialize` request succeeds against the running image.
  PR validation now builds the MCP image as well as running Rust crate tests.

- 2026-12-01: Added shared English/German localization for the current Rust UI routes and a language round-trip mobile E2E. Fixed the worker bridge module path, refreshed the checked-in WASM generator artifact, and added MCP Docker image validation to CI. Rust tests, WASM check, Trunk release build, four mobile E2Es, and 9 C#-to-Rust parity tests pass locally. PR #1356 now documents the side-by-side browser comparison, current performance evidence, and parity limits; CI for `d1440a06` is running.

- 2026-12-01: Extended the Rust transition graph to 16 inputs/depth 5 with query
  restoration. Feeding now generates B1/B2 local patterns via interface filters;
  the diagram editor exports vanilla JIF for 1–6 jugglers and imports patterns
  from vanilla JIF descriptions; the domain also imports complete whole-duration
  JIF diagrams. Rust web-app tests pass 9/9 and the four 390×844
  Playwright flows pass, including fedee output, JIF round-trip, graph URL reload,
  and localization.

- 2026-12-01: The Rust Wizard now accepts validated nested boolean filter DSL
  expressions in share URLs. Settings exposes service-worker update checking and
  confirmed install actions; mobile E2E covers install/update interactions. A real
  Chromium run measures the warm worker at 5.8 ms median for 8,946 outputs and a
  separate Wizard path at 61.8 ms for 122 rendered rows; the report explicitly
  avoids claiming a controlled 200% browser gain over the unlike native .NET path.

- 2026-12-01: Feeding now renders the combined three-person causal diagram, the
  Siteswap Lab has a live-validating two-person passing editor, and the Rust MCP
  response contract matches C# JSON-text tool results without outputSchema. MCP
  tests pass 29/29; web-app tests pass 15/15; all six mobile E2Es pass locally.

- 2026-12-01: Details now renders accessible SVG object-flight animation with
  Play/Pause, step, restart, and keyboard-operable timeline. Offline PWA E2E
  verifies cached route reload and generator use. Rust web-app tests pass 17/17;
  eight 390×844 mobile E2Es cover these features alongside prior workflows.
- 2026-12-01: Added a mobile-sized visual filter builder for one or two supported
  function predicates with per-predicate NOT and an AND/OR join. It writes the
  editable DSL field, so submit validation and existing `filter` URL sharing are
  reused. Added argument serialization coverage and a standalone 390×844 E2E at
  `rust/web-app/e2e/filter-builder-mobile.cjs`, passing touch hit-area, overflow,
  generated filter, and URL persistence checks. Rust web-app tests pass 18/18 and
  the Trunk release build succeeds. Added it to the consolidated E2E command.
- 2026-12-01: Rust Settings now exposes the persisted throwing-hand preference,
  and Details adds alternating right/left labels when it is enabled. The phone
  E2E checks the preference survives a save/reload and changes the rendered
  detail rows. The causal diagram editor now selects a beat and accepts direct
  throw heights from 0 to z, updating only when the Siteswap remains valid. Its
  mobile E2E covers successful digit and `a` edits, a rejected collision, and
  retains JIF import/export checks. The visual filter builder now supports
  nested AND/OR groups and NOT predicates. The causal editor page was split into
  smaller helpers after SonarCloud flagged its complexity. Rust formatting, all
  crate tests (53 domain, 29 MCP, 12 DSL, 19 web-app), WASM check, Trunk release
  build, and all nine 390×844 mobile E2E flows pass locally. The full application remains partial;
  see the parity gaps above.
- 2026-12-01: Added a Rust JIF causal mapper for complete documents with jugglers,
  limbs, repetitions, whole-number durations, and causal arrows. It matches C#
  snapshots for 531 and the three-person Passing diagram; unsupported fractional
  durations and malformed references remain documented. Details now shows each
  juggler's local notation and object average for `n=1..20`, with mobile links to
  change the count. The diagram page's extracted helpers now bundle related
  signals to satisfy Sonar complexity and argument-count limits. Settings hand
  preference, recursive visual filter editing, JIF import domain mapping, and
  multi-juggler Details are covered by 56 domain and 20 web-app tests. All 10
  phone-width Playwright flows, Rust formatting/WASM/Trunk checks, 9 C#-to-Rust
  generator parity tests, and `git diff --check` pass locally. CI workflow now
  installs pinned prebuilt WASM tools; its browser E2E runs against the committed
  WASM artifact because WASM codegen bytes differ across hosts.
- 2026-12-01: Ported the C# `StartingClubDistribution.ForJuggler` simulation to
  Rust and show the computed left/right start clubs for feeder A and both
  fedees. The C# `78627` golden (2/2 clubs for juggler 0, 1/1 for juggler 1)
  passes. The 390×844 generator/Feeding E2E verifies all three displayed
  distributions (`A` 1/2, `B1` 1/1, `B2` 2/1 for `756`) alongside fedee
  generation and the combined diagram. Web-app tests passed 21/21, and all ten
  390×844 Playwright flows passed together. Selecting among interface options
  and animated Passist remained.
- 2026-12-01: Feeding now rotates feeder throws and their B1/B2 assignments
  together, clears generated patterns, and supports reverse rotation. This
  follows C# `FeedSiteswapRotation` indexing (`756` becomes `567` at +1); a
  focused 390×844 mobile E2E checks 44×44 controls, assignment alignment, and
  result invalidation. The Rust web-app suite passes 22/22 and all ten 390×844
  mobile E2E flows pass together.
