FROM rust:1.100.1-slim-bookworm AS build
WORKDIR /src

COPY rust/siteswaps-generator ./rust/siteswaps-generator
COPY rust/siteswaps-filter-dsl ./rust/siteswaps-filter-dsl
COPY rust/siteswaps-domain ./rust/siteswaps-domain
COPY rust/siteswaps-mcp ./rust/siteswaps-mcp

RUN cargo build --locked --release --manifest-path rust/siteswaps-mcp/Cargo.toml

FROM debian:bookworm-slim AS runtime
RUN useradd --system --uid 10001 --create-home app
COPY --from=build /src/rust/siteswaps-mcp/target/release/siteswaps-mcp /usr/local/bin/siteswaps-mcp
USER 10001
ENV SITESWAPS_MCP_BIND=0.0.0.0:8000
EXPOSE 8000
ENTRYPOINT ["/usr/local/bin/siteswaps-mcp"]
