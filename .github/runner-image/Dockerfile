# Juggling's Microsandbox Actions runner image.
ARG PLAYWRIGHT_VERSION=1.66.0
FROM mcr.microsoft.com/playwright:v${PLAYWRIGHT_VERSION}-jammy AS playwright-base
FROM ghcr.io/actions/actions-runner:2.339.1 AS actions-runner
FROM playwright-base

USER root
RUN useradd --create-home --uid 1001 --shell /bin/bash runner
COPY --from=actions-runner --chown=runner:runner /home/runner /home/runner
ARG PLAYWRIGHT_VERSION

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
ENV PATH="/home/runner/.dotnet/tools:/usr/share/dotnet:/usr/share/dotnet/tools:${PATH}"

RUN apt-get update && apt-get install -y --no-install-recommends \
      ca-certificates \
      curl \
      docker.io \
      git \
      libatomic1 \
      python3 \
      rsync \
      unzip \
      zip \
    && rm -rf /var/lib/apt/lists/* \
    && usermod -aG docker runner \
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
COPY global.json nuget.config Directory.Build.rsp Directory.Build.props Directory.Packages.props Juggling.slnx ./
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
      Siteswaps.Test \
      Webassembly \
      docs
COPY Generator/Siteswaps.Generator/Siteswaps.Generator.csproj Generator/Siteswaps.Generator/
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
COPY Siteswaps.Test/Siteswaps.Test.csproj Siteswaps.Test/
COPY Webassembly/Webassembly.csproj Webassembly/
COPY docs/docs.csproj docs/

# Build a small Playwright CLI host before copying application sources. This
# lets browser binaries stay cached when only project source changes.
RUN set -eu; \
    aspire_version="$(sed -n \
      's/.*PackageVersion Include=\"Aspire.Hosting.AppHost\" Version=\"\([^\"]*\)\".*/\1/p' \
      Directory.Packages.props | head -n 1)"; \
    test -n "$aspire_version"; \
    HOME=/home/runner dotnet tool restore; \
    for tool_id in csharpier verify.tool dotnet-stryker; do \
      tool_version="$(python3 -c \
        'import json,sys; print(json.load(open(sys.argv[1], encoding="utf-8"))["tools"][sys.argv[2]]["version"])' \
        .config/dotnet-tools.json "$tool_id")"; \
      dotnet tool install --tool-path /home/runner/.dotnet/tools "$tool_id" --version "$tool_version"; \
    done; \
    test -x /home/runner/.dotnet/tools/csharpier; \
    test -x /home/runner/.dotnet/tools/dotnet-verify; \
    test -x /home/runner/.dotnet/tools/dotnet-stryker; \
    dotnet tool install --tool-path /usr/local/share/aspire-cli Aspire.Cli --version "$aspire_version"; \
    ln -sfn /usr/local/share/aspire-cli/aspire /usr/local/bin/aspire; \
    HOME=/home/runner aspire setup --non-interactive; \
    dotnet workload install wasm-tools --skip-manifest-update; \
    dotnet restore Juggling.slnx -p:AspireUseCliBundle=false; \
    playwright_package_line="$(grep -m1 'PackageVersion Include="Microsoft.Playwright"' Directory.Packages.props)"; \
    version="${playwright_package_line#*Version=\"}"; \
    version="${version%%\"*}"; \
    test -n "$version"; \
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
    chmod +x /opt/playwright-cli/out/.playwright/node/linux-x64/node

# Precompile the default-branch checkout into the exact Actions workspace.
# Match the CI test invocation below: commit-specific SourceLink metadata changed
# on every PR merge and caused all Debug projects to recompile. Release publish
# keeps SourceLink enabled for the deployed site.
# Every workflow runs its normal MSBuild restore/build/test commands against
# the prewarmed SDK, NuGet packages, Playwright browser, and build outputs.
# Copy only application and build inputs from the normal Docker build context.
# This avoids pulling arbitrary files from the repository root into the image.
COPY README.md architecture.arch.json ./
COPY .editorconfig ./
COPY aspire.config.json ./
COPY bombadil/ bombadil/
COPY docs/ docs/
COPY Generator/ Generator/
COPY Juggling.AppHost/ Juggling.AppHost/
COPY Siteswap.Details/ Siteswap.Details/
COPY Siteswaps.Analyzers/ Siteswaps.Analyzers/
COPY Siteswaps.Components/ Siteswaps.Components/
COPY Siteswaps.Design.Fixtures/ Siteswaps.Design.Fixtures/
COPY Siteswaps.Design.TestHost/ Siteswaps.Design.TestHost/
COPY Siteswaps.Design.Tests/ Siteswaps.Design.Tests/
COPY Siteswaps.E2ETests/ Siteswaps.E2ETests/
COPY Siteswaps.E2ETests.Server/ Siteswaps.E2ETests.Server/
COPY Siteswaps.Jif.Components/ Siteswaps.Jif.Components/
COPY Siteswaps.Test/ Siteswaps.Test/
COPY Webassembly/ Webassembly/

# Initialize Git metadata so the baked workspace behaves like a checkout.
RUN git init \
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
    && git ls-files -z | xargs -0 -r sha256sum > /opt/juggling-source.sha256 \
    && HOME=/home/runner dotnet build Juggling.slnx --no-restore --configuration Debug -m:8 \
      -p:ContinuousIntegrationBuild=true \
      -p:SuppressImplicitGitSourceLink=true \
      -p:EnableSourceLink=false \
      -p:EnableSourceControlManagerQueries=false \
      -p:IncludeSourceRevisionInInformationalVersion=false \
    && dotnet publish Webassembly/Webassembly.csproj --no-restore --configuration Release -m:8 \
      --output /opt/juggling-preview-publish -p:GHPages=true -p:GHPagesBase=/ \
    && chown -R runner:runner /opt/juggling-preview-publish \
    && chown -R runner:runner /home/runner /ms-playwright

USER runner
