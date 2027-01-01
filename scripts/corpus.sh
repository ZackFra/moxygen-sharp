#!/usr/bin/env bash
# Real-world compatibility corpus: scripts/corpus.sh [--run [--timeout seconds] [--transpile-timeout seconds] [--isolate]] [--top N] [--list] [project...]
# Fetches pinned, permissively licensed Apex projects into a cache outside the repository,
# runs `moxygen-sharp check` on each, and prints a table plus the top error clusters.
# --run executes each project's tests with `moxygen-sharp check-run`, after dropping files
# that do not compile and their dependents. Reports go to <cache>/run-reports.
# Not part of CI.
#
# Environment:
#   MOXYGEN_CORPUS_CACHE    cache directory (default: ${XDG_CACHE_HOME:-~/.cache}/moxygen-sharp/corpus)
#   MOXYGEN_CORPUS_JOBS     parallel checks (default: 4)
#   MOXYGEN_CORPUS_TIMEOUT  seconds per project (default: 600, or 1800 with --run)
set -euo pipefail

root="$(cd "$(dirname "$0")/.." && pwd)"
export PATH="$HOME/.dotnet:$PATH"
export MSBUILDDISABLENODEREUSE=1

# owner/repo|commit|license|source directory
# Only the main package is checked; optional plugins and fixtures are left out.
projects=(
  "trailheadapps/apex-recipes|bb65610d64cf5e11e77801cb2567118b63b04da3|CC0-1.0|force-app"
  "apex-enterprise-patterns/fflib-apex-common|785a4d23ec874c9f4a1cba8666c3a770d6f8600c|BSD-3-Clause|sfdx-source/apex-common"
  "apex-enterprise-patterns/fflib-apex-mocks|58fb017ef709717d3d57b17dcfbec4f9708f1022|BSD-3-Clause|sfdx-source/apex-mocks"
  "jongpie/NebulaLogger|b792ac8d8b4eb31b14a164a24951c3cb4125a616|MIT|nebula-logger/core"
  "jamessimone/apex-dml-mocking|b4b03a4d894a023480ef9c9f99e3711a006a63b8|MIT|."
  "rsoesemann/apex-unified-logging|205df22da3a7dae907403d11180d7628032a2349|MIT|force-app"
  "mitchspano/trigger-actions-framework|22e2ea70de07d9b803fdd6890c7f5b1dc9d79ae5|Apache-2.0|trigger-actions-framework"
  "jamessimone/apex-rollup|091cc2cd2f3cf44914df49009c61023fa0a91d91|MIT|rollup"
)

usage() { echo "Usage: scripts/corpus.sh [--run [--timeout seconds] [--transpile-timeout seconds] [--isolate]] [--top N] [--list] [project...]" >&2; exit 2; }

top=25
list=0
command=check
report_dir=reports
extra=()
wanted=()
while [ $# -gt 0 ]; do
  case "$1" in
    --top) [ $# -ge 2 ] || usage; top="$2"; shift 2 ;;
    --list) list=1; shift ;;
    --run) command=check-run; report_dir=run-reports; shift ;;
    --timeout) [ $# -ge 2 ] || usage; extra+=(--timeout "$2"); shift 2 ;;
    --transpile-timeout) [ $# -ge 2 ] || usage; extra+=(--transpile-timeout "$2"); shift 2 ;;
    --isolate) extra+=(--isolate); shift ;;
    -*) usage ;;
    *) wanted+=("$1"); shift ;;
  esac
done

