#!/usr/bin/env bash
# Real-world compatibility corpus: scripts/corpus.sh [--set default|validation|blind|blind2|blind3|wide|wide2|wide3|wide4|wide5|wide6] [--run [--timeout seconds] [--transpile-timeout seconds] [--isolate]] [--top N] [--list] [project...]
# Fetches pinned, permissively licensed Apex projects into a cache outside the repository,
# runs `moxygen-sharp check` on each, and prints a table plus the top error clusters.
# --run executes each project's tests with `moxygen-sharp check-run`, after dropping files
# that do not compile and their dependents. Reports go to <cache>/run-reports.
# --set validation uses a separate, held-out set of projects and writes its reports under
# <cache>/validation.
# --set blind uses another held-out set and keeps only totals: failure details are neither
# printed nor stored. Its reports go under <cache>/blind.
# --set wide uses the larger set listed in scripts/corpus-wide.txt and writes its reports
# under <cache>/wide.
# --set wide2 uses a second, disjoint set listed in scripts/corpus-wide2.txt and writes its
# reports under <cache>/wide2. --set wide3 works the same way with scripts/corpus-wide3.txt.
# --set blind2 uses the larger blind set in scripts/corpus-blind2.txt. It prints and stores
# only totals plus the mean per-project pass rate (clean-file rate without --run). A project
# that produces no report counts as 0 in that mean. Its reports go under <cache>/blind2.
# --set blind3 and --set wide4 work like blind2 and wide3, using scripts/corpus-<set>.txt.
# --set wide5 and --set wide6 work the same way with scripts/corpus-<set>.txt.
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

# owner/repo|commit|license|source directory[|extra directories]
# Other package directories in sfdx-project.json are included by default. The optional fifth
# field is a comma-separated list of extra directories; with "-" only the listed ones load.
projects=(
  "trailheadapps/apex-recipes|bb65610d64cf5e11e77801cb2567118b63b04da3|CC0-1.0|force-app"
  "apex-enterprise-patterns/fflib-apex-common|785a4d23ec874c9f4a1cba8666c3a770d6f8600c|BSD-3-Clause|sfdx-source/apex-common"
  "apex-enterprise-patterns/fflib-apex-mocks|58fb017ef709717d3d57b17dcfbec4f9708f1022|BSD-3-Clause|sfdx-source/apex-mocks"
  "jongpie/NebulaLogger|b792ac8d8b4eb31b14a164a24951c3cb4125a616|MIT|nebula-logger/core|-"
  "jamessimone/apex-dml-mocking|b4b03a4d894a023480ef9c9f99e3711a006a63b8|MIT|."
  "rsoesemann/apex-unified-logging|205df22da3a7dae907403d11180d7628032a2349|MIT|force-app"
  "mitchspano/trigger-actions-framework|22e2ea70de07d9b803fdd6890c7f5b1dc9d79ae5|Apache-2.0|trigger-actions-framework"
  "jamessimone/apex-rollup|091cc2cd2f3cf44914df49009c61023fa0a91d91|MIT|rollup|-"
)

# Held-out set for measuring generalization: business apps plus two libraries.
validation_projects=(
  "trailheadapps/pronto|f134da8573aaca243e19a279f13f7730eb642c52|Apache-2.0|src-base"
  "trailheadapps/dreamhouse-lwc|f04ba00707dd602415d5545f0cb8e4685f13262b|Apache-2.0|force-app"
  "trailheadapps/ebikes-lwc|10bb61393879f658ea611e2c516d5c16c779e1b4|CC0-1.0|force-app"
  "trailheadapps/lwc-recipes|d8585027681f2889f154eb4e06b8071262ff682b|CC0-1.0|force-app"
  "trailheadapps/visualforce-to-lwc|d50d26e0de9f53f0fad9ddeefc5422f9b1914ba9|CC0-1.0|force-app"
  "sfdx-mass-action-scheduler/sfdx-mass-action-scheduler|b07f7c893be7c68d1da0e83c3d870d4e84464367|BSD-3-Clause|force-app"
  "beyond-the-cloud-dev/soql-lib|c69626a5a7da7425d5a89384794ceef1cd259cb6|MIT|package|-"
  "ChuckJonas/apex-rest-route|6fc9127fb06a325cde1f6e95f7bd2a992b820e8f|MIT|force-app"
)

