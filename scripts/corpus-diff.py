#!/usr/bin/env python3
"""Compare two `scripts/corpus.sh --run` caches: scripts/corpus-diff.py BEFORE AFTER [--strict] [--skip-known]

Prints per-project deltas and every test that passed before and no longer passes.
Also lists generated support code that no longer compiles; `moxygen-sharp test` fails on it outright.
With --strict, exits 1 when any test regressed or support code was newly trimmed.
With --skip-known, regressions in projects listed in corpus-known.txt are counted but not listed or fatal.
"""
import json
import sys
from pathlib import Path


def reports(root):
    root = Path(root)
    return root / "run-reports" if (root / "run-reports").is_dir() else root


def load(path):
    data = json.loads(path.read_text())
    return data["summary"], {f"{t['class']}.{t['method']}": t for t in data.get("tests", [])}, data.get("trimmedSupport") or []


def main(argv):
    strict = "--strict" in argv
    known = set()
    if "--skip-known" in argv:
        for line in (Path(__file__).parent / "corpus-known.txt").read_text().splitlines():
            if line.strip() and not line.startswith("#"):
                known.add(line.split("|")[0])
    args = [a for a in argv if a not in ("--strict", "--skip-known")]
    if len(args) != 2:
        print(__doc__, file=sys.stderr)
        return 2
    before, after = map(reports, args)
    names = sorted({p.name for p in before.glob("*.json")} & {p.name for p in after.glob("*.json")})
    if not names:
        print("No projects in common", file=sys.stderr)
        return 2
    totals = [0, 0, 0, 0]
    regressions = []
    skipped = 0
    trimmed = []
    print(f"{'project':28} {'runnable':>16} {'passed':>16} {'regressed':>10}")
    for name in names:
        (s0, t0, x0), (s1, t1, x1) = load(before / name), load(after / name)
        trimmed += [f"  {name[:-5]}: {x}" for x in x1 if x not in x0][:3]
        lost = [k for k, t in t0.items() if t["status"] == "pass" and t1.get(k, {}).get("status") != "pass"]
        if name[:-5] in known:
            skipped += len(lost)
            lost = []
        for k in lost:
            t = t1.get(k, {})
            why = t.get("error") or t.get("blockedBy") or t.get("status") or "missing"
            regressions.append(f"  {name[:-5]}/{k}: {str(why)[:200]}")
        row = [s0["runnable"], s1["runnable"], s0["passed"], s1["passed"]]
        totals = [a + b for a, b in zip(totals, row)]
        show(name[:-5], row, len(lost))
    show("ALL", totals, len(regressions))
    if regressions:
        print("\nRegressions:\n" + "\n".join(regressions))
    if trimmed:
        print("\nNewly trimmed support code:\n" + "\n".join(trimmed))
    if skipped:
        print(f"Skipped {skipped} regressions in known projects")
    return 1 if strict and (regressions or trimmed) else 0


def show(name, r, lost):
    print(f"{name:28} {f'{r[0]} -> {r[1]}':>16} {f'{r[2]} -> {r[3]}':>16} {lost:>10}")


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
