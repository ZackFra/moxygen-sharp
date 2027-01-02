#!/usr/bin/env bash
# Folds newer corpus results into a rolling baseline laid out like a scripts/corpus-round.sh round.
# Usage: scripts/corpus-rebase.sh BASE CACHE...
# CACHE is a `corpus.sh --run` or corpus-pick.sh cache, or a corpus-round.sh round. Later caches win.
# Only reports are copied, so later diffs show what changed since the folded runs.
set -euo pipefail
base="${1:?usage: corpus-rebase.sh BASE CACHE...}"; shift
mkdir -p "$base"
fold() { # fold SET REPORTS
  local dest="$base/$1/$1/run-reports"
  [ "$1" = default ] && dest="$base/default/run-reports"
  mkdir -p "$dest"
  cp "$2"/*.json "$dest"/
  echo "$1: $(ls "$2"/*.json | wc -l) reports"
}
for cache in "$@"; do
  [ -d "$cache" ] || { echo "no such cache: $cache" >&2; exit 2; }
  for dir in "$cache"/run-reports "$cache"/*/run-reports "$cache"/*/*/run-reports; do
    compgen -G "$dir/*.json" >/dev/null || continue
    rel="${dir#"$cache"/}"
    case "$rel" in
      run-reports) fold default "$dir" ;;
      default/run-reports) fold default "$dir" ;;
      *) set_name="${rel%%/*}"; fold "$set_name" "$dir" ;;
    esac
  done
done
