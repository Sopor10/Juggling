# Rust MCP server (port in progress)

This crate begins the replacement for `Siteswaps.Mcp.Server`. It exposes the existing Rust generator over the official Rust MCP SDK (`rmcp`) and Streamable HTTP on `/mcp`.

## Run

```sh
cargo run --manifest-path rust/siteswaps-mcp/Cargo.toml
```

The default bind address is `127.0.0.1:8000`. Set `SITESWAPS_MCP_BIND` to change it, for example `0.0.0.0:8000` in a container.

## Container

Build from the repository root and run the stateless Streamable HTTP service:

```sh
docker build -f rust/siteswaps-mcp/Dockerfile -t siteswaps-mcp:local .
docker run --rm -p 8000:8000 siteswaps-mcp:local
```

## Ported MCP surface

- Tool calls preserve the C# wire contract: `ToolResult` objects and generated pattern lists are JSON-serialized into a text content block. The Rust service omits `structuredContent` and `outputSchema`, matching the current .NET server.

- HTTP Streamable transport and initialize lifecycle.
- `GenerateSiteswaps` with the .NET tool's parameter names and defaults. It supports the filter DSL, result limit and timeout, and formats heights 10–35 as `a`–`z`.

The MCP `GenerateSiteswaps` endpoint parses, validates and compiles the Filter DSL into the generator request. Functions that depend on juggler count (`pattern` and `passes`) require `numberOfJugglers`; DSL parse, validation and compile errors return MCP invalid-params errors. Omitting the filter retains the original unfiltered generator path.

The server also lists and reads all 204 static text resources from the .NET MCP server and implements its six prompt templates. `ListAllResources` and `GetResource` provide matching resource access tools. Four file-backed external article tools are still absent: their referenced `.txt` assets are not present in this checkout.

## Verify

```sh
cargo fmt --manifest-path rust/siteswaps-mcp/Cargo.toml -- --check
cargo test --manifest-path rust/siteswaps-mcp/Cargo.toml
```
