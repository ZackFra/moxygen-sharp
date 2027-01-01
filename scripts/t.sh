#!/usr/bin/env bash
# Quiet test runner: scripts/t.sh [filter] [suite]
# Prints only failures, errors, and the summary. Full output goes to a log file.
set -uo pipefail

root="$(cd "$(dirname "$0")/.." && pwd)"
cd "$root"
export PATH="$HOME/.dotnet:$PATH"
export MSBUILDDISABLENODEREUSE=1

filter="${1:-}"
suite="${2:-coverage}"
case "$suite" in
  coverage) project=tests/MoxygenSharp.Coverage.Tests ;;
  moxygen) project=tests/MoxygenSharp.Moxygen.Tests ;;
  unit) project=tests/MoxygenSharp.Tests ;;
  conformance) project=tests/ApexSharp.Conformance.Tests ;;
  parser) project=third_party/apexparser/ApexSharp.ApexParser.Tests ;;
  *) echo "Usage: scripts/t.sh [filter] [coverage|moxygen|unit|conformance|parser]" >&2; exit 2 ;;
esac

log="$(mktemp "${TMPDIR:-/tmp}/moxygen-test.XXXXXX")"
args=(test "$project" --nologo)
if [ -n "$filter" ]; then
  args+=(--filter "FullyQualifiedName~$filter")
fi

dotnet "${args[@]}" > "$log" 2>&1
status=$?

grep -v -E 'warning (CS|CA|NU|MSB)|VSTEST_ARTIFACTS' "$log" | grep -E -A6 'error [A-Z]+[0-9]+|^ *Failed |Error Message|Failed!|Passed!|No test matches' | grep -v '^--$' | awk '!seen[$0]++ || !/error [A-Z]+[0-9]+/'
if [ "$status" -ne 0 ]; then
  if ! grep -q -E 'error [A-Z]+[0-9]+|Failed' "$log"; then
    tail -n 30 "$log"
  fi
  echo "Full log: $log" >&2
else
  rm -f "$log"
fi
exit "$status"
