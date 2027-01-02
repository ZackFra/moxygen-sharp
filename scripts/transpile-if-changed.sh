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
  # Numeric repairs depend on the runtime built beside the transpiler.
  runtime="$(dirname "$transpiler" | sed 's#MoxygenSharp.Transpiler/#MoxygenSharp.Runtime/#')/MoxygenSharp.Runtime.dll"
  if [[ "$ns" != "Moxygen" && -f "$runtime" ]]; then sha256sum "$runtime"; fi
  find "$apex" -type f -print0 | sort -z | xargs -0 sha256sum
} | sha256sum | awk '{print $1}')"

# Concurrent builds in one checkout must not regenerate the same files at once.
if command -v flock >/dev/null 2>&1; then
  exec 9>"$out/.transpile-lock"
  flock 9
fi

if [[ -f "$stamp" && "$(cat "$stamp")" == "$hash" ]] && find "$out" -name '*.cs' -print -quit | grep -q .; then
  echo "Transpile skipped; inputs unchanged ($apex)"
  exit 0
fi

rm -f "$stamp"
dotnet exec "$transpiler" "$apex" "$out" "$ns" "$@" 9>&-
printf '%s\n' "$hash" > "$stamp"
