#!/usr/bin/env python3
"""Evaluate Apex snippets in a Salesforce org and locally, and compare the values.

Usage: scripts/org-eval.py [SNIPPET ...] [-f FILE] [--api-version V] [--cache FILE] [--diff]
A snippet is an expression, or statements ending in `return <value>;`.
FILE separates snippets with a line containing only `---`.
A snippet written `MEMBERS /*body*/ BODY` declares inner classes and static members before the body.
--cache keeps org results in FILE and only reruns the local side for known snippets.
MOXYGEN_ORG_CACHE names a shared cache used when --cache is absent.
--diff prints only the mismatches. --local evaluates snippets without an org.
--brief prints each snippet without the prefix it shares with the others and clips long lines.
--record FILE appends matching results to FILE as JSON lines. --replay FILE... reruns recorded
snippets locally, without an org, and prints the ones that no longer match.
--json FILE writes every comparison as a JSON line. --since FILE keeps only the snippets that
differed in such an earlier FILE, and --grep REGEX keeps the snippets that match.
--mask-ids replaces record Ids in both results with <ID>, so messages that quote an Id can match and be recorded.
--record-max N records at most N evenly spaced new matches.
With MOXYGEN_ORG_CACHE set, each comparison is appended to CACHE.gaps.jsonl; --gaps [REGEX]
lists the cached snippets whose latest local result differed, ready to rerun with -f.
--project DIR evaluates every snippet inside a copy of DIR, which may hold custom objects and other
metadata, triggers and helper classes. --record then stores the fixture in the same file.
--jobs (or MOXYGEN_GOLDEN_JOBS) sets how many replay batches run at once.
Uses the same credentials as scripts/org-check.sh.
"""
from concurrent.futures import ThreadPoolExecutor
import argparse, hashlib, json, os, re, subprocess, sys, tempfile

MARK = "@@EVAL@@"
FIXTURE = None  # Files of the --project fixture.


def fixture_eval(files, snippets, version, cached):
    sys.dont_write_bytecode = True
    sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
    import org_project
    return org_project.evaluate(files, snippets, version, cached, source, result, Status)


def body(snippet):
    s = snippet.strip()
    if not re.search(r"\breturn\b", s):
        s = "return " + s.rstrip(";") + ";"
    return s


