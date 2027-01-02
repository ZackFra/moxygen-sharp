#!/usr/bin/env bash
# Compatibility probe: scripts/probe.sh [dir] [--report out.json] [--timeout seconds] [--only keys.txt] [--strict]
# --only runs just the cases listed in the file, one <area>/<Case> per line.
# Prints a summary by area followed by every failing case. Not part of CI.
# Layout: <dir>/<area>/<Case>.cls is one case; <dir>/<area>/<Case>/*.cls is one multi-file case.
# A top-level subdirectory holding non-test classes, triggers or a classes/ folder is one case.
# Exits 0 even when cases fail unless --strict is given.
set -euo pipefail

root="$(cd "$(dirname "$0")/.." && pwd)"
export PATH="$HOME/.dotnet:$PATH"
export MSBUILDDISABLENODEREUSE=1

if [ $# -eq 0 ] || [ "${1#-}" != "$1" ]; then
  set -- "$root/apex/probes" "$@"
fi

if ! log="$(dotnet build "$root/src/MoxygenSharp.Cli" --nologo -v quiet -clp:ErrorsOnly 2>&1)"; then
  echo "$log" >&2
  exit 2
fi
exec dotnet "$root/src/MoxygenSharp.Cli/bin/Debug/net10.0/moxygen-sharp.dll" probe "$@"
