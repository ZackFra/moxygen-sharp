#!/usr/bin/env bash
# Applies the changes between BASE and TIP onto HEAD as one commit, even when histories diverged.
# Usage: scripts/integrate.sh BASE TIP [message]
# On conflicts the changes stay staged for manual resolution.
set -euo pipefail
base="${1:?usage: integrate.sh BASE TIP [message]}"; tip="${2:?usage: integrate.sh BASE TIP [message]}"
msg="${3:-$(git log -1 --format=%s "$tip")}"
squash="$(git commit-tree "$tip^{tree}" -p "$base" -m "$msg")"
git cherry-pick -n "$squash"
git commit -q -m "$msg"
git log -1 --oneline
