#!/usr/bin/env bash
# Validate compatibility probes against a Salesforce org with check-only deploys
# and diff the results with the local run. See scripts/org-check.sh --help.
set -euo pipefail

root="$(cd "$(dirname "$0")/.." && pwd)"
exec python3 -B "$root/scripts/org_check.py" "$@"
