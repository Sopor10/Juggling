# Juggling's Microsandbox Actions runner image. Use create-source-archive.sh
# before building from the repository root.
FROM node:26-bookworm-slim AS node-runtime

FROM ghcr.io/actions/actions-runner:2.338.2

COPY --from=node-runtime /usr/local/bin/node /usr/local/bin/node
COPY --from=node-runtime /usr/local/bin/npm /usr/local/bin/npm
COPY --from=node-runtime /usr/local/bin/npx /usr/local/bin/npx
COPY --from=node-runtime /usr/local/lib/node_modules/npm /usr/local/lib/node_modules/npm

ENV DOTNET_ROOT=/usr/share/dotnet \
    DOTNET_NOLOGO=1 \
    DOTNET_CLI_TELEMETRY_OPTOUT=1 \
    DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1 \
    NUGET_PACKAGES=/home/runner/.nuget/packages \
    NUGET_HTTP_CACHE_PATH=/home/runner/.local/share/NuGet/http-cache \
    PLAYWRIGHT_BROWSERS_PATH=/ms-playwright

USER root

# The upstream runner image is intentionally minimal. Copy the exact SDK
# selected by global.json from Microsoft's versioned SDK image.
ENV PATH="/usr/share/dotnet:/usr/share/dotnet/tools:${PATH}"

RUN apt-get update && apt-get install -y --no-install-recommends \
      ca-certificates \
      curl \
      docker.io \
      git \
      iptables \
      libatomic1 \
      python3 \
      rsync \
      unzip \
      zip \
    && rm -rf /var/lib/apt/lists/* \
    && usermod -aG docker runner \
    && ln -sf ../lib/node_modules/npm/bin/npm-cli.js /usr/local/bin/npm \
    && ln -sf ../lib/node_modules/npm/bin/npx-cli.js /usr/local/bin/npx \
    && npm install --global @devcontainers/cli@0.87.0 --ignore-scripts \
    && npm cache clean --force \
    && curl --fail --silent --show-error --location \
      --proto '=https' --proto-redir '=https' \
      --output /tmp/dotnet-install.sh https://dot.net/v1/dotnet-install.sh \
    && bash /tmp/dotnet-install.sh --version 11.0.100 --architecture x64 --install-dir /usr/share/dotnet \
    && rm /tmp/dotnet-install.sh \
    && mkdir -p /home/runner/.nuget/packages /home/runner/.local/share/NuGet/http-cache /ms-playwright \
    && chown -R runner:runner /home/runner /ms-playwright

WORKDIR /home/runner/_work/Juggling/Juggling

# Restore graph inputs first so normal source-only changes do not invalidate
# the NuGet package layer.
COPY global.json nuget.config Directory.Build.props Directory.Packages.props Juggling.slnx ./
COPY .config/dotnet-tools.json .config/dotnet-tools.json
RUN mkdir -p \
      Generator/Siteswaps.Generator \
      Generator/Siteswaps.Generator.Benchmarks \
      Generator/Siteswaps.Generator.Core \
      Generator/Siteswaps.Generator.Mcp \
      Generator/Siteswaps.Generator.Test \
      Juggling.AppHost \
      Siteswap.Details \
      Siteswaps.Analyzers \
      Siteswaps.Components \
      Siteswaps.Design.Fixtures \
      Siteswaps.Design.TestHost \
      Siteswaps.Design.Tests \
      Siteswaps.E2ETests \
      Siteswaps.E2ETests.Server \
      Siteswaps.Jif.Components \
      Siteswaps.Mcp.Server \
      Siteswaps.Mcp.Server.Test \
      Siteswaps.Test \
      Webassembly \
      docs
COPY Generator/Siteswaps.Generator/Siteswaps.Generator.csproj Generator/Siteswaps.Generator/
COPY Generator/Siteswaps.Generator.Benchmarks/Siteswaps.Generator.Benchmarks.csproj Generator/Siteswaps.Generator.Benchmarks/
COPY Generator/Siteswaps.Generator.Core/Siteswaps.Generator.Core.csproj Generator/Siteswaps.Generator.Core/
COPY Generator/Siteswaps.Generator.Mcp/Siteswaps.Generator.Mcp.csproj Generator/Siteswaps.Generator.Mcp/
COPY Generator/Siteswaps.Generator.Test/Siteswaps.Generator.Test.csproj Generator/Siteswaps.Generator.Test/
COPY Juggling.AppHost/Juggling.AppHost.csproj Juggling.AppHost/
COPY Siteswap.Details/Siteswap.Details.csproj Siteswap.Details/
COPY Siteswaps.Analyzers/Siteswaps.Analyzers.csproj Siteswaps.Analyzers/
COPY Siteswaps.Components/Siteswaps.Components.csproj Siteswaps.Components/
COPY Siteswaps.Design.Fixtures/Siteswaps.Design.Fixtures.csproj Siteswaps.Design.Fixtures/
COPY Siteswaps.Design.TestHost/Siteswaps.Design.TestHost.csproj Siteswaps.Design.TestHost/
COPY Siteswaps.Design.Tests/Siteswaps.Design.Tests.csproj Siteswaps.Design.Tests/
COPY Siteswaps.E2ETests/Siteswaps.E2ETests.csproj Siteswaps.E2ETests/
COPY Siteswaps.E2ETests.Server/Siteswaps.E2ETests.Server.csproj Siteswaps.E2ETests.Server/
COPY Siteswaps.Jif.Components/Siteswaps.Jif.Components.csproj Siteswaps.Jif.Components/
COPY Siteswaps.Mcp.Server/Siteswaps.Mcp.Server.csproj Siteswaps.Mcp.Server/
COPY Siteswaps.Mcp.Server.Test/Siteswaps.Mcp.Server.Test.csproj Siteswaps.Mcp.Server.Test/
COPY Siteswaps.Test/Siteswaps.Test.csproj Siteswaps.Test/
COPY Webassembly/Webassembly.csproj Webassembly/
COPY docs/docs.csproj docs/

# Build a small Playwright CLI host before copying application sources. This
# lets browser binaries stay cached when only project source changes.
RUN set -eu; \
    csharpier_version="$(sed -n 's/.*\"version\": \"\([^\"]*\)\".*/\1/p' .config/dotnet-tools.json | head -n 1)"; \
    test -n "$csharpier_version"; \
    aspire_version="$(sed -n \
      's/.*PackageVersion Include=\"Aspire.Hosting.AppHost\" Version=\"\([^\"]*\)\".*/\1/p' \
      Directory.Packages.props | head -n 1)"; \
    test -n "$aspire_version"; \
    dotnet tool install --tool-path /usr/share/dotnet/tools csharpier --version "$csharpier_version"; \
    dotnet tool install --tool-path /usr/local/share/aspire-cli Aspire.Cli --version "$aspire_version"; \
    ln -sfn /usr/local/share/aspire-cli/aspire /usr/local/bin/aspire; \
    HOME=/home/runner aspire setup --non-interactive; \
    dotnet workload install wasm-tools --skip-manifest-update; \
    dotnet restore Juggling.slnx -p:AspireUseCliBundle=false; \
    playwright_package_line="$(grep -m1 'PackageVersion Include="Microsoft.Playwright"' Directory.Packages.props)"; \
    version="${playwright_package_line#*Version=\"}"; \
    version="${version%%\"*}"; \
    test -n "$version"; \
    mkdir -p /opt/playwright-cli; \
    printf '%s\n' \
      '<Project Sdk="Microsoft.NET.Sdk">' \
      '  <PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net11.0</TargetFramework></PropertyGroup>' \
      "  <ItemGroup><PackageReference Include=\"Microsoft.Playwright\" Version=\"$version\" /></ItemGroup>" \
      '</Project>' > /opt/playwright-cli/PlaywrightCli.csproj; \
    printf '%s\n' 'return Microsoft.Playwright.Program.Main(args);' > /opt/playwright-cli/Program.cs; \
    dotnet restore /opt/playwright-cli/PlaywrightCli.csproj \
      --configfile /home/runner/_work/Juggling/Juggling/nuget.config; \
    dotnet publish /opt/playwright-cli/PlaywrightCli.csproj \
      --no-restore --configuration Release \
      --output /opt/playwright-cli/out; \
    dotnet /opt/playwright-cli/out/PlaywrightCli.dll install-deps chromium; \
    dotnet /opt/playwright-cli/out/PlaywrightCli.dll install chromium; \
    chmod +x /opt/playwright-cli/out/.playwright/node/linux-x64/node

