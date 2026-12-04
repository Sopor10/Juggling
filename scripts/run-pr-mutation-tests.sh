#!/usr/bin/env bash
set -euo pipefail

repo_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
pr_filter='Category!=Ui&Category!=MainOnly&Category!=Architecture'
export JUGGLING_FEEDING_SAMPLE_COUNT=200
mutation_targets=(
  Siteswap.Details
  Siteswaps.Jif.Components
  Siteswaps.Components
  Generator/Siteswaps.Generator.Core
  Generator/Siteswaps.Generator
)

dotnet restore "$repo_root/Generator/Siteswaps.Generator.Test/Siteswaps.Generator.Test.csproj" \
  --configfile "$repo_root/nuget.config"
dotnet restore "$repo_root/Siteswaps.Test/Siteswaps.Test.csproj" \
  --configfile "$repo_root/nuget.config"

run_mutation_target() {
  local source_project="$1"
  shift

  dotnet build "$repo_root/Generator/Siteswaps.Generator.Test/Siteswaps.Generator.Test.csproj" \
    --configuration Release --no-restore -m:2
  dotnet build "$repo_root/Siteswaps.Test/Siteswaps.Test.csproj" \
    --configuration Release --no-restore -m:2

  (
    cd "$repo_root/$source_project"
    local test_projects=()
    local test_project
    for test_project in "$@"; do
      test_projects+=(--test-project "$repo_root/$test_project")
    done

    dotnet stryker \
      --project "${source_project##*/}.csproj" \
      "${test_projects[@]}" \
      --configuration Release \
      --test-case-filter "$pr_filter" \
      --mutation-level Complete \
      --concurrency 3 \
      --test-runner mtp \
      --reporter cleartext \
      --reporter html \
      --log-to-file
  )
}

if (( $# > 1 )); then
  echo "Usage: $0 [mutation-target]" >&2
  exit 2
fi

if (( $# == 0 )); then
  selected_targets=("${mutation_targets[@]}")
else
  selected_targets=()
  for target in "${mutation_targets[@]}"; do
    if [[ "$target" == "$1" ]]; then
      selected_targets+=("$target")
    fi
  done
  if (( ${#selected_targets[@]} == 0 )); then
    printf 'Unknown mutation target: %s\n' "$1" >&2
    exit 2
  fi
fi

# Each target runs in its own Actions job, keeping within the ephemeral
# sandbox's one-hour lifetime. All targets use the same complete PR test set.
for target in "${selected_targets[@]}"; do
  run_mutation_target "$target" \
    Generator/Siteswaps.Generator.Test/Siteswaps.Generator.Test.csproj \
    Siteswaps.Test/Siteswaps.Test.csproj
done
