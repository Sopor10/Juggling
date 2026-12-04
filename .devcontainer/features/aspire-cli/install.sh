#!/usr/bin/env bash
set -euo pipefail

ASPIRE_VERSION="${VERSION:-17.0.1}"
ASPIRE_TOOL_PATH="/usr/local/share/aspire-cli"

if ! command -v dotnet >/dev/null 2>&1; then
  echo "Aspire CLI requires the .NET SDK feature to be installed first." >&2
  exit 1
fi

REMOTE_USER="${_REMOTE_USER:-vscode}"
REMOTE_GROUP="$(id -gn "${REMOTE_USER}")"
REMOTE_HOME="$(getent passwd "${REMOTE_USER}" | cut -d: -f6)"
if [[ -z "${REMOTE_HOME}" ]]; then
  echo "Could not determine the home directory for ${REMOTE_USER}." >&2
  exit 1
fi

install -d -m 0755 "${ASPIRE_TOOL_PATH}"
dotnet tool install --tool-path "${ASPIRE_TOOL_PATH}" Aspire.Cli --version "${ASPIRE_VERSION}"
chmod 0755 "$(readlink -f "${ASPIRE_TOOL_PATH}/aspire")"
ln -sfn "${ASPIRE_TOOL_PATH}/aspire" /usr/local/bin/aspire
chown -R "${REMOTE_USER}:${REMOTE_GROUP}" "${ASPIRE_TOOL_PATH}"

# Extract the CLI's orchestration bundle while the feature image is built.
# This is the same setup the AppHost build would otherwise perform on every
# new devcontainer instance.
HOME="${REMOTE_HOME}" aspire setup --non-interactive
find "${ASPIRE_TOOL_PATH}" -type f -path '*/bundle/dcp/dcp' -exec chmod 0755 {} +
chown -R "${REMOTE_USER}:${REMOTE_GROUP}" "${ASPIRE_TOOL_PATH}"
