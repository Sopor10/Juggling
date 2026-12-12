# Bombadil UI exploration

This runs Bombadil against the real Blazor WebAssembly app started by Aspire.
Only the Bombadil runner and a small HTTP proxy use Docker, so the setup works
on Windows, macOS, and Linux with Docker Desktop / Docker Engine.

Start the app in one terminal from the repository root:

```powershell
dotnet workload restore Juggling.AppHost/Juggling.AppHost.csproj
aspire run
```

In a second terminal, start the proxy:

```powershell
$repo = (Get-Location).Path
docker run --rm --name bombadil-proxy --add-host=host.docker.internal:host-gateway --env UPSTREAM_URL=http://host.docker.internal:7021 --mount "type=bind,source=$repo/bombadil/nginx.conf,target=/etc/nginx/templates/default.conf.template,readonly" nginx@sha256:15306c4d74667b1bc983f3683fd35331b2eceb1325c860df6905b568b3a0ebbb
```

For GitHub Actions, the same config is mounted at nginx's template directory
and Aspire's discovered HTTP endpoint is supplied as `UPSTREAM_URL`; this
allows Aspire to choose its port without hard-coding it in the workflow.

In a third terminal, run Bombadil:

```powershell
$repo = (Get-Location).Path
docker run --rm --network container:bombadil-proxy --mount "type=bind,source=$repo/bombadil,target=/tests" antithesishq/bombadil@sha256:e9c12dd57a2e06f3d4f920b848c74cdbb7eb9faaedd7ca334462aecd22d80260 browser test --headless --no-sandbox http://localhost/wizard /tests/specification.ts --time-limit=2m --output-path=/tests/output/trace --exit-on-violation --output-path-overwrite
```

The proxy lets Chromium use the secure `localhost` browser context required by
Blazor WebAssembly's cryptography APIs while forwarding requests to Aspire's
HTTP endpoint. Aspire's default endpoint is `http://localhost:7021`; adjust
`bombadil/nginx.conf` if it reports another port. The explicit `host-gateway`
mapping and PowerShell `--mount` paths work with Docker Desktop on Windows and
current Docker Engine on Linux. Container images are pinned by digest for
repeatable runs.

The specification includes Bombadil's default browser actions and properties,
and keeps a wait action available until visible page content has rendered. Its
custom properties cover rendered content and interactions, accessible names,
tab and radio selection, unique document IDs, valid ARIA ID references,
expanded/pressed states, form constraints, focus staying within visible
content, captured console details, and bounded time for initial content to
appear.
They use common document and ARIA semantics rather than application-specific
classes. See [FOUND_ISSUES.md](FOUND_ISSUES.md) for issues found and fixes.

Verified locally on 2026-12-12 with the pinned image: a 90-second full-app
desktop exploration and a 90-second 360×800 mobile exploration both reached
their time limits without property violations. Earlier mobile exploration once
hit an intermittent driver timeout; three later mobile runs did not reproduce
it, and none logged an application console error or uncaught exception.

## Regression checks

The E2E project hosts its own WebAssembly test server, so these checks do not
need Aspire or the Docker proxy:

```powershell
dotnet test Siteswaps.Test --no-restore
dotnet test Generator/Siteswaps.Generator.Test --no-restore
dotnet test Siteswaps.E2ETests --no-restore
```

Test artifacts are written to `bombadil/output/`. Set `--time-limit` to change
the default two-minute run. Stop the proxy with `docker stop bombadil-proxy`.
The [daily GitHub Action](../.github/workflows/daily-bombadil.yml) runs a
15-minute desktop exploration at 03:00 UTC and uploads only the Bombadil trace
when Bombadil reports property violations. This works even though violations
do not fail the workflow. Traces are retained for 10 days. It can also be
started manually from the Actions tab.

Run the same properties at a phone-sized viewport by adding
`--width=360 --height=800` and using a separate trace path such as
`/tests/output/mobile-trace`.

For focused exploration of Siteswap Lab, start at its route and constrain
navigation to that route so random links do not spend the run elsewhere:

```powershell
$repo = (Get-Location).Path
docker run --rm --network container:bombadil-proxy --mount "type=bind,source=$repo/bombadil,target=/tests" antithesishq/bombadil@sha256:e9c12dd57a2e06f3d4f920b848c74cdbb7eb9faaedd7ca334462aecd22d80260 browser test --headless --no-sandbox --allow-url '*://localhost/siteswap-lab*' http://localhost/siteswap-lab /tests/specification.ts --time-limit=2m --output-path=/tests/output/lab-trace --exit-on-violation --output-path-overwrite
```

The specification includes a generic action for opening visible disclosure
buttons and checks that expanded controls point to visible content.

To replay a trace, run the same `browser test` command and replace
`--time-limit=2m --exit-on-violation` with
`--reproduce=/tests/output/trace`; use a different output filename for the
replay. To inspect it in a browser, run:

```powershell
$repo = (Get-Location).Path
docker run --rm -p 1073:1073 --mount "type=bind,source=$repo/bombadil,target=/tests" antithesishq/bombadil@sha256:e9c12dd57a2e06f3d4f920b848c74cdbb7eb9faaedd7ca334462aecd22d80260 browser inspect --no-open --port 1073 /tests/output/trace
```

Then open `http://localhost:1073`.
