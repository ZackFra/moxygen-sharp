"""Offline tests for scripts/org_check.py. Run: python3 -B -m unittest discover -s tests/org_check"""
import base64
import contextlib
import io
import json
import os
import stat
import sys
import tempfile
import threading
import unittest
import xml.etree.ElementTree as ET
import zipfile
from http.server import BaseHTTPRequestHandler, HTTPServer
from xml.sax.saxutils import escape

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
sys.path.insert(0, os.path.join(ROOT, "scripts"))
import org_check as oc  # noqa: E402

TOKEN = "fake-token-123"


def apex(name, body="", test=True):
    if test:
        return f"@IsTest\nprivate class {name} {{\n  @IsTest static void check() {{ {body} }}\n}}\n"
    return f"public class {name} {{ {body} }}\n"


def simulate(files, tests):
    """Behaviour is driven by markers in the source."""
    src = {os.path.splitext(os.path.basename(p))[0]: t for p, t in files.items() if p.endswith((".cls", ".trigger"))}
    comp = [{"fullName": n, "problem": "Unexpected token", "lineNumber": 3, "problemType": "Error"}
            for n, t in src.items() if "BAD_COMPILE" in t]
    if comp:
        return {"success": False, "details": {"componentFailures": comp}}
    if any("BOOM" in t for t in src.values()):
        return {"success": False, "errorMessage": "Unexpected Error"}
    fails = [{"name": n, "methodName": "check", "message": "System.AssertException"} for n in tests if "BAD_TEST" in src[n]]
    oks = [{"name": n, "methodName": "check"} for n in tests if "BAD_TEST" not in src[n] and "NO_RUN" not in src[n]]
    cov = [{"name": n, "message": "Test coverage is 0%"} for n, t in src.items() if "LOW_COV" in t]
    return {"success": not fails and not cov,
            "details": {"runTestResult": {"failures": fails, "successes": oks, "codeCoverageWarnings": cov}}}


def to_xml(tag, v):
    if isinstance(v, list):
        return "".join(to_xml(tag, i) for i in v)
    if isinstance(v, dict):
        return f"<{tag}>" + "".join(to_xml(k, i) for k, i in v.items()) + f"</{tag}>"
    return f"<{tag}>{escape(str(v).lower() if isinstance(v, bool) else str(v))}</{tag}>"


class FakeOrg(BaseHTTPRequestHandler):
    def log_message(self, *a):
        pass

    def reply(self, code, body):
        self.send_response(code)
        self.end_headers()
        self.wfile.write(body.encode())

    def do_GET(self):
        assert self.headers["Authorization"] == "Bearer " + TOKEN
        self.reply(200, json.dumps({"done": True, "records": [{"Name": n} for n in self.server.existing]}))

    def do_POST(self):
        s = self.server
        tree = ET.fromstring(self.rfile.read(int(self.headers["Content-Length"])))
        ns = {"m": oc.MDAPI}
        env = f'<Envelope xmlns:s="{oc.SOAP}"><s:Body>%s</s:Body></Envelope>'
        if s.fail_after is not None and len(s.deploys) >= s.fail_after and tree.find(".//m:deploy", ns) is not None:
            return self.reply(500, env % f"<s:Fault><faultstring>INVALID_SESSION_ID {TOKEN}</faultstring></s:Fault>")
        assert tree.find(".//m:sessionId", ns).text == TOKEN
        d = tree.find(".//m:deploy", ns)
        if d is not None:
            assert d.find(".//m:checkOnly", ns).text == "true"
            assert d.find(".//m:testLevel", ns).text == "RunSpecifiedTests"
            z = zipfile.ZipFile(io.BytesIO(base64.b64decode(d.find("m:ZipFile", ns).text)))
            files = {n: z.read(n).decode() for n in z.namelist()}
            assert "package.xml" in files
            tests = [t.text for t in d.findall(".//m:runTests", ns)]
            s.deploys.append(tests)
            s.pending = simulate(files, tests)
            s.polls = 0
            res = {"id": "0Af1", "done": False}
        else:
            s.polls += 1
            res = {"done": False} if s.polls == 1 else dict(s.pending, done=True, checkOnly=True)
        self.reply(200, env % f'<r xmlns="{oc.MDAPI}">{to_xml("result", res)}</r>')


class Base(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)
        self.dir = os.path.join(self.tmp.name, "probes")
        os.mkdir(self.dir)

    def put(self, rel, text):
        p = os.path.join(self.dir, rel)
        os.makedirs(os.path.dirname(p), exist_ok=True)
        with open(p, "w") as f:
            f.write(text)

    def case(self, rel, body=""):
        self.put(rel + ".cls", apex(os.path.basename(rel), body))


