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
docker run --rm --name bombadil-proxy --add-host=host.docker.internal:host-gateway --mount "type=bind,source=$repo/bombadil/nginx.conf,target=/etc/nginx/conf.d/default.conf,readonly" nginx@sha256:15306c4d74667b1bc983f3683fd35331b2eceb1325c860df6905b568b3a0ebbb
```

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
tab and radio selection, valid expanded/pressed states, form constraints, focus
staying within visible content, captured console details, and bounded time for
initial content to appear.
They use common document and ARIA semantics rather than application-specific
classes. See [FOUND_ISSUES.md](FOUND_ISSUES.md) for issues found and fixes.

Verified locally on 2026-12-12 with the pinned image: two-minute desktop
exploration, 90-second 360×800 mobile exploration, and 35-second direct
Siteswap Lab exploration all reached their time limits without a property
violation. One mobile run reported that the driver was still waiting at the
time limit; this did not produce an application console or uncaught error.

Test artifacts are written to `bombadil/output/`. Set `--time-limit` to change
the default two-minute run. Stop the proxy with `docker stop bombadil-proxy`.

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
