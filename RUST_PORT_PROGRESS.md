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
| Siteswap domain model, notation, transitions, orbits | Partial | Foundational values, canonical rotation, orbit generation, StateGraph, Transition primitives, inter-siteswap search, and causal diagram generation exist; diagram rendering remains. 49 Rust domain tests pass. |
| Generator, filters, state graphs | Partial | Rust siteswaps generator, filter contract, DSL compiler, and state graph foundations exist; parity and remaining graph/filter cases remain. |
| Filter DSL parser and AST | Partial | Rust AST/parser, function registry, semantic validation, and generator filter compilation are implemented and connected to MCP GenerateSiteswaps. |
| Causal diagrams and editor model | Partial | Core causal diagram values, standard siteswap diagram building, and vanilla JIF JSON mapping with unknown-field preservation are ported; passing diagrams, SVG rendering, and editor interactions remain. |
| Browser UI and navigation | Partial | New Leptos/Trunk shell has eight route placeholders and PWA groundwork; route behavior remains unported. |
| Feeding and passing workflows | Not started | Includes local results and interface compatibility. |
| MCP server and tool protocol | Partial | rmcp/Axum transport, static resources/prompts, resource tools, GenerateSiteswaps+DSL, ValidateSiteswap, GetLocalSiteswap, AnalyzeSiteswap, NormalizeSiteswap, CalculateTransitions, GenerateStateGraph, and GenerateCausalDiagram are ported; additional application tools remain. 21 MCP tests pass. |
| Persistence, settings, URL state, PWA | Not started | Inventory needed across app and browser assets. |
| Test suite and golden-master parity | Partial | 8 C# golden-master generator cases pass against the Rust CLI; domain and MCP currently have 47/21 Rust tests; remaining workflows still need parity suites. |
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
  GenerateStateGraph, and GenerateCausalDiagram are implemented; remaining
  application tools continue.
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
  (49 tests), MCP (21 tests), filter DSL (12 tests), generator build, and the
  Leptos WASM check and Trunk release build pass. Added a PR CI job for Rust
  crates. Implemented canonical rotation, core causal diagram/standard diagram
  generation, vanilla JIF mapping, and two more MCP tools. Functional route
  parity and deployment cutover remain. Re-ran the C# golden-master adapter:
  all 8 generator parity cases pass.