class Packaging(Base):
    def test_discovery(self):
        self.case("Top")
        self.case("area/One")
        self.case("area/Multi/T")
        self.put("area/Multi/H.cls", apex("H", test=False))
        self.put("flat/H2.cls", apex("H2", test=False))
        self.case("flat/T2")
        self.assertEqual([c.key for c in oc.discover(self.dir)], ["(root)/Top", "area/One", "area/Multi", "(root)/flat"])

    def test_package(self):
        self.case("a/M/T")
        self.put("a/M/Trg.trigger", "trigger Trg on Account (before insert) {}")
        files = oc.package_files(oc.discover(self.dir), "62.0")
        self.assertEqual(set(files), {"package.xml", "classes/T.cls", "classes/T.cls-meta.xml",
                                      "triggers/Trg.trigger", "triggers/Trg.trigger-meta.xml"})
        for p, t in files.items():
            if p.endswith(".xml"):
                ET.fromstring(t)
        self.assertIn("<name>ApexTrigger</name>", files["package.xml"])

    def test_long_name(self):
        long = "A" * 50
        self.put(f"a/M/{long}.cls", apex(long, test=False))
        self.case("a/M/T", f"new {long.lower()}(); Type.forName('{long}'); // {long}\nString s = 'x {long}';")
        cases = oc.discover(self.dir)
        oc.assign_names(cases)
        new = cases[0].renames[long]
        self.assertTrue(oc.valid_name(new))
        t = cases[0].components[1].source
        self.assertIn(f"new {new}()", t)
        self.assertIn(f"forName('{new}')", t)
        self.assertIn(f"// {long}", t)
        self.assertIn(f"'x {long}'", t)

    def test_collisions(self):
        self.case("a/Same")
        self.case("b/same")
        self.case("c/Other")
        cases = oc.discover(self.dir)
        oc.assign_names(cases, {"other"})
        self.assertNotEqual(cases[2].components[0].name, "Other")
        self.assertEqual([[c.key for c in g] for g in oc.batches(cases, 10)], [["a/Same", "c/Other"], ["b/same"]])

    def test_unsupported(self):
        self.case("m/classes/T")
        self.put("m/objects/X__c.object", "<x/>")
        self.assertIn("unsupported", oc.discover(self.dir)[0].skip_reason())

    def test_dry_run(self):
        self.case("a/One")
        out = os.path.join(self.tmp.name, "pk")
        with contextlib.redirect_stdout(io.StringIO()):
            self.assertEqual(oc.main([self.dir, "--dry-run", "--out", out], env={}), 0)
        self.assertTrue(os.path.exists(os.path.join(out, "batch-001", "package.xml")))

    def test_auth_config(self):
        for env in ({}, {"SF_INSTANCE": "https://x"}, {"SF_INSTANCE": "http://example.com", "SF_ACCESS_TOKEN": "t"}):
            with self.assertRaises(oc.OrgError):
                oc.make_client(env, "62.0", 10)


class Mock:
    def __init__(self, fn=simulate):
        self.fn, self.calls = fn, []

    def deploy(self, files, tests):
        self.calls.append(tests)
        return oc.normalize(self.fn(files, tests))


class Execution(Base):
    def run_cases(self, client):
        got = {}
        oc.Runner(client, "62.0", lambda c, r: got.__setitem__(c.name, r["status"])).run(oc.discover(self.dir))
        return got

    def test_compile_retry_and_failures(self):
        self.case("a/A", "BAD_COMPILE")
        self.case("a/B", "BAD_TEST")
        self.case("a/C")
        self.case("a/D", "NO_RUN")
        m = Mock()
        self.assertEqual(self.run_cases(m), {"A": "compile-error", "B": "test-failure", "C": "pass", "D": "no-tests-run"})
        self.assertEqual(m.calls, [["A", "B", "C", "D"], ["B", "C", "D"]])

    def test_coverage_is_not_failure(self):
        self.case("a/M/T")
        self.put("a/M/H.cls", apex("H", "LOW_COV", test=False))
        self.assertEqual(self.run_cases(Mock()), {"M": "pass"})

    def test_bisect(self):
        for n in "ABCD":
            self.case(f"a/{n}", "BOOM" if n == "C" else "")
        self.assertEqual(self.run_cases(Mock()), {"A": "pass", "B": "pass", "C": "deploy-error", "D": "pass"})

    def test_dependent_error_deferred(self):
        self.case("a/A", "BAD_COMPILE")
        self.case("a/B")

        def fn(files, tests):
            r = simulate(files, tests)
            if "A" in tests:
                r["details"]["componentFailures"].append({"fullName": "B", "problem": "Dependent class is invalid: A"})
            return r
        self.assertEqual(self.run_cases(Mock(fn)), {"A": "compile-error", "B": "pass"})


