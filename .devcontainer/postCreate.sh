#!/usr/bin/env bash
set -euo pipefail

# The Aspire AppHost can extract its DCP bundle again after feature install.
# Prepare that runtime bundle in the finished container and preserve the
# executable bit before any AppHost command tries to launch it.
echo "Preparing Aspire CLI bundle and DCP permissions."
sudo env HOME="${HOME}" aspire setup --non-interactive

# Aspire setup runs as root to initialize its shared CLI bundle. It may also
# create the per-user NuGet settings directory, so normalize that directory
# after setup before dotnet restore runs as the remote user.
sudo mkdir -p "${HOME}/.nuget/NuGet"
sudo chown "$(id -u):$(id -g)" "${HOME}/.nuget"
sudo chown -R "$(id -u):$(id -g)" "${HOME}/.nuget/NuGet"
sudo chmod -R u+rwX "${HOME}/.nuget/NuGet"
echo "NuGet config permissions after Aspire setup:"
stat -c '%U:%G %a %F %n' "${HOME}/.nuget" "${HOME}/.nuget/NuGet" "${HOME}/.nuget/NuGet/NuGet.Config" 2>&1 || true

dcp_binary="$(find -L /usr/local/share/aspire-cli -type f -path '*/bundle/dcp/dcp' -print -quit)"
if [[ -z "${dcp_binary}" ]]; then
  echo "Aspire setup did not produce the DCP executable." >&2
  exit 1
fi
sudo chmod 0755 "${dcp_binary}"
test -x "${dcp_binary}"

for cache_dir in "${NUGET_PACKAGES}" "${NUGET_HTTP_CACHE_PATH}"; do
  if ! mkdir -p "${cache_dir}" 2>/dev/null; then
    sudo mkdir -p "${cache_dir}"
  fi
  if [[ ! -w "${cache_dir}" ]]; then
    sudo chown -R "$(id -u):$(id -g)" "${cache_dir}"
  fi
done

bash .devcontainer/install-pi.sh