# Blind set: one project per author, each well under 300 tests. Every project is self-contained:
# its tests and source-format metadata live in the chosen directory, with no external packages.
blind_projects=(
  "SFDO-Community/Summit-Events-App|00c091b00597390c20dc5074580360c05a7be2e6|BSD-3-Clause|force-app"
  "laserburst/apexlib|2e954056e6cfffe2b6b918d43c1bc3b8f8f8f676|Apache-2.0|force-app"
  "OumArbani/PSLab|1e32434c037ce7f1a9d569b9f1e47a99dc751afc|MIT|force-app"
  "SalesforceFoundation/OutboundFundsModule|8acc96b477ee6978c90123b96408737068946b35|BSD-3-Clause|force-app"
  "google/evolve-forms|9c1aac80477fdee5163ed9663ea70a377dec1d9a|Apache-2.0|evolve-forms"
  "ondutysoftwaresolutions/oddatatable|c24b062245fa149c6bda6a683684baf9af9fe2a3|MIT|force-app"
  "appero-com/MyTriggers|0002cc4dba30ceeef622e88d50aba8774d877358|MIT|MyTriggers"
  "IlyaMatsuev/Apex-GraphQL-Client|b29350eb842e73a9cd69aac0ddd4736c48a6eec6|MIT|src"
  "apexfarm/ApexTestKit|607e6577c9c83d0dc874af83d1c67b2962508dcc|Apache-2.0|apex-test-kit"
  "benahm/TestDataFactory|22487c80d4c188099c9964ae20087be86905aa6f|Apache-2.0|force-app"
  "4an70m/apex-query-builder|093b658ef81f838ba50e6a3e5f0ffa9054ca4226|MIT|src"
  "open-force/jsonparse|69da320c172da34d4112835509184a31ce500f80|MIT|."
)

usage() { echo "Usage: scripts/corpus.sh [--set default|validation|blind|blind2|blind3|wide|wide2|wide3|wide4|wide5|wide6] [--run [--timeout seconds] [--transpile-timeout seconds] [--isolate]] [--top N] [--list] [project...]" >&2; exit 2; }

top=25
list=0
command=check
report_dir=reports
corpus_set=default
out_dir=""
extra=()
wanted=()
while [ $# -gt 0 ]; do
  case "$1" in
    --top) [ $# -ge 2 ] || usage; top="$2"; shift 2 ;;
    --list) list=1; shift ;;
    --set) [ $# -ge 2 ] || usage; corpus_set="$2"; shift 2 ;;
    --run) command=check-run; report_dir=run-reports; shift ;;
    --timeout) [ $# -ge 2 ] || usage; extra+=(--timeout "$2"); shift 2 ;;
    --transpile-timeout) [ $# -ge 2 ] || usage; extra+=(--transpile-timeout "$2"); shift 2 ;;
    --isolate) extra+=(--isolate); shift ;;
    -*) usage ;;
    *) wanted+=("$1"); shift ;;
  esac
done

case "$corpus_set" in
  default) ;;
  validation) projects=("${validation_projects[@]}"); out_dir=/validation ;;
  blind) projects=("${blind_projects[@]}"); out_dir=/blind; top=0 ;;
  blind2|blind3|wide|wide2|wide3|wide4|wide5|wide6)
    projects=()
    while IFS= read -r entry; do
      case "$entry" in ''|'#'*) ;; *) projects+=("$entry") ;; esac
    done < "$root/scripts/corpus-$corpus_set.txt"
    out_dir="/$corpus_set" ;;
  *) usage ;;
esac
blind=0
totals=0
case "$corpus_set" in blind) blind=1; top=0 ;; blind2|blind3) blind=1; totals=1; top=0 ;; esac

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
mkdir -p "$cache/src" "$cache$out_dir/$report_dir"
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
cli="$root/src/MoxygenSharp.Cli/bin/Debug/net10.0/moxygen-sharp.dll"

run_check() {
  local name="$1" dir="$2"
  shift 2
  local cmd=(dotnet "$cli" "$command" "$dir" --report "$cache$out_dir/$report_dir/$name.json" --top 0 ${extra[@]+"${extra[@]}"} "$@")
  if command -v timeout >/dev/null 2>&1; then cmd=(timeout "$limit" "${cmd[@]}"); fi
  local log="$cache$out_dir/$report_dir/$name.log"
  local code=0
  "${cmd[@]}" > "$log" 2>&1 || code=$?
  if [ "$blind" = 1 ]; then
    rm -f "$log"
    [ "$code" = 0 ] || [ "$totals" = 1 ] || echo "$command failed for $name (exit $code)" >&2
  elif [ "$code" != 0 ]; then
    echo "$command failed for $name (exit $code): $log" >&2
  fi
}

# Empties the top-level arrays of a report, leaving only its summary.
redact() {
  awk '
    skip { if ($0 ~ /^  \],?$/) { print head (/,$/ ? "," : ""); skip = 0 } ; next }
    /^  "[A-Za-z]+": \[$/ { head = $0 "]"; skip = 1; next }
    { print }
  ' "$1" > "$1.tmp" && mv "$1.tmp" "$1"
}