class EndToEnd(Base):
    def setUp(self):
        super().setUp()
        self.srv = HTTPServer(("127.0.0.1", 0), FakeOrg)
        self.srv.deploys, self.srv.existing, self.srv.fail_after = [], [], None
        threading.Thread(target=self.srv.serve_forever, daemon=True).start()
        self.addCleanup(self.srv.server_close)
        self.addCleanup(self.srv.shutdown)
        self.env = {"SF_INSTANCE": f"http://127.0.0.1:{self.srv.server_port}", "SF_ACCESS_TOKEN": TOKEN}
        self.report = os.path.join(self.tmp.name, "r.json")
        self.local = os.path.join(self.tmp.name, "l.json")
        orig = oc.SoapClient.__init__
        oc.SoapClient.__init__ = lambda s, *a: orig(s, *a, poll=0)
        self.addCleanup(setattr, oc.SoapClient, "__init__", orig)

    def set_local(self, **kw):
        oc.save(self.local, {"cases": [{"area": "a", "name": k, "status": v, "error": None if v == "pass" else "x"}
                                       for k, v in kw.items()]})

    def cli(self, *args):
        out = io.StringIO()
        with contextlib.redirect_stdout(out), contextlib.redirect_stderr(out):
            code = oc.main([self.dir, "--report", self.report, *args], env=self.env)
        self.assertNotIn(TOKEN, out.getvalue())
        return code, out.getvalue()

    def test_verdicts(self):
        self.case("a/A")
        self.case("a/B")
        self.case("a/C", "BAD_TEST")
        self.case("a/D", "BAD_COMPILE")
        self.srv.existing = ["A"]
        self.set_local(A="pass", B="runtime-error", C="pass", D="compile-error")
        code, out = self.cli("--local-report", self.local, "--strict")
        self.assertEqual(code, 1, out)
        r = oc.load(self.report)
        self.assertEqual([c["verdict"] for c in r["cases"]], oc.VERDICTS)
        self.assertIn("A", r["cases"][0]["renamed"])
        self.assertIn("runtime gap", out)
        self.assertNotIn(TOKEN, oc.read(self.report))

    def test_resume(self):
        self.case("a/A")
        self.case("a/B")
        self.set_local(A="pass", B="pass")
        self.srv.fail_after = 1
        code, out = self.cli("--local-report", self.local, "--batch-size", "1")
        self.assertEqual(code, 2)
        self.assertIn("INVALID_SESSION_ID", out)
        self.assertFalse(oc.load(self.report)["complete"])
        self.srv.fail_after = None
        code, out = self.cli("--resume", "--batch-size", "1")
        self.assertEqual(code, 0, out)
        self.assertEqual(self.srv.deploys, [["A"], ["B"]])
        self.case("a/A", "int x;")
        self.cli("--resume", "--local-report", self.local)
        self.assertEqual(self.srv.deploys[-1], ["A"])


class SfCli(Base):
    def test_sf(self):
        exe = os.path.join(self.tmp.name, "sf")
        log = os.path.join(self.tmp.name, "args")
        payload = json.dumps({"status": 1, "result": {"success": False, "done": True, "details": {
            "runTestResult": {"failures": {"name": "A", "methodName": "check", "message": "no"}}}}})
        with open(exe, "w") as f:
            f.write(f"#!/bin/sh\necho \"$@\" > {log}\ntest -f pkg/package.xml || exit 9\necho '{payload}'\nexit 1\n")
        os.chmod(exe, os.stat(exe).st_mode | stat.S_IEXEC)
        self.case("a/A")
        r = oc.SfClient("dev", "62.0", 120, exe=exe).deploy(oc.package_files(oc.discover(self.dir), "62.0"), ["A"])
        self.assertEqual(r["failures"][0]["name"], "A")
        args = oc.read(log)
        for flag in ("--dry-run", "--test-level RunSpecifiedTests", "--tests A", "--target-org dev"):
            self.assertIn(flag, args)


if __name__ == "__main__":
    unittest.main()
