# Architecture Constraints

## Technical Constraints

| Constraint | Description | Rationale |
|------------|-------------|-----------|
| **.NET 9** | Platform and runtime | Modern C# features, performance, cross-platform support |
| **Blazor WebAssembly** | Web UI technology | Run .NET in browser, share code between server and client |

## Conventions

| Area | Convention |
|------|------------|
| **Code Style** | C# standard conventions, nullable reference types enabled |
| **Testing** | NUnit on Microsoft Testing Platform, with Playwright for browser tests |
| **Documentation** | arc42 for architecture, inline for code details |