if [ "$command" = check ] && [ ${#extra[@]} -gt 0 ]; then usage; fi

selected=()
for entry in "${projects[@]}"; do
  repo="${entry%%|*}"
  if [ ${#wanted[@]} -eq 0 ]; then
    selected+=("$entry")
  else
    for w in "${wanted[@]}"; do
      if [ "$w" = "${repo#*/}" ] || [ "$w" = "$repo" ]; then selected+=("$entry"); break; fi
    done
  fi
done
if [ ${#selected[@]} -eq 0 ] || [ ${#selected[@]} -lt ${#wanted[@]} ]; then
  echo "Unknown or repeated project. Use --list to see the corpus." >&2
  exit 2
fi

if [ "$list" = 1 ]; then
  printf '%s\n' "${selected[@]}" | tr '|' ' '
  exit 0
fi

cache="${MOXYGEN_CORPUS_CACHE:-${XDG_CACHE_HOME:-$HOME/.cache}/moxygen-sharp/corpus}"
case "$cache" in /*) ;; *) cache="$PWD/$cache" ;; esac
parent="$cache"
rest=""
while [ ! -d "$parent" ]; do rest="/$(basename "$parent")$rest"; parent="$(dirname "$parent")"; done
cache="$(cd "$parent" && pwd -P)$rest"
case "$cache/" in
  "$(cd "$root" && pwd -P)/"*) echo "The corpus cache must be outside the repository: $cache" >&2; exit 2 ;;
esac
mkdir -p "$cache/src" "$cache/$report_dir"
jobs_max="${MOXYGEN_CORPUS_JOBS:-4}"
default_limit=600
[ "$command" = check-run ] && default_limit=1800
limit="${MOXYGEN_CORPUS_TIMEOUT:-$default_limit}"

fetch() {
  local repo="$1" sha="$2" dest="$3" tmp
  [ -d "$dest" ] && return 0
  echo "Fetching $repo@${sha:0:10}" >&2
  tmp="$(mktemp -d "$cache/src/.fetch.XXXXXX")"
  if git -C "$tmp" init -q \
    && GIT_TERMINAL_PROMPT=0 git -C "$tmp" fetch -q --depth 1 "https://github.com/$repo" "$sha" \
    && git -C "$tmp" -c advice.detachedHead=false checkout -q FETCH_HEAD \
    && [ "$(git -C "$tmp" rev-parse HEAD)" = "$sha" ]; then
    mv "$tmp" "$dest"
  else
    rm -rf "${tmp:?}"
    return 1
  fi
}

if ! log="$(dotnet build "$root/src/MoxygenSharp.Cli" --nologo -v quiet -clp:ErrorsOnly 2>&1)"; then
  echo "$log" >&2
  exit 2
fi
cli="$root/src/MoxygenSharp.Cli/bin/Debug/net8.0/moxygen-sharp.dll"

run_check() {
  local name="$1" dir="$2"
  local cmd=(dotnet "$cli" "$command" "$dir" --report "$cache/$report_dir/$name.json" --top 0 ${extra[@]+"${extra[@]}"})
  if command -v timeout >/dev/null 2>&1; then cmd=(timeout "$limit" "${cmd[@]}"); fi
  "${cmd[@]}" > "$cache/$report_dir/$name.log" 2>&1 || echo "$command failed for $name (exit $?): $cache/$report_dir/$name.log" >&2
}

status=0
names=()
running=0
for entry in "${selected[@]}"; do
  IFS='|' read -r repo sha _ sub <<< "$entry"
  name="${repo#*/}"
  dest="$cache/src/$name-${sha:0:12}"
  rm -f "$cache/$report_dir/$name.json"
  if ! fetch "$repo" "$sha" "$dest"; then
    echo "Could not fetch $repo@$sha" >&2
    status=1
    continue
  fi
  names+=("$name")
  run_check "$name" "$dest/$sub" &
  running=$((running + 1))
  if [ "$running" -ge "$jobs_max" ]; then
    if wait -n 2>/dev/null; then running=$((running - 1)); else wait; running=0; fi
  fi
done
wait

reports=()
for name in ${names[@]+"${names[@]}"}; do
  if [ -f "$cache/$report_dir/$name.json" ]; then reports+=("$cache/$report_dir/$name.json"); else status=1; fi
done
[ ${#reports[@]} -gt 0 ] || { echo "No reports were produced" >&2; exit 1; }

if [ "$command" = check-run ]; then
  dotnet "$cli" check-run --summarize "${reports[@]}" --top "$top" --report "$cache/run-summary.json"
  echo
  echo "Summary: $cache/run-summary.json"
else
  dotnet "$cli" check --summarize "${reports[@]}" --top "$top"
  echo
fi
echo "Reports: $cache/$report_dir"
exit "$status"
