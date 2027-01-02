#!/usr/bin/env bash
# Reruns only the corpus projects whose Apex source matches REGEX and diffs them against BASE.
# Usage: scripts/corpus-pick.sh OUT BASE REGEX [set...]
# BASE/<set> is an earlier round from scripts/corpus-round.sh. Sources come from MOXYGEN_CORPUS_SRC.
# MOXYGEN_PICK_MAX caps the projects per set, keeping those with the most matches (default: all). Blind sets are refused.
# MOXYGEN_PICK_SKIP_KNOWN=1 ignores regressions in projects listed in corpus-known.txt.
set -u
root="$(cd "$(dirname "$0")/.." && pwd)"
usage="usage: corpus-pick.sh OUT BASE REGEX [set...]"
out="${1:?$usage}"; base="${2:?$usage}"; rx="${3:?$usage}"; shift 3
[ $# -gt 0 ] || set -- default wide3 wide4 wide5 wide6
src="${MOXYGEN_CORPUS_SRC:?set MOXYGEN_CORPUS_SRC to the directory of corpus sources}"
for set in "$@"; do case "$set" in blind*) echo "refusing blind set $set" >&2; exit 2;; esac; done
mkdir -p "$out"; ln -sfn "$src" "$out/src"
status=0
for set in "$@"; do
  sub="$set"; [ "$set" = default ] && sub="."
  picked=()
  ranked=""
  for r in "$base/$set/$sub"/run-reports/*.json; do
    [ -e "$r" ] || continue
    name="$(basename "$r" .json)"
    for d in "$src/$name"-????????????; do
      [ -d "$d" ] || continue
      if [ -n "${MOXYGEN_PICK_MAX:-}" ]; then
        hits="$(rg -uu -ci -g '*.cls' -g '*.trigger' -e "$rx" "$d/" 2>/dev/null | awk -F: '{n+=$NF} END {print n+0}')"
        [ "$hits" -gt 0 ] && ranked+="$hits $name"$'\n'
      elif rg -uu -qi -g '*.cls' -g '*.trigger' -e "$rx" "$d/"; then picked+=("$name"); fi
      break
    done
  done
  if [ -n "$ranked" ]; then
    mapfile -t picked < <(printf '%s' "$ranked" | sort -k1,1nr -k2 | head -n "$MOXYGEN_PICK_MAX" | cut -d' ' -f2)
  fi
  echo "$set: ${#picked[@]} projects"
  [ "${#picked[@]}" -gt 0 ] || continue
  MOXYGEN_CORPUS_CACHE="$out" "$root/scripts/corpus.sh" --set "$set" --run --timeout "${MOXYGEN_ROUND_TIMEOUT:-30}" "${picked[@]}" > "$out/$set.out" 2>&1
  "$root/scripts/corpus-diff.py" "$base/$set/$sub" "$out/$sub" --strict ${MOXYGEN_PICK_SKIP_KNOWN:+--skip-known} > "$out/$set.diff" 2>&1 || status=1
  sed -n '/^ALL/,$p' "$out/$set.diff" | cut -c1-240 | head -40
done
exit $status
