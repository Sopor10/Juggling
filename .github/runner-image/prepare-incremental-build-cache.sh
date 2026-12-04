#!/usr/bin/env bash
set -euo pipefail

manifest=/opt/juggling-source.sha256
image_source_changed=false

mark_image_source_changed() {
  case "$1" in
    *.cs|*.csproj|*.props|*.targets|*.sln|*.slnx|global.json|nuget.config|*.razor|*.cshtml|*.resx|*.json|*.js|*.css|*.html|*.svg|*.xml)
      image_source_changed=true
      ;;
  esac
}

if [[ ! -f "$manifest" ]]; then
  echo "Runner image source manifest missing; invalidate prebuilt compiler outputs."
  image_source_changed=true
  while IFS= read -r -d '' path; do
    case "$path" in
      bin/*|*/bin/*|obj/*|*/obj/*) continue ;;
      *) ;;
    esac
    [[ ! -f "$path" ]] || touch -- "$path"
  done < <(git ls-files -z)
  exit 0
fi

declare -A image_hashes=()
while IFS=' ' read -r hash path; do
  image_hashes["${path#./}"]="$hash"
done < "$manifest"

# Checkout refreshes file mtimes even when contents match the image snapshot.
# Restore old mtimes first, then make only content changes newer than bin/obj.
while IFS= read -r -d '' path; do
  case "$path" in
    bin/*|*/bin/*|obj/*|*/obj/*) continue ;;
    *) ;;
  esac
  [[ ! -f "$path" ]] || touch --date='2000-01-01 00:00:00 UTC' -- "$path"
done < <(git ls-files -z)

touch_project_for_removed_source() {
  local project_dir
  project_dir="$(dirname "$1")"
  while [[ "$project_dir" != "." ]]; do
    for project_file in "$project_dir"/*.csproj; do
      if [[ -f "$project_file" ]]; then
        touch -- "$project_file"
        return
      fi
    done
    project_dir="$(dirname "$project_dir")"
  done
  touch -- Juggling.slnx
}

while IFS= read -r -d '' path; do
  [[ -f "$path" ]] || continue
  current_hash="$(sha256sum -- "$path")"
  current_hash="${current_hash%% *}"
  if [[ "${image_hashes[$path]-}" != "$current_hash" ]]; then
    echo "Runner image compilation cache miss: $path"
    touch -- "$path"
    mark_image_source_changed "$path"
    case "$path" in
      global.json|nuget.config|Directory.Build.props|Directory.Build.targets|Directory.Packages.props|*.slnx|*.sln)
        find . -path './.git' -prune -o -type f -name '*.csproj' -print0 \
          | xargs -0 -r touch
        ;;
      *) ;;
    esac
  fi
  unset "image_hashes[$path]"
done < <(git ls-files -z)

for path in "${!image_hashes[@]}"; do
  if [[ ! -e "$path" ]]; then
    echo "Runner image source removed: $path"
    mark_image_source_changed "$path"
    touch_project_for_removed_source "$path"
  fi
done

if [[ -n "${GITHUB_ENV:-}" ]]; then
  printf 'RUNNER_IMAGE_COMPILATION_CACHE_HIT=%s\n' \
    "$([[ "$image_source_changed" == true ]] && echo false || echo true)" >> "$GITHUB_ENV"
fi
echo "Prebuilt compiler outputs reusable: $([[ "$image_source_changed" == true ]] && echo no || echo yes)"