status=0
[ "$blind" = 0 ] || rm -f "$cache$out_dir/revision" "$cache$out_dir/run-summary.json"
names=()
running=0
for entry in "${selected[@]}"; do
  IFS='|' read -r repo sha _ sub more <<< "$entry"
  name="${repo#*/}"
  dest="$cache/src/$name-${sha:0:12}"
  rm -f "$cache$out_dir/$report_dir/$name.json"
  if ! fetch "$repo" "$sha" "$dest"; then
    echo "Could not fetch $repo@$sha" >&2
    status=1
    continue
  fi
  names+=("$name")
  dirs=()
  IFS=',' read -r -a listed <<< "${more:-}"
  for d in ${listed[@]+"${listed[@]}"}; do
    if [ "$d" = "-" ]; then dirs+=(--only-dir); else dirs+=(--extra-dir "$dest/$d"); fi
  done
  run_check "$name" "$dest/$sub" ${dirs[@]+"${dirs[@]}"} &
  running=$((running + 1))
  if [ "$running" -ge "$jobs_max" ]; then
    if wait -n 2>/dev/null; then running=$((running - 1)); else wait; running=0; fi
  fi
done
wait

reports=()
for name in ${names[@]+"${names[@]}"}; do
  if [ -f "$cache$out_dir/$report_dir/$name.json" ]; then reports+=("$cache$out_dir/$report_dir/$name.json"); else status=1; fi
done
[ ${#reports[@]} -gt 0 ] || { echo "No reports were produced" >&2; exit 1; }

if [ "$blind" = 1 ]; then
  # Record which build produced these totals so that stale results are recognizable.
  revision="$(git -C "$root" rev-parse HEAD 2>/dev/null || echo unknown)"
  [ -z "$(git -C "$root" status --porcelain --untracked-files=no 2>/dev/null)" ] || revision="$revision-dirty"
  echo "$revision" > "$cache$out_dir/revision"
  echo "Revision: $revision"
  for report in "${reports[@]}"; do redact "$report"; done
fi

# Prints the mean of passed/total (or cleanFiles/files) over all projects.
mean_rate() {
  awk -v num="$1" -v den="$2" -v missing="$3" '
    function value() { gsub(/[^0-9]/, "", $2); return $2 + 0 }
    $1 == "\"" num "\":" { n = value() }
    $1 == "\"" den "\":" { d = value() }
    /^  \}/ { if (d > 0) { sum += n / d; count++ } n = 0; d = 0 }
    END { count += missing; printf "%.1f%% over %d projects", count ? 100 * sum / count : 0, count }
  ' "${reports[@]}"
}

if [ "$totals" = 1 ]; then
  missing=$(( ${#selected[@]} - ${#reports[@]} ))
  echo "Projects: ${#selected[@]} ($missing without a report)"
  if [ "$command" = check-run ]; then
    summary="$cache$out_dir/run-summary.json"
    dotnet "$cli" check-run --summarize "${reports[@]}" --top 0 --report "$summary" | awk 'NR == 1 || $1 == "ALL"'
    rate="$(mean_rate passed total "$missing")"
    awk -v rate="${rate%% *}" '
      /^  "projects": \{$/ { skip = 1; next }
      skip { if (/^  \}/) skip = 0; next }
      /^\{$/ { print; print "  \"meanProjectPassRate\": \"" rate "\","; print "  \"projectsWithoutReport\": " m ","; next }
      { print }
    ' m="$missing" "$summary" > "$summary.tmp" && mv "$summary.tmp" "$summary"
    rm -f "${reports[@]}"
    rmdir "$cache$out_dir/$report_dir" 2>/dev/null || true
    echo "Mean per-project pass rate: $rate"
    echo "Summary: $summary"
  else
    dotnet "$cli" check --summarize "${reports[@]}" --top 0 | awk 'NR == 1 || $1 == "ALL"'
    echo "Mean per-project clean rate: $(mean_rate cleanFiles files "$missing")"
    rm -f "${reports[@]}"
    rmdir "$cache$out_dir/$report_dir" 2>/dev/null || true
  fi
  exit "$status"
fi

if [ "$command" = check-run ]; then
  dotnet "$cli" check-run --summarize "${reports[@]}" --top "$top" --report "$cache$out_dir/run-summary.json"
  echo
  echo "Summary: $cache$out_dir/run-summary.json"
elif [ "$corpus_set" = blind ]; then
  dotnet "$cli" check --summarize "${reports[@]}" --top 0 | sed '/^Top /,$d'
else
  dotnet "$cli" check --summarize "${reports[@]}" --top "$top"
  echo
fi
echo "Reports: $cache$out_dir/$report_dir"
exit "$status"
