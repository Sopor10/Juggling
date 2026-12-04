#!/usr/bin/env bash
set -euo pipefail

if command -v sudo >/dev/null 2>&1; then
  owner_uid="$(stat -c '%u' .)"
  current_uid="$(id -u)"
  if [[ "${owner_uid}" != "${current_uid}" ]]; then
    sudo chown -R "${current_uid}:$(id -g)" .
  fi
fi
