#!/usr/bin/env bash
set -euo pipefail

if [[ $# -lt 4 ]]; then
  echo "Usage: transpile-if-changed.sh <transpiler-dll> <apex-dir> <output-dir> <namespace> [transpiler args...]" >&2
  exit 1
fi

transpiler="$1"
apex="$2"
out="$3"
ns="$4"
shift 4

mkdir -p "$out"
stamp="$out/.transpile-stamp"

hash="$({
  printf '%s\n' "$ns" "$@"
  sha256sum "$transpiler" "$0"
  find "$apex" -type f -print0 | sort -z | xargs -0 sha256sum
} | sha256sum | awk '{print $1}')"

if [[ -f "$stamp" && "$(cat "$stamp")" == "$hash" ]] && find "$out" -name '*.cs' -print -quit | grep -q .; then
  echo "Transpile skipped; inputs unchanged ($apex)"
  exit 0
fi

dotnet exec "$transpiler" "$apex" "$out" "$ns" "$@"
printf '%s\n' "$hash" > "$stamp"
