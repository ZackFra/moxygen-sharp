#!/usr/bin/env python3
"""Find Apex string literals that the transpiler altered.

Usage: scripts/literal-audit.py [--top N] [--jobs N] APEX_DIR...
Transpiles each directory and reports literals missing from the generated C#,
grouped by the word that changed.
"""
import argparse, collections, difflib, os, re, subprocess, sys, tempfile
from concurrent.futures import ThreadPoolExecutor

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
APEX = re.compile(r"//[^\n]*|/\*.*?\*/|(@\w+\s*\(|\[\s*(?i:select|find)\b)|'((?:\\.|[^'\\\n])*)'", re.S)
CS = re.compile(r'//[^\n]*|/\*.*?\*/|@"((?:""|[^"])*)"|"((?:\\.|[^"\\\n])*)"|\'(?:\\.|[^\'\\\n])\'', re.S)
SKIP = re.compile(r"\b(select|from|where|order by|limit|find)\b", re.I)


def unescape(s):
    return re.sub(r"\\(.)", lambda m: {"n": "\n", "t": "\t", "r": "\r"}.get(m.group(1), m.group(1)), s)


def literals(apex):
    """Yields literals outside annotations and inline queries."""
    i = 0
    while (m := APEX.search(apex, i)):
        i = m.end()
        if m.group(2) is not None:
            yield m.group(2)
        elif m.group(1):
            o, c = ("(", ")") if m.group(1)[0] == "@" else ("[", "]")
            depth = 1
            while depth and i < len(apex):
                n = APEX.match(apex, i)
                if n and not n.group(1):
                    i = n.end()
                    continue
                depth += (apex[i] == o) - (apex[i] == c)
                i += 1


def transpiler():
    for cfg in ("Debug", "Release"):
        p = os.path.join(ROOT, "src/MoxygenSharp.Transpiler/bin", cfg, "net10.0/MoxygenSharp.Transpiler.dll")
        if os.path.exists(p):
            return p
    sys.exit("Build src/MoxygenSharp.Transpiler first")


def audit(src):
    found = []
    with tempfile.TemporaryDirectory() as out:
        try:
            subprocess.run(["dotnet", transpiler(), src, out, "UserApex", "--tests"],
                           capture_output=True, timeout=300)
        except subprocess.TimeoutExpired:
            print(f"warning: timed out on {src}", file=sys.stderr)
            return found
        generated = {f[:-3].lower(): os.path.join(out, f) for f in os.listdir(out) if f.endswith(".cs")}
        if not generated:
            print(f"warning: nothing transpiled from {src}", file=sys.stderr)
        for d, _, files in os.walk(src, followlinks=True):
            for f in files:
                if not f.endswith(".cls") or f[:-4].lower() not in generated:
                    continue
                apex = open(os.path.join(d, f), errors="replace").read()
                cs = open(generated[f[:-4].lower()], errors="replace").read()
                have = set()
                for m in CS.finditer(cs):
                    if m.group(1) is not None:
                        have.add(m.group(1).replace('""', '"'))
                    elif m.group(2) is not None:
                        have.add(unescape(m.group(2)))
                raw = [r for r in literals(apex) if "\\u" not in r]
                source = {unescape(r) for r in raw}
                extra = [h for h in have - source if len(h) < 400 and not SKIP.search(h)]
                for lit in sorted(source - have):
                    if len(lit.strip()) < 2 or SKIP.search(lit):
                        continue
                    near = difflib.get_close_matches(lit, [h for h in extra if abs(len(h) - len(lit)) < 60], 1, 0.7)
                    found.append((os.path.join(d, f), lit, near[0] if near else None))
    return found


def key(a, b):
    if b is None:
        return "(missing)"
    if a.lower() == b.lower():
        return "(case)"
    ta, tb = re.findall(r"\w+|\W", a), re.findall(r"\w+|\W", b)
    for op, i, j, k, l in difflib.SequenceMatcher(None, ta, tb).get_opcodes():
        if op != "equal":
            return f"{''.join(ta[i:j])} -> {''.join(tb[k:l])}"
    return "?"


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("dirs", nargs="+")
    ap.add_argument("--top", type=int, default=40)
    ap.add_argument("--jobs", type=int, default=3)
    ap.add_argument("--missing", action="store_true", help="also show literals with no close match")
    a = ap.parse_args()
    os.environ["PATH"] = os.path.expanduser("~/.dotnet") + os.pathsep + os.environ["PATH"]
    groups = collections.defaultdict(list)
    with ThreadPoolExecutor(a.jobs) as ex:
        for res in ex.map(audit, a.dirs):
            for f, x, y in res:
                groups[key(x, y)].append((f, x, y))
    missing = groups.pop("(missing)", [])
    print(f"{sum(map(len, groups.values()))} altered, {len(missing)} unmatched")
    if a.missing and missing:
        groups["(missing)"] = missing
    for k, v in sorted(groups.items(), key=lambda kv: -len(kv[1]))[: a.top]:
        print(f"{len(v):5}  {k}")
        for f, x, y in v[: 50 if k == "(missing)" else 3]:
            print(f"       {f}: {x[:100]!r} => {(y or '')[:100]!r}")


if __name__ == "__main__":
    main()
