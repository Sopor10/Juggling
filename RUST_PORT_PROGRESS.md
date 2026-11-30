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
- Blazor currently calls Rust WASM, can still select the .NET generator, and has
  a comparison mode. The rest of the UI remains C#/Razor.
- Existing .NET test suites and GitHub workflows remain the behavioral and CI
  reference.
- PR #1356 is open for the generator port and comparison UI; the broader Rust
  application port extends beyond that PR's current title and scope.

## Progress checklist

| Area | Status | Notes |
| --- | --- | --- |
| Repository architecture inventory | Complete | 341 C# files, 74 Razor files, 96 test files; 8 routes, MCP surface and deployment mapped. |
| Siteswap domain model, notation, transitions, orbits | Partial | Foundational values, canonical rotation, orbit generation, StateGraph, Transition primitives, inter-siteswap search, vanilla/passing diagram generation, and JIF vanilla mapping exist. 51 Rust domain tests pass. |
| Generator, filters, state graphs | Partial | Rust siteswaps generator, filter contract, DSL compiler, and state graph foundations exist; parity and remaining graph/filter cases remain. |
| Filter DSL parser and AST | Partial | Rust AST/parser, function registry, semantic validation, and generator filter compilation are implemented and connected to MCP GenerateSiteswaps. |
| Causal diagrams and editor model | Partial | Core causal diagrams, standard/passing diagram builders, and vanilla JIF JSON mapping with unknown-field preservation are ported; passing JIF permutation expansion, SVG rendering, and editor interactions remain. |
| Browser UI and navigation | Partial | Leptos maps all eight paths; initial generator, Details analysis, and Settings flows now work. Wizard parity and Feeding, Siteswap Lab, causal editor, transition graph, and localization remain. |
| Feeding and passing workflows | Not started | Includes local results and interface compatibility. |
| MCP server and tool protocol | Partial | rmcp/Axum transport, all 13 known tools, static resources, and six prompts are ported; verify exact resource/prompt parity and HTTP deployment remains. 27 MCP tests pass. |
| Persistence, settings, URL state, PWA | Partial | Rust Settings persists preferences under the existing `settings` localStorage key; URL compatibility, install/update, offline behavior, and parity remain. |
| Test suite and golden-master parity | Partial | 8 C# golden-master generator cases and filter parity pass; domain/MCP/DSL have 51/27/12 Rust tests; mobile E2E covers generator, Details, and Settings. Remaining workflows still need parity suites. |
| Build, CI, packaging, deployment | Partial | Rust CI now checks formatting/tests for generator, DSL, domain, MCP and WASM app; production Pages and preview deployment still use .NET. |
| Performance and correctness reports | Partial | Generator benchmark report exists; broaden per subsystem and end-to-end UI. |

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
  (51 tests), MCP (27 tests), filter DSL (12 tests), generator build, and the
  Leptos WASM check, Trunk release build, and mobile browser E2E pass. Added a PR CI job for Rust
  crates. Implemented canonical rotation, core causal diagram/standard diagram
  generation, vanilla JIF mapping, passing diagram builder, and more MCP tools.
  Re-ran the C# golden-master adapter: all 8 generator cases and the filter
  parity case pass. The 390px mobile browser test now covers the Rust worker,
  generated Details links, and persisted Settings. Full route parity and
  deployment cutover remain.
