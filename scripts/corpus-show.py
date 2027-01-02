#!/usr/bin/env python3
"""Prints compile errors and test failures from check-run reports.

Usage: scripts/corpus-show.py REPORT_OR_DIR [REGEX] [--per N]
REGEX filters by project, test, error or detail. --per caps failures shown per project (default 5).
"""
import argparse, json, re
from pathlib import Path

ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
ap.add_argument("path", type=Path)
ap.add_argument("pattern", nargs="?", default="")
ap.add_argument("--per", type=int, default=5)
ap.add_argument("--skip-known", action="store_true", help="hide projects listed in scripts/corpus-known.txt")
a = ap.parse_args()
known = set()
if a.skip_known:
    for line in (Path(__file__).parent / "corpus-known.txt").read_text().splitlines():
        if line and not line.startswith("#"):
            known.add(line.split("|")[0])
rx = re.compile(a.pattern, re.I)
files = [a.path] if a.path.is_file() else sorted(a.path.glob("*.json"))
for f in files:
    if f.stem in known:
        continue
    r = json.loads(f.read_text())
    tests = r.get("tests") or []
    out = []
    for x in (r.get("trimmedSupport") or [])[:a.per]:
        if rx.search(f.stem + " [trimmed] " + x):
            out.append(f"  [trimmed] {x}")
    for d in r.get("dropped") or []:
        if d.get("reason") == "dependency":
            continue
        text = f"  [compile] {d.get('file')}: {d.get('error')}"
        if d.get("generated"):
            text += f"\n      {d['generated']}"
        n = sum(1 for t in tests if t.get("blockedBy") == d.get("file"))
        if rx.search(f.stem + text):
            out.append(text + (f"\n      blocks {n} tests" if n else ""))
    shown = 0
    for t in tests:
        if t.get("status") in ("pass", "blocked") or t.get("blockedBy"):
            continue
        text = f"  [{t.get('status')}] {t.get('class')}.{t.get('method')}: {t.get('error')}"
        for k in ("detail", "source", "location"):
            if t.get(k):
                text += f"\n      {t[k]}"
        if rx.search(f.stem + text):
            shown += 1
            if shown <= a.per:
                out.append(text)
    if shown > a.per:
        out.append(f"  ... {shown - a.per} more")
    if out:
        s = r.get("summary") or {}
        print(f"{f.stem} ({s.get('passed')}/{s.get('total')})")
        print("\n".join(out))
