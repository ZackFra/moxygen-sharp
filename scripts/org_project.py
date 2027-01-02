"""Evaluate org-eval snippets together with a fixture project (metadata, triggers, helper classes)."""
import base64, hashlib, json, os, re, shutil, subprocess, sys, tempfile
from concurrent.futures import ThreadPoolExecutor

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import org_check as oc

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
CLI = os.path.join(ROOT, "src", "MoxygenSharp.Cli")
DLL = os.path.join(CLI, "bin", "Debug", "net10.0", "moxygen-sharp.dll")
NAME = re.compile(r"ProbeEval(\d+)")


def load(directory):
    """Fixture files as {relative path: base64 text}."""
    files = {}
    for path in oc.walk(directory):
        with open(path, "rb") as f:
            files[os.path.relpath(path, directory).replace(os.sep, "/")] = base64.b64encode(f.read()).decode()
    return files


def digest(files):
    return hashlib.sha1(json.dumps(files, sort_keys=True).encode()).hexdigest()[:16]


def build():
    os.environ["PATH"] = os.path.expanduser("~/.dotnet") + os.pathsep + os.environ.get("PATH", "")
    os.environ["MSBUILDDISABLENODEREUSE"] = "1"
    p = subprocess.run(["dotnet", "build", CLI, "--nologo", "-v", "quiet", "-clp:ErrorsOnly"], capture_output=True, text=True)
    if p.returncode:
        sys.stderr.write(p.stdout + p.stderr)
        sys.exit(2)


def write(root, files, snippets, source):
    shutil.rmtree(root, ignore_errors=True)
    os.makedirs(os.path.join(root, "classes"))
    for rel, data in files.items():
        path = os.path.normpath(os.path.join(root, rel))
        if not path.startswith(root + os.sep):
            sys.exit(f"fixture path escapes the project: {rel}")
        os.makedirs(os.path.dirname(path), exist_ok=True)
        with open(path, "wb") as f:
            f.write(base64.b64decode(data))
    for i, s in snippets.items():
        with open(os.path.join(root, "classes", f"ProbeEval{i:03d}.cls"), "w") as f:
            f.write(source(f"ProbeEval{i:03d}", s))


def org(files, snippets, version, source, result, Status):
    version = version or "62.0"
    oc.flat = lambda text, limit=0: re.sub(r"\s+", " ", str(text or "")).strip()
    out, todo = {}, dict(snippets)
    try:
        client, _ = oc.make_client(os.environ, version, 1800)
        with tempfile.TemporaryDirectory() as tmp:
            root = os.path.join(tmp, "proj")
            while todo:
                write(root, files, todo, source)
                case = oc.Case("eval", root, True)
                if case.skip_reason():
                    sys.exit(case.skip_reason())
                r = client.deploy(oc.package_files([case], version), [f"ProbeEval{i:03d}" for i in todo])
                if not r["compile"]:
                    for f in r["failures"]:
                        m = NAME.fullmatch(f["name"])
                        if m:
                            out[int(m[1])] = result({"status": "test-failure", "error": f["message"]})
                    if not r["failures"]:
                        sys.exit("deploy failed: " + (r["error"] or "org ran no tests"))
                    break
                for f in r["compile"]:
                    m = NAME.fullmatch(f["name"])
                    if not m or int(m[1]) not in snippets:
                        sys.exit("fixture does not deploy: " + "; ".join(x["message"] for x in r["compile"][:5]))
                    i = int(m[1])
                    todo.pop(i, None)
                    out.setdefault(i, Status(f"[compile-error] {f['message']}"))
    except oc.OrgError as e:
        sys.exit(str(e))
    return {i: out.get(i, Status("[no-tests-run]")) for i in snippets}


def local(files, snippets, source, result, Status):
    out, todo = {}, dict(snippets)
    with tempfile.TemporaryDirectory() as tmp:
        root = os.path.join(tmp, "proj")
        while todo:
            write(root, files, todo, source)
            try:
                p = subprocess.run(["dotnet", DLL, "test", root], capture_output=True, text=True, timeout=600)
            except subprocess.TimeoutExpired:
                out.update({i: Status("[timeout]") for i in todo})
                break
            text = p.stdout + "\n" + p.stderr
            for m in re.finditer(r"^FAIL ProbeEval(\d+)\.check: (.*?)(?=^(?:PASS|FAIL) \w+\.\w+|^\d+ passed, \d+ failed)", text, re.M | re.S):
                i = int(m[1])
                if i in todo:
                    out[i] = result({"status": "test-failure", "error": "check: " + re.sub(r"\s+", " ", m[2]).strip()})
                    del todo[i]
            if not todo:
                break
            dropped = False
            for line in text.splitlines():
                m = re.search(r"ProbeEval(\d+)\.(?:cs|cls)", line)
                if m and ("error" in line or line.startswith("FAIL")) and int(m[1]) in todo:
                    i = int(m[1])
                    del todo[i]
                    out[i] = Status("[compile-error] " + re.sub(r"^.*?(?:error |\.cls: )", "", re.sub(r" \[[^\]]*\.csproj\]", "", line)).strip()[:400])
                    dropped = True
            if not dropped:
                out.update({i: Status("[error] " + text.strip()[-600:]) for i in todo})
                break
    return out


def evaluate(files, snippets, version, cached, source, result, Status):
    if not snippets:
        return {}
    build()
    if cached is not None:
        loc = local(files, snippets, source, result, Status)
        return {i: (cached[i], loc[i]) for i in snippets}
    with ThreadPoolExecutor(1) as pool:  # The local build overlaps the deploy.
        pending = pool.submit(local, files, snippets, source, result, Status)
        remote = org(files, snippets, version, source, result, Status)
        loc = pending.result()
    return {i: (remote[i], loc[i]) for i in snippets}
