#!/usr/bin/env bash
set -euo pipefail

repo_root="$(git rev-parse --show-toplevel)"
archive_path="$repo_root/.github/runner-image/source.tar"

git -C "$repo_root" archive \
  --format=tar \
  --output="$archive_path" \
  HEAD \
  -- \
  . \
  ':(exclude)**/.env' \
  ':(exclude)**/.env.*' \
  ':(exclude)**/secrets/**' \
  ':(exclude)**/secrets.dev.yaml' \
  ':(exclude)**/values.dev.yaml' \
  ':(exclude)**/*.pem' \
  ':(exclude)**/*.key' \
  ':(exclude)**/*.p12' \
  ':(exclude)**/*.pfx'

printf 'Created source archive from %s\n' "$(git -C "$repo_root" rev-parse --short HEAD)"