# Precompile the default-branch checkout into the exact Actions workspace.
# PR jobs can reuse the packaged build outputs and NuGet packages; each
# workflow still runs its normal MSBuild restore/build/test commands.
# The Ansible build context is an archive of tracked files with secret-like
# paths excluded, rather than a recursive copy of the runner host's context.
COPY .github/runner-image/source.tar /tmp/juggling-source.tar
RUN tar -xf /tmp/juggling-source.tar -C /home/runner/_work/Juggling/Juggling \
    && rm /tmp/juggling-source.tar \
    && git init \
    && git remote add origin https://github.com/Sopor10/Juggling \
    && git config user.name "Juggling runner image" \
    && git config user.email "runner-image@localhost" \
    && printf 'bin/\nobj/\n' > .git/info/exclude \
    && git add --all \
    && if git ls-files | grep -Eq '(^|/)(bin|obj)/'; then \
         echo 'Build outputs must not be tracked in the runner snapshot' >&2; \
         exit 1; \
       fi \
    && git commit --quiet --message "Runner image source snapshot" \
    && git config juggling.imageSourceCommit "$(git rev-parse HEAD)" \
    && git ls-files -z -- '*.csproj' 'global.json' 'nuget.config' 'NuGet.Config' 'Directory.Packages.props' 'Directory.Build.props' 'Directory.Build.targets' '*.slnx' '*.sln' 'packages.lock.json' '*/packages.lock.json' \
      | sort -z \
      | xargs -0 -r sha256sum \
      | sha256sum \
      | cut -d ' ' -f 1 > /opt/juggling-dependency-inputs.sha256 \
    && HOME=/home/runner dotnet build Juggling.slnx --no-restore --configuration Debug -m:8 \
    && dotnet publish Webassembly/Webassembly.csproj --no-restore --configuration Release -m:8 \
      --output /opt/juggling-preview-publish -p:GHPages=true -p:GHPagesBase=/ \
    && chown -R runner:runner /opt/juggling-preview-publish \
    && chown -R runner:runner /home/runner /ms-playwright

USER runner
