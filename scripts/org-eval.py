#!/usr/bin/env python3
"""Evaluate Apex snippets in a Salesforce org and locally, and compare the values.

Usage: scripts/org-eval.py [SNIPPET ...] [-f FILE] [--api-version V]
A snippet is an expression, or statements ending in `return <value>;`.
FILE separates snippets with a line containing only `---`.
Uses the same credentials as scripts/org-check.sh.
"""
import argparse, json, os, re, subprocess, sys, tempfile

MARK = "@@EVAL@@"


def body(snippet):
    s = snippet.strip()
    if not re.search(r"\breturn\b", s):
        s = "return " + s.rstrip(";") + ";"
    return s


def source(name, snippet):
    return f"""@IsTest
private class {name} {{
    static Object value() {{
{body(snippet)}
    }}
    @IsTest
    static void check() {{
        String shown;
        try {{
            Object v = value();
            shown = v == null ? 'null' : String.valueOf(v);
        }} catch (Exception e) {{
            shown = 'throws ' + e.getTypeName() + ': ' + e.getMessage();
        }}
        Assert.fail('{MARK}' + shown + '{MARK}');
    }}
}}
"""


def result(side):
    err = (side or {}).get("error") or (side or {}).get("status") or "no result"
    m = re.search(re.escape(MARK) + "(.*)" + re.escape(MARK), err, re.S)
    if m:
        return m.group(1)
    if MARK in err:  # Long assertion messages are truncated.
        return err.split(MARK, 1)[1].strip()
    status = (side or {}).get("status")
    if status in ("test-failure", "runtime-error"):  # Fatal errors escape the catch block.
        m = re.match(r"check: (?:System\.)?(\w+Exception): (.*)", err.strip(), re.S)
        if m:
            return f"fatal {m.group(1)}: {m.group(2)}"
    return f"[{status}] {err.strip()}"


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("snippets", nargs="*")
    ap.add_argument("-f", "--file")
    ap.add_argument("--api-version")
    a = ap.parse_args()
    snippets = list(a.snippets)
    if a.file:
        snippets += [s for s in re.split(r"(?m)^---\s*$", open(a.file).read()) if s.strip()]
    if not snippets:
        ap.error("no snippets given")
    root = os.path.dirname(os.path.abspath(__file__))
    with tempfile.TemporaryDirectory() as tmp:
        area = os.path.join(tmp, "cases", "eval")
        os.makedirs(area)
        names = [f"ProbeEval{i:03d}" for i in range(len(snippets))]
        for n, s in zip(names, snippets):
            open(os.path.join(area, n + ".cls"), "w").write(source(n, s))
        report = os.path.join(tmp, "report.json")
        cmd = [os.path.join(root, "org-check.sh"), os.path.join(tmp, "cases"), "--report", report]
        if a.api_version:
            cmd += ["--api-version", a.api_version]
        run = subprocess.run(cmd, capture_output=True, text=True)
        if not os.path.exists(report):
            sys.stderr.write(run.stdout + run.stderr)
            return 2
        cases = {c["name"]: c for c in json.load(open(report))["cases"]}
    differ = 0
    for n, s in zip(names, snippets):
        c = cases.get(n, {})
        org, local = result(c.get("org")), result(c.get("local"))
        same = org == local
        differ += not same
        print(("same  " if same else "DIFF  ") + " ".join(s.split()))
        print(f"  org:   {org}")
        if not same:
            print(f"  local: {local}")
    print(f"{len(snippets) - differ}/{len(snippets)} match")
    return 1 if differ else 0


if __name__ == "__main__":
    sys.exit(main())
