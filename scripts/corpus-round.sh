#!/usr/bin/env bash
# Runs several corpus sets and diffs each against an earlier round.
# Usage: scripts/corpus-round.sh OUT [BASE] [set...]
# Sources come from MOXYGEN_CORPUS_SRC (a directory linked as <cache>/src).
# Results go to OUT/<set>; BASE/<set> is the round to compare with.
set -u
root="$(cd "$(dirname "$0")/.." && pwd)"
out="${1:?usage: corpus-round.sh OUT [BASE] [set...]}"; base="${2:-}"; shift $(( $# > 1 ? 2 : 1 ))
[ $# -gt 0 ] || set -- default wide5 wide6 blind3
status=0
for set in "$@"; do
  cache="$out/$set"; mkdir -p "$cache"
  [ -n "${MOXYGEN_CORPUS_SRC:-}" ] && ln -sfn "$MOXYGEN_CORPUS_SRC" "$cache/src"
  sub="$set"; [ "$set" = default ] && sub="."
  MOXYGEN_CORPUS_CACHE="$cache" "$root/scripts/corpus.sh" --set "$set" --run --timeout "${MOXYGEN_ROUND_TIMEOUT:-30}" > "$cache/out.txt" 2>&1
  echo "$set: $(grep '^ALL' "$cache/out.txt" | tail -1)"
  if [ -n "$base" ] && [ -d "$base/$set/$sub/run-reports" ] && [ -d "$cache/$sub/run-reports" ]; then
    "$root/scripts/corpus-diff.py" "$base/$set/$sub" "$cache/$sub" --strict > "$cache/diff.txt" 2>&1 || status=1
    sed -n '/^ALL/,$p' "$cache/diff.txt" | cut -c1-240 | head -40
  fi
done
exit $status