def source(name, snippet):
    members, sep, rest = body(snippet).partition("/*body*/")
    if not sep:
        members, rest = "", members
    return f"""@IsTest
private class {name} {{
{members}
    static Object value() {{
{rest}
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
    return Status(f"[{status}] {err.strip()}")


class Status(str):
    """A probe status such as [compile-error]. Evaluated values may start with a bracket too."""


def failed(value):
    return isinstance(value, Status) or value.startswith("[compile-error]")


def evaluate(root, snippets, version, cached, built=False):
    """Return {index: (org, local)} for the given {index: snippet} mapping."""
    if not snippets:
        return {}
    if FIXTURE is not None:
        return fixture_eval(FIXTURE, snippets, version, cached)
    with tempfile.TemporaryDirectory() as tmp:
        area = os.path.join(tmp, "cases", "eval")
        os.makedirs(area)
        names = {f"ProbeEval{i:03d}": i for i in snippets}
        for n, i in names.items():
            open(os.path.join(area, n + ".cls"), "w").write(source(n, snippets[i]))
        report = os.path.join(tmp, "report.json")
        cmd = [os.path.join(root, "probe.sh" if cached is not None else "org-check.sh"), os.path.join(tmp, "cases"), "--report", report]
        if built:  # Parallel callers share one build.
            dll = os.path.join(root, "..", "src", "MoxygenSharp.Cli", "bin", "Debug", "net10.0", "moxygen-sharp.dll")
            cmd[0:1] = ["dotnet", dll, "probe"]
        cmd += ["--timeout", "60"]
        if version and cached is None:
            cmd += ["--api-version", version]
        run = subprocess.run(cmd, capture_output=True, text=True)
        if not os.path.exists(report):
            sys.stderr.write(run.stdout + run.stderr)
            sys.exit(2)
        cases = {c["name"]: c for c in json.load(open(report))["cases"]}
    out = {}
    for n, i in names.items():
        c = cases.get(n, {})
        out[i] = (cached[i], result(c)) if cached is not None else (result(c.get("org")), result(c.get("local")))
    return out


def evaluate_cached(root, snippets, version, cached, jobs):
    """Evaluate locally in parallel batches against known org results."""
    if FIXTURE is not None:
        return fixture_eval(FIXTURE, snippets, version, cached)
    os.environ["PATH"] = os.path.expanduser("~/.dotnet") + os.pathsep + os.environ.get("PATH", "")
    os.environ["MSBUILDDISABLENODEREUSE"] = "1"
    build = subprocess.run(["dotnet", "build", os.path.join(root, "..", "src", "MoxygenSharp.Cli"), "--nologo", "-v", "quiet", "-clp:ErrorsOnly"], capture_output=True, text=True)
    if build.returncode:
        sys.stderr.write(build.stdout + build.stderr)
        sys.exit(2)
    order = list(snippets)
    size = max(100, min(300, -(-len(order) // max(1, jobs))))
    parts = [{i: snippets[i] for i in order[start:start + size]} for start in range(0, len(order), size)]
    results = {}
    with ThreadPoolExecutor(max(1, jobs)) as pool:
        for done in pool.map(lambda part: evaluate(root, part, version, {i: cached[i] for i in part}, True), parts):
            results.update(done)
    return results


def mask(value):
    if isinstance(value, Status):
        return value
    return re.sub(r"(?<![A-Za-z0-9_])0[0-9A-Za-z]{14}(?:[A-Za-z0-9]{3})?(?![A-Za-z0-9_])",
                  lambda m: "<ID>" if len(re.findall(r"\d", m.group())) >= 4 else m.group(), value)


def read_jsonl(name):
    return [json.loads(l) for l in open(name) if l.strip()] if os.path.exists(name) else []


def spread(items, n):
    return items if n is None or len(items) <= n else [items[i * len(items) // n] for i in range(n)]


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("snippets", nargs="*")
    ap.add_argument("-f", "--file")
    ap.add_argument("--api-version")
    ap.add_argument("--cache")
    ap.add_argument("--diff", action="store_true")
    ap.add_argument("--local", action="store_true")
    ap.add_argument("--brief", action="store_true")
    ap.add_argument("--record")
    ap.add_argument("--replay", nargs="+")
    ap.add_argument("--jobs", type=int, default=int(os.environ.get("MOXYGEN_GOLDEN_JOBS", "3")))
    ap.add_argument("--json")
    ap.add_argument("--since")
    ap.add_argument("--grep")
    ap.add_argument("--record-max", type=int)
    ap.add_argument("--mask-ids", action="store_true")
    ap.add_argument("--project")
    ap.add_argument("--gaps", nargs="?", const="")
    a = ap.parse_args()
    global FIXTURE
    tag = ""
    if a.project:
        if not os.path.isdir(a.project):
            ap.error(f"no such directory: {a.project}")
        sys.dont_write_bytecode = True
        sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
        import org_project
        FIXTURE = org_project.load(a.project)
        tag = org_project.digest(FIXTURE)
    if a.gaps is not None:
        cache_file = a.cache or os.environ.get("MOXYGEN_ORG_CACHE") or ap.error("--gaps needs a cache")
        latest = {c["snippet"]: c for c in read_jsonl(cache_file + ".gaps.jsonl")}
        gaps = [k for k, c in latest.items() if c["org"] != c["local"] and re.search(a.gaps, k + "\n" + c["org"] + "\n" + c["local"], re.I)]
        print("\n---\n".join(gaps))
        print(f"{len(gaps)} of {len(latest)} known snippets differ", file=sys.stderr)
        return 0
    if a.replay:
        cases, masked, fixtures = {}, set(), {}
        for name in a.replay:
            for line in open(name):
                if line.strip():
                    c = json.loads(line)
                    if "fixture" in c:
                        fixtures[c["fixture"]] = c["files"]
                        continue
                    key = (c.get("project", ""), c["snippet"])
                    cases[key] = c["org"]
                    if c.get("mask"):
                        masked.add(key)
        keys = list(cases)
        snippets = [k[1] for k in keys]
        root = os.path.dirname(os.path.abspath(__file__))
        results = {}
        for group in sorted({k[0] for k in keys}):
            FIXTURE = fixtures[group] if group else None
            part = {i: snippets[i] for i, k in enumerate(keys) if k[0] == group}
            results.update(evaluate_cached(root, part, a.api_version, {i: cases[keys[i]] for i in part}, a.jobs))
        for i, k in enumerate(keys):
            if k in masked:
                results[i] = (results[i][0], mask(results[i][1]))
        bad = [i for i in results if results[i][0] != results[i][1]]
        for i in bad:
            print("DIFF  " + " ".join(snippets[i].split()))
            print(f"  org:   {results[i][0]}\n  local: {results[i][1]}")
        print(f"{len(snippets) - len(bad)}/{len(snippets)} match")
        return 1 if bad else 0
    snippets = list(a.snippets)
    if a.file:
        snippets += [s for s in re.split(r"(?m)^---\s*$", open(a.file).read()) if s.strip()]
    if a.since:
        snippets += [c["snippet"] for c in read_jsonl(a.since) if c["org"] != c["local"]]
    if a.grep:
        snippets = [s for s in snippets if re.search(a.grep, s, re.I)]
    if not snippets:
        ap.error("no snippets given")
    root = os.path.dirname(os.path.abspath(__file__))
    shown = [" ".join(s.split()) for s in snippets]
    clip = (lambda t: t if len(t) <= 400 else t[:400] + "...") if a.brief else (lambda t: t)
    if a.brief and len(shown) > 1:
        prefix = os.path.commonprefix(shown)
        cut = prefix.rfind(";") + 1
        if cut:
            print("prefix " + prefix[:cut])
            shown = [s[cut:].strip() for s in shown]
    if a.local:
        every = dict(enumerate(snippets))
        for i, (_, local) in evaluate(root, every, a.api_version, {i: "" for i in every}).items():
            print(f"{clip(shown[i])}\n  local: {clip(local)}")
        return 0
    a.cache = a.cache or os.environ.get("MOXYGEN_ORG_CACHE")
    cache = json.load(open(a.cache)) if a.cache and os.path.exists(a.cache) else {}
    keys = [hashlib.sha1(((a.api_version or "") + ("@" + tag if tag else "") + "\0" + body(s)).encode()).hexdigest() for s in snippets]
    known = {i: cache[k] for i, k in enumerate(keys) if k in cache}
    batch = {i: snippets[i] for i in known}
    results = evaluate_cached(root, batch, a.api_version, known, a.jobs) if len(batch) > 100 else evaluate(root, batch, a.api_version, known)
    fresh = evaluate(root, {i: s for i, s in enumerate(snippets) if i not in known}, a.api_version, None)
    results.update(fresh)
    if a.cache and fresh:
        for i, (org, _) in fresh.items():
            if not failed(org) or org.startswith("[compile-error]"):
                cache[keys[i]] = org
        if os.path.exists(a.cache):  # Keep entries other processes added meanwhile.
            cache = {**json.load(open(a.cache)), **cache}
        with open(a.cache + f".{os.getpid()}", "w") as out:
            json.dump(cache, out, indent=0)
        os.replace(a.cache + f".{os.getpid()}", a.cache)
    if a.mask_ids:
        results = {i: (mask(o), mask(l)) for i, (o, l) in results.items()}
    rows = [{"snippet": body(s), "org": results[i][0], "local": results[i][1]} for i, s in enumerate(snippets)]
    lines = "".join(json.dumps(c) + "\n" for c in rows)
    if a.json:
        open(a.json, "w").write(lines)
    if a.cache and a.cache == os.environ.get("MOXYGEN_ORG_CACHE") and not a.api_version and not tag:
        with open(a.cache + ".gaps.jsonl", "a") as out:
            out.write(lines)
    if a.record:
        old = read_jsonl(a.record)
        seen = {c["snippet"] for c in old if "snippet" in c and c.get("project", "") == tag}
        new = {}
        for i, s in enumerate(snippets):
            org, local = results[i]
            if org == local and not failed(org) and body(s) not in seen:
                new[body(s)] = org
        with open(a.record, "a") as out:
            if tag and new and not any(c.get("fixture") == tag for c in old):
                out.write(json.dumps({"fixture": tag, "files": FIXTURE}) + "\n")
            for k, org in spread(list(new.items()), a.record_max):
                out.write(json.dumps({"snippet": k, "org": org, **({"mask": True} if a.mask_ids else {}), **({"project": tag} if tag else {})}) + "\n")
    differ = 0
    for i, s in enumerate(snippets):
        org, local = results[i]
        same = org == local
        differ += not same
        if same and a.diff:
            continue
        print(("same  " if same else "DIFF  ") + clip(shown[i]))
        print(f"  org:   {clip(org)}")
        if not same:
            print(f"  local: {clip(local)}")
    print(f"{len(snippets) - differ}/{len(snippets)} match")
    return 1 if differ else 0


if __name__ == "__main__":
    sys.exit(main())
