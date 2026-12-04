#!/usr/bin/env bash
set -euo pipefail

if ! mkdir -p "${HOME}/.nuget/NuGet" 2>/dev/null; then
  sudo mkdir -p "${HOME}/.nuget/NuGet"
fi
sudo chown "$(id -u):$(id -g)" "${HOME}/.nuget" "${HOME}/.nuget/NuGet"
if [[ -f "${HOME}/.nuget/NuGet/NuGet.Config" ]]; then
  sudo chown "$(id -u):$(id -g)" "${HOME}/.nuget/NuGet/NuGet.Config"
  sudo chmod u+rw "${HOME}/.nuget/NuGet/NuGet.Config"
fi

# The Aspire AppHost can extract its DCP bundle again after feature install.
# Prepare that runtime bundle in the finished container and preserve the
# executable bit before any AppHost command tries to launch it.
echo "Preparing Aspire CLI bundle and DCP permissions."
sudo env HOME="${HOME}" aspire setup --non-interactive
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
