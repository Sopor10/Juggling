#!/usr/bin/env bash
set -euo pipefail

repo_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
pr_filter='Category!=Ui&Category!=MainOnly&Category!=Architecture'
export JUGGLING_FEEDING_SAMPLE_COUNT=200

run_mutation_target() {
  local source_project="$1"
  shift

  dotnet build "$repo_root/Generator/Siteswaps.Generator.Test/Siteswaps.Generator.Test.csproj" --configuration Release --no-restore
  dotnet build "$repo_root/Siteswaps.Test/Siteswaps.Test.csproj" --configuration Release --no-restore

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

# Run inner dependencies first so each production project is mutated once with
# the complete PR test projects that can exercise it.
run_mutation_target Siteswap.Details \
  Generator/Siteswaps.Generator.Test/Siteswaps.Generator.Test.csproj \
  Siteswaps.Test/Siteswaps.Test.csproj
run_mutation_target Siteswaps.Jif.Components \
  Generator/Siteswaps.Generator.Test/Siteswaps.Generator.Test.csproj \
  Siteswaps.Test/Siteswaps.Test.csproj
run_mutation_target Siteswaps.Components \
  Generator/Siteswaps.Generator.Test/Siteswaps.Generator.Test.csproj \
  Siteswaps.Test/Siteswaps.Test.csproj
run_mutation_target Generator/Siteswaps.Generator.Core \
  Generator/Siteswaps.Generator.Test/Siteswaps.Generator.Test.csproj \
  Siteswaps.Test/Siteswaps.Test.csproj
run_mutation_target Generator/Siteswaps.Generator \
  Generator/Siteswaps.Generator.Test/Siteswaps.Generator.Test.csproj \
  Siteswaps.Test/Siteswaps.Test.csproj
