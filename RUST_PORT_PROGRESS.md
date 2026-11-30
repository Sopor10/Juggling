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
| Siteswap domain model, notation, transitions, orbits | Not started | `Siteswap.Details` and related model code. |
| Generator, filters, state graphs | Partial | Rust siteswaps generator and filter contract exist; state/transition graph generation remains to audit and port. |
| Filter DSL parser and AST | Partial | New dependency-free Rust AST/parser is in progress with precedence, whitespace, primitive, and error tests; semantic validation and generator compilation remain. |
| Causal diagrams and editor model | Not started | Includes geometry, editing interactions, and rendering. |
| Browser UI and navigation | Not started | Current UI is Blazor/Razor; Rust UI framework and migration plan pending inventory. |
| Feeding and passing workflows | Not started | Includes local results and interface compatibility. |
| MCP server and tool protocol | Not started | Current server is .NET. |
| Persistence, settings, URL state, PWA | Not started | Inventory needed across app and browser assets. |
| Test suite and golden-master parity | Partial | Generator parity exists; rest remains .NET-only. |
| Build, CI, packaging, deployment | Not started | Replace .NET toolchain and deployment only after Rust app covers current behavior. |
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

- `rust/siteswaps-domain`: foundational domain value types and cyclic arrays
  (implementation delegated; not yet reviewed or accepted).
- `rust/web-app`: Leptos/Trunk shell with route placeholders and PWA groundwork
  (implementation delegated; route behavior remains unported).
- `rust/siteswaps-mcp`: rmcp/Axum server scaffold and initial generator tool
  (implementation delegated; remaining tools/resources/prompts/DSL remain).
- `rust/siteswaps-filter-dsl`: standalone recursive-descent parser and typed AST
  added by the primary agent; validator and filter compiler remain.

## Work log

- 2026-11-30: Set the full-port goal; started a 15-minute heartbeat process;
  completed independent architecture audits for domain, UI, and MCP/operations;
  delegated the first three isolated Rust implementation slices. Added the first
  dependency-free Filter DSL parser crate; its five focused tests pass.
