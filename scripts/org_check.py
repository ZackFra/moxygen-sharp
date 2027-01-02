#!/usr/bin/env python3
"""Validate compatibility probes against a Salesforce org and diff with the local runtime.

Every deploy is check-only (checkOnly=true, testLevel=RunSpecifiedTests), so nothing
is saved in the org. Standard library only.
"""
import argparse
import base64
import hashlib
import io
import json
import mimetypes
import os
import re
import shutil
import subprocess
import sys
import tempfile
import time
import urllib.error
import urllib.parse
import urllib.request
import xml.etree.ElementTree as ET
import zipfile
from xml.sax.saxutils import escape

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
MDAPI = "http://soap.sforce.com/2006/04/metadata"
SOAP = "http://schemas.xmlsoap.org/soap/envelope/"
MAX_NAME = 40
KINDS = {".cls": ("classes", "ApexClass"), ".trigger": ("triggers", "ApexTrigger")}
VERDICTS = ["agree", "local-only-failure", "org-only-failure", "both-fail"]
LABELS = {
    "agree": "agree",
    "local-only-failure": "local-only failure (runtime gap)",
    "org-only-failure": "org-only failure (wrong probe)",
    "both-fail": "both fail",
    "skipped": "skipped",
    "unknown": "unknown",
}
TEST_RE = re.compile(r"@istest|\btestmethod\b", re.I)
# Comments, multiline strings, strings, identifiers.
TOKEN_RE = re.compile(r"//[^\n]*|/\*.*?(?:\*/|\Z)|'''.*?(?:'''|\Z)|'(?:\\.|[^'\\\n])*'?|[A-Za-z_][A-Za-z0-9_]*", re.S)


class OrgError(Exception):
    """An error that stops the run. Messages must never contain credentials."""


def flat(text, limit=400):
    text = re.sub(r"\s+", " ", str(text or "")).strip()
    return text if len(text) <= limit else text[:limit] + "..."


def read(path):
    with open(path, encoding="utf-8-sig", errors="replace") as f:
        return f.read()


# ---------------------------------------------------------------- discovery

class Component:
    def __init__(self, path):
        self.path = path
        self.original, self.ext = os.path.splitext(os.path.basename(path))
        self.folder, self.kind = KINDS[self.ext]
        self.name = self.original
        self.source = read(path)

    @property
    def is_test(self):
        return self.ext == ".cls" and bool(TEST_RE.search(strip_code(self.source)))


# ---------------------------------------------------------------- metadata

META_EXT = ("-meta.xml", ".object", ".field", ".labels", ".resource", ".approvalProcess")
# folder -> (Metadata API type, file extension)
META_KINDS = {
    "customMetadata": ("CustomMetadata", "md"),
    "customPermissions": ("CustomPermission", "customPermission"),
    "globalValueSets": ("GlobalValueSet", "globalValueSet"),
    "standardValueSets": ("StandardValueSet", "standardValueSet"),
    "permissionsets": ("PermissionSet", "permissionset"),
    "permissionsetgroups": ("PermissionSetGroup", "permissionsetgroup"),
    "flows": ("Flow", "flow"),
    "flowDefinitions": ("FlowDefinition", "flowDefinition"),
    "groups": ("Group", "group"),
    "roles": ("Role", "role"),
    "queues": ("Queue", "queue"),
    "assignmentRules": ("AssignmentRules", "assignmentRules"),
    "layouts": ("Layout", "layout"),
    "tabs": ("CustomTab", "tab"),
    "quickActions": ("QuickAction", "quickAction"),
    "approvalProcesses": ("ApprovalProcess", "approvalProcess"),
    "duplicateRules": ("DuplicateRule", "duplicateRule"),
    "remoteSiteSettings": ("RemoteSiteSetting", "remoteSite"),
    "namedCredentials": ("NamedCredential", "namedCredential"),
    "settings": ("Settings", "settings"),
    "cachePartitions": ("PlatformCachePartition", "cachePartition"),
}
# Decomposed sfdx object children -> Metadata API child type.
OBJECT_CHILDREN = {
    "fields": ("field", "CustomField"),
    "validationRules": ("validationRule", "ValidationRule"),
    "recordTypes": ("recordType", "RecordType"),
    "fieldSets": ("fieldSet", "FieldSet"),
    "listViews": ("listView", "ListView"),
    "compactLayouts": ("compactLayout", "CompactLayout"),
    "webLinks": ("webLink", "WebLink"),
    "businessProcesses": ("businessProcess", "BusinessProcess"),
}
XML_HEAD = '<?xml version="1.0" encoding="UTF-8"?>\n'


class Unsupported(Exception):
    pass


def xml_root(text, expected=None):
    try:
        root = ET.fromstring(text.encode())
    except ET.ParseError:
        raise Unsupported from None
    if expected and root.tag != f"{{{MDAPI}}}{expected}":
        raise Unsupported
    return root


def xml_inner(text):
    """Inner XML of the root element, kept verbatim so namespace prefixes survive."""
    body = re.sub(r"^\s*(?:<\?.*?\?>|<!--.*?-->|\s)*", "", text, flags=re.S)
    m = re.fullmatch(r"<[\w:]+[^>]*?(/?)>(?:(.*)</[\w:]+>)?\s*", body, re.S)
    if not m:
        raise Unsupported
    return "" if m.group(1) else m.group(2)


def child_names(root, tag):
    return [e.findtext(f"{{{MDAPI}}}fullName") for e in root.findall(f"{{{MDAPI}}}{tag}")
            if e.findtext(f"{{{MDAPI}}}fullName")]


def load_metadata(base, files):
    """Convert a case's metadata to Metadata API layout.

    Returns ({path: content}, {(type, member)}, [unsupported top-level entries]).
    """
    out, members, bad = {}, set(), set()
    objects = {}  # name -> [own xml or None, [children xml]]
    consumed = set()

    def obj(name):
        return objects.setdefault(name, [None, []])

    for f in files:
        rel = os.path.relpath(f, base).split(os.sep)
        top, leaf = rel[0], rel[-1]
        if f in consumed or leaf.endswith((".cls", ".trigger", ".cls-meta.xml", ".trigger-meta.xml")):
            continue
        is_meta = leaf.endswith(META_EXT)
        if top == "staticresources" and len(rel) > 1:
            pass
        elif not is_meta:
            continue
        try:
            if top == "objects":
                if len(rel) == 2 and leaf.endswith(".object"):
                    name, text = leaf[:-len(".object")], read(f)
                    root = xml_root(text, "CustomObject")
                    obj(name)[0] = xml_inner(text)
                    members.add(("CustomObject", name))
                    for tag, kind in OBJECT_CHILDREN.values():
                        members |= {(kind, f"{name}.{n}") for n in child_names(root, tag + ("es" if tag.endswith("s") else "s"))}
                    continue
                if len(rel) == 3 and leaf == f"{rel[1]}.object-meta.xml":
                    text = read(f)
                    xml_root(text, "CustomObject")
                    obj(rel[1])[0] = xml_inner(text)
                    members.add(("CustomObject", rel[1]))
                    continue
                if len(rel) == 4 and rel[2] in OBJECT_CHILDREN:
                    tag, kind = OBJECT_CHILDREN[rel[2]]
                    suffix = f".{tag}-meta.xml"
                    if not leaf.endswith(suffix):
                        raise Unsupported
                    text, name = read(f), leaf[:-len(suffix)]
                    root = xml_root(text, kind)
                    inner = xml_inner(text)
                    if root.find(f"{{{MDAPI}}}fullName") is None:
                        inner = f"<fullName>{escape(name)}</fullName>" + inner
                    obj(rel[1])[1].append((rel[2], f"<{rel[2]}>{inner}</{rel[2]}>"))
                    members.add((kind, f"{rel[1]}.{name}"))
                    continue
                raise Unsupported
            if len(rel) != 2:
                raise Unsupported
            if top == "labels" and leaf in ("CustomLabels.labels-meta.xml", "CustomLabels.labels"):
                text = read(f)
                members |= {("CustomLabel", n) for n in child_names(xml_root(text, "CustomLabels"), "labels")}
                out["labels/CustomLabels.labels"] = text
            elif top in META_KINDS:
                kind, ext = META_KINDS[top]
                suffix = next((x for x in (f".{ext}-meta.xml", f".{ext}") if leaf.endswith(x)), None)
                if not suffix:
                    raise Unsupported
                text, name = read(f), leaf[:-len(suffix)]
                xml_root(text, None if kind == "Settings" else kind)
                out[f"{top}/{name}.{ext}"] = text
                members.add((kind, name))
            elif top == "staticresources":
                meta_suffix = ".resource-meta.xml"
                if leaf.endswith(meta_suffix):
                    name = leaf[:-len(meta_suffix)]
                    folder = os.path.dirname(f)
                    cands = [os.path.join(folder, e) for e in sorted(os.listdir(folder))
                             if os.path.splitext(e)[0] == name and not e.endswith(meta_suffix)]
                    if len(cands) != 1 or not os.path.isfile(cands[0]):
                        raise Unsupported
                    content, meta = cands[0], read(f)
                    xml_root(meta, "StaticResource")
                else:
                    name, ext = os.path.splitext(leaf)
                    content = f
                    meta_path = os.path.join(os.path.dirname(f), name + meta_suffix)
                    if os.path.exists(meta_path):
                        meta = read(meta_path)
                        xml_root(meta, "StaticResource")
                    else:
                        ctype = mimetypes.guess_type(leaf)[0] or "text/plain"
                        meta = (f'{XML_HEAD}<StaticResource xmlns="{MDAPI}"><cacheControl>Private</cacheControl>'
                                f"<contentType>{ctype}</contentType></StaticResource>\n")
                    consumed.add(meta_path)
                consumed.add(content)
                with open(content, "rb") as fh:
                    out[f"staticresources/{name}.resource"] = fh.read()
                out[f"staticresources/{name}{meta_suffix}"] = meta
                members.add(("StaticResource", name))
            else:
                raise Unsupported
        except Unsupported:
            bad.add(top)

    for name, (own, children) in objects.items():
        if own is None and "__" in name:
            bad.add("objects")
            continue
        own = own or ""
        # Salesforce only recognizes a custom setting when customSettingsType comes first.
        setting = re.search(r"<customSettingsType>.*?</customSettingsType>", own, re.S)
        head = ""
        if setting:
            head = setting.group(0)
            own = own[:setting.start()] + own[setting.end():]
            own = re.sub(r"<(pluralLabel|nameField)>.*?</\1>", "", own, flags=re.S)
            if "<visibility>" not in own:
                own += "<visibility>Public</visibility>"
        inner = head + "".join(x for _, x in sorted(children, key=lambda c: c[0])) + own
        out[f"objects/{name}.object"] = f'{XML_HEAD}<CustomObject xmlns="{MDAPI}">{inner}</CustomObject>\n'
    return out, members, sorted(bad)


class Case:
    def __init__(self, area, path, is_dir):
        self.area = area
        self.path = path
        base = os.path.basename(path)
        self.name = base if is_dir else os.path.splitext(base)[0]
        self.key = f"{area}/{self.name}"
        files = walk(path) if is_dir else [path]
        self.components = [Component(f) for f in files if os.path.splitext(f)[1] in KINDS]
        self.metadata, self.members, self.unsupported = load_metadata(path, files) if is_dir else ({}, set(), [])
        digest = hashlib.sha256()
        for c in self.components:
            digest.update(os.path.relpath(c.path, os.path.dirname(path)).encode() + b"\0" + c.source.encode() + b"\0")
        for name, content in sorted(self.metadata.items()):
            digest.update(name.encode() + b"\0" + (content if isinstance(content, bytes) else content.encode()) + b"\0")
        self.hash = digest.hexdigest()[:16]
        self.saved_renames = None

    @property
    def tests(self):
        return [c.name for c in self.components if c.is_test]

    @property
    def isolated(self):
        return any(c.ext == ".trigger" for c in self.components)

    @property
    def meta_signature(self):
        return tuple(sorted(self.metadata.items()))

    @property
    def renames(self):
        if self.saved_renames is not None:
            return self.saved_renames
        return {c.original: c.name for c in self.components if c.original != c.name}

    def skip_reason(self):
        if self.unsupported:
            return "unsupported metadata: " + ", ".join(self.unsupported)
        if not self.tests:
            return "no @IsTest class to run"
        return None


def walk(d):
    out = []
    for cur, _, files in os.walk(d):
        out += [os.path.join(cur, f) for f in files]
    return sorted(out)


def discover(root):
    root = os.path.abspath(root)

    def entries(d):
        paths = sorted(os.path.join(d, e) for e in os.listdir(d))
        return [p for p in paths if os.path.isfile(p)], [p for p in paths if os.path.isdir(p)]

    def has_classes(d):
        return any(f.endswith(".cls") for f in walk(d))

    def multi(d):
        if os.path.isdir(os.path.join(d, "classes")):
            return True
        for f in entries(d)[0]:
            low = f.lower()
            if low.endswith(".trigger") or (low.endswith(".cls") and not TEST_RE.search(read(f))):
                return True
        return False

    cases = []
    files, dirs = entries(root)
    cases += [Case("(root)", f, False) for f in files if f.endswith(".cls")]
    for d in dirs:
        if not has_classes(d):
            continue
        if multi(d):
            cases.append(Case("(root)", d, True))
            continue
        area = os.path.basename(d)
        sub_files, sub_dirs = entries(d)
        cases += [Case(area, f, False) for f in sub_files if f.endswith(".cls")]
        cases += [Case(area, s, True) for s in sub_dirs if has_classes(s)]
    return cases


# ---------------------------------------------------------------- naming

def strip_code(src):
    return TOKEN_RE.sub(lambda m: m.group(0) if m.group(0)[0].isalpha() or m.group(0)[0] == "_" else " ", src)


def valid_name(name):
    return len(name) <= MAX_NAME and re.fullmatch(r"[A-Za-z][A-Za-z0-9_]*", name) and "__" not in name and not name.endswith("_")


def make_name(original, salt, taken):
    stem = re.sub(r"_+", "_", re.sub(r"[^A-Za-z0-9_]", "_", original)).strip("_")
    if not stem or not stem[0].isalpha():
        stem = "P" + stem
    n = 0
    while True:
        tag = hashlib.sha1(f"{salt}\0{original}\0{n}".encode()).hexdigest()[:8]
        name = stem[:MAX_NAME - 9].rstrip("_") + "_" + tag
        if name.lower() not in taken:
            return name
        n += 1


def rewrite(src, mapping):
    """Rename identifiers, and string literals naming the type (Type.forName('X'))."""
    def sub(m):
        tok = m.group(0)
        if tok.startswith("/"):
            return tok
        if tok.startswith("'"):
            lit = re.fullmatch(r"'([A-Za-z_][A-Za-z0-9_]*)((?:\.[A-Za-z_][A-Za-z0-9_]*)?)'", tok)
            if lit and lit.group(1).lower() in mapping:
                return "'" + mapping[lit.group(1).lower()] + lit.group(2) + "'"
            return tok
        return mapping.get(tok.lower(), tok)
    return TOKEN_RE.sub(sub, src)


# Custom and platform suffixes that legitimately contain "__", optionally namespace-prefixed.
SUFFIXED_RE = re.compile(
    r"(?:[A-Za-z][A-Za-z0-9_]*?__)?[A-Za-z][A-Za-z0-9_]*?__"
    r"(?:c|r|s|x|b|e|k|mdt|mdt__r|pc|pr|ps|ka|kav|kb|hd|h|share|history|feed|changeevent|viewstat|votestat|"
    r"datacategoryselection|latitude__s|longitude__s|xo|dll|dlm|chn)", re.I)
NAMESPACED_RE = re.compile(r"[A-Za-z][A-Za-z0-9_]*__[A-Za-z][A-Za-z0-9_]*")
NAMESPACE_CONTEXT_RE = re.compile(r"\$?(?:System\.)?(?:Label|CustomPermission)\s*\.\s*$", re.I)


def invalid_identifiers(src):
    """Identifiers Apex rejects: a trailing underscore, or "__" outside custom suffixes."""
    bad = []
    for m in TOKEN_RE.finditer(src):
        tok = m.group(0)
        if "_" not in tok or not (tok[0].isalpha() or tok[0] == "_"):
            continue
        if tok.endswith("_"):
            bad.append(tok)
        elif "__" in tok:
            if SUFFIXED_RE.fullmatch(tok) and all("__" not in part for part in tok.split("__")):
                continue
            if NAMESPACED_RE.fullmatch(tok) and NAMESPACE_CONTEXT_RE.search(src[max(0, m.start() - 40):m.start()]):
                continue
            bad.append(tok)
    return list(dict.fromkeys(bad))


def assign_names(cases, existing=()):
    """Shorten invalid or over-long names and avoid names already in the org.

    Collisions between cases are resolved by batching, which leaves sources untouched.
    """
    existing = {n.lower() for n in existing}
    taken = existing | {c.name.lower() for case in cases for c in case.components}
    for case in cases:
        mapping, seen = {}, set()
        for c in case.components:
            low = c.original.lower()
            if not valid_name(c.original) or low in existing or low in seen:
                c.name = make_name(c.original, case.key, taken)
                taken.add(c.name.lower())
                if low not in seen:
                    mapping[low] = c.name
            seen.add(low)
        if mapping:
            for c in case.components:
                c.source = rewrite(c.source, mapping)


# ---------------------------------------------------------------- packaging

def batches(cases, size):
    open_batches, out = [], []
    for case in cases:
        if case.isolated:
            out.append([case])
            continue
        names = {c.name.lower() for c in case.components}
        # Metadata can affect any case in the deploy, so only identical sets share one.
        sig = case.meta_signature
        for batch, used, other in open_batches:
            if len(batch) < size and not (names & used) and sig == other:
                batch.append(case)
                used |= names
                break
        else:
            out.append([case])
            open_batches.append((out[-1], set(names), sig))
    return out


def package_files(cases, version):
    files, members = {}, {}
    for case in cases:
        files.update(case.metadata)
        for kind, name in sorted(case.members):
            if name not in members.setdefault(kind, []):
                members[kind].append(name)
        for c in case.components:
            path = f"{c.folder}/{c.name}{c.ext}"
            files[path] = c.source
            files[path + "-meta.xml"] = (
                f'<?xml version="1.0" encoding="UTF-8"?>\n<{c.kind} xmlns="{MDAPI}">\n'
                f"    <apiVersion>{version}</apiVersion>\n    <status>Active</status>\n</{c.kind}>\n")
            members.setdefault(c.kind, []).append(c.name)
    types = "".join("    <types>\n" + "".join(f"        <members>{escape(m)}</members>\n" for m in sorted(ms))
                    + f"        <name>{k}</name>\n    </types>\n" for k, ms in sorted(members.items()))
    files["package.xml"] = (f'<?xml version="1.0" encoding="UTF-8"?>\n<Package xmlns="{MDAPI}">\n'
                            f"{types}    <version>{version}</version>\n</Package>\n")
    return files


def zip_bytes(files):
    buf = io.BytesIO()
    with zipfile.ZipFile(buf, "w", zipfile.ZIP_DEFLATED) as z:
        for path, text in sorted(files.items()):
            z.writestr(path, text)
    return buf.getvalue()


def write_package(dest, files):
    for path, text in files.items():
        full = os.path.join(dest, path)
        os.makedirs(os.path.dirname(full), exist_ok=True)
        with open(full, "wb") as f:
            f.write(text if isinstance(text, bytes) else text.encode())


# ---------------------------------------------------------------- transports

def as_list(v):
    if v is None or v == "":
        return []
    return v if isinstance(v, list) else [v]


def truthy(v):
    return v is True or str(v).lower() == "true"


def normalize(r):
    """Reduce a DeployResult (SOAP or CLI JSON) to the fields used here."""
    details = r.get("details") or {}
    run = details.get("runTestResult") or {}

    def comp(f):
        name = f.get("fullName") or os.path.splitext(os.path.basename(f.get("fileName") or ""))[0]
        where = f"{name}:{f['lineNumber']}" if f.get("lineNumber") else name
        return {"name": name, "message": flat(f"{where}: {f.get('problem')}")}

    return {
        "success": truthy(r.get("success")),
        "error": flat(r.get("errorMessage") or ""),
        "compile": [comp(f) for f in as_list(details.get("componentFailures"))
                    if str(f.get("problemType") or "").lower() != "warning"],
        "failures": [{"name": f.get("name") or "", "message": flat(f"{f.get('methodName') or f.get('name')}: {f.get('message')}")}
                     for f in as_list(run.get("failures"))],
        "successes": [s.get("name") or "" for s in as_list(run.get("successes"))],
        "coverage": [flat(f"{w.get('name') or ''} {w.get('message') or ''}") for w in as_list(run.get("codeCoverageWarnings"))],
    }


def to_obj(el):
    if len(el) == 0:
        return el.text or ""
    obj = {}
    for child in el:
        tag, val = child.tag.split("}")[-1], to_obj(child)
        if tag in obj:
            obj[tag] = (obj[tag] if isinstance(obj[tag], list) else [obj[tag]]) + [val]
        else:
            obj[tag] = val
    return obj


class NoRedirect(urllib.request.HTTPRedirectHandler):
    def redirect_request(self, *a, **k):
        return None  # never forward the token elsewhere


def check_instance(url):
    p = urllib.parse.urlparse(url or "")
    loopback = p.hostname in ("localhost", "127.0.0.1", "::1")
    if not p.hostname or p.username or p.password or not (p.scheme == "https" or (p.scheme == "http" and loopback)):
        raise OrgError("SF_INSTANCE must be an https URL such as https://example.my.salesforce.com")
    return f"{p.scheme}://{p.netloc}"


class SoapClient:
    def __init__(self, instance, token, version, timeout, poll=2.0):
        self.instance = check_instance(instance)
        self._token = token
        self.version = version
        self.timeout = timeout
        self.poll = poll
        self.opener = urllib.request.build_opener(NoRedirect)

    def _scrub(self, text):
        return flat(str(text).replace(self._token, "[redacted]"))

    def _http(self, path, data=None, headers=None, retries=0):
        for attempt in range(retries + 1):
            req = urllib.request.Request(self.instance + path, data=data, headers=headers or {})
            try:
                with self.opener.open(req, timeout=120) as resp:
                    return resp.status, resp.read()
            except urllib.error.HTTPError as e:
                status, body = e.code, e.read()
                if status not in (429, 502, 503, 504) or attempt == retries:
                    return status, body
            except (urllib.error.URLError, OSError) as e:
                if attempt == retries:
                    raise OrgError(f"request to org failed: {self._scrub(getattr(e, 'reason', e))}") from None
            time.sleep(self.poll * (2 ** attempt))

    def _soap(self, body, retries=0):
        env = (f'<?xml version="1.0" encoding="utf-8"?><soapenv:Envelope xmlns:soapenv="{SOAP}" xmlns:met="{MDAPI}">'
               f"<soapenv:Header><met:SessionHeader><met:sessionId>{escape(self._token)}</met:sessionId>"
               f"</met:SessionHeader></soapenv:Header><soapenv:Body>{body}</soapenv:Body></soapenv:Envelope>")
        status, raw = self._http(f"/services/Soap/m/{self.version}", env.encode(),
                                 {"Content-Type": "text/xml; charset=UTF-8", "SOAPAction": '""'}, retries)
        try:
            tree = ET.fromstring(raw)
        except ET.ParseError:
            raise OrgError(f"unexpected response from Metadata API (HTTP {status})") from None
        fault = tree.find(f".//{{{SOAP}}}Fault")
        if fault is not None:
            raise OrgError("Metadata API fault: " + self._scrub(fault.findtext("faultstring") or "unknown"))
        result = tree.find(f".//{{{MDAPI}}}result")
        if status != 200 or result is None:
            raise OrgError(f"unexpected response from Metadata API (HTTP {status})")
        return to_obj(result)

    def existing_names(self):
        names = set()
        for kind in ("ApexClass", "ApexTrigger"):
            q = urllib.parse.quote(f"SELECT Name FROM {kind} WHERE NamespacePrefix = null")
            path = f"/services/data/v{self.version}/query?q={q}"
            while path:
                status, raw = self._http(path, headers={"Authorization": "Bearer " + self._token}, retries=3)
                if status == 401:
                    raise OrgError("org rejected SF_ACCESS_TOKEN (HTTP 401)")
                if status != 200:
                    raise OrgError(f"could not list existing {kind} names (HTTP {status}); use --no-name-check to skip")
                data = json.loads(raw)
                names |= {r["Name"] for r in data.get("records", [])}
                path = data.get("nextRecordsUrl")
                if path and not path.startswith("/services/"):
                    raise OrgError("unexpected nextRecordsUrl from org")
        return names

    def deploy(self, files, tests):
        payload = base64.b64encode(zip_bytes(files)).decode()
        run = "".join(f"<met:runTests>{escape(t)}</met:runTests>" for t in tests)
        # Element order follows the Metadata WSDL.
        r = self._soap(f"<met:deploy><met:ZipFile>{payload}</met:ZipFile><met:DeployOptions>"
                       "<met:allowMissingFiles>false</met:allowMissingFiles><met:checkOnly>true</met:checkOnly>"
                       "<met:ignoreWarnings>true</met:ignoreWarnings><met:rollbackOnError>true</met:rollbackOnError>"
                       f"{run}<met:singlePackage>true</met:singlePackage>"
                       "<met:testLevel>RunSpecifiedTests</met:testLevel></met:DeployOptions></met:deploy>")
        job = escape(r["id"])
        deadline, delay = time.monotonic() + self.timeout, self.poll
        while True:
            r = self._soap(f"<met:checkDeployStatus><met:asyncProcessId>{job}</met:asyncProcessId>"
                           "<met:includeDetails>true</met:includeDetails></met:checkDeployStatus>", retries=4)
            if truthy(r.get("done")):
                if str(r.get("checkOnly", "true")).lower() == "false":
                    raise OrgError("org reported a deploy that was not check-only; stopping")
                if r.get("status") == "Canceled":
                    raise OrgError("deploy was canceled")
                return normalize(r)
            if time.monotonic() > deadline:
                self._soap(f"<met:cancelDeploy><met:asyncProcessId>{job}</met:asyncProcessId></met:cancelDeploy>")
                raise OrgError(f"deploy timed out after {self.timeout:g}s")
            time.sleep(delay)
            delay = min(delay * 1.5, 10.0)


class SfClient:
    """Lets the sf CLI handle authentication, so this tool never sees its token."""

    def __init__(self, target, version, timeout, exe="sf"):
        self.target, self.version, self.timeout, self.exe = target, version, timeout, exe

    def _run(self, args, cwd=None):
        try:
            p = subprocess.run([self.exe, *args, "--target-org", self.target, "--json"], cwd=cwd,
                               capture_output=True, text=True, timeout=self.timeout + 120)
        except FileNotFoundError:
            raise OrgError("SF_TARGET_ORG is set but the sf CLI was not found") from None
        except subprocess.TimeoutExpired:
            raise OrgError("sf CLI timed out") from None
        try:
            return json.loads(p.stdout)
        except ValueError:
            raise OrgError(f"sf CLI exited with code {p.returncode} and no JSON output") from None

    def existing_names(self):
        names = set()
        for kind in ("ApexClass", "ApexTrigger"):
            out = self._run(["data", "query", "--query", f"SELECT Name FROM {kind} WHERE NamespacePrefix = null"])
            if out.get("status") != 0:
                raise OrgError(f"could not list existing {kind} names: {flat(out.get('message'))}; use --no-name-check to skip")
            names |= {r["Name"] for r in out["result"].get("records", [])}
        return names

    def deploy(self, files, tests):
        with tempfile.TemporaryDirectory(prefix="org-check-") as tmp:
            write_package(os.path.join(tmp, "pkg"), files)
            os.mkdir(os.path.join(tmp, "force-app"))
            with open(os.path.join(tmp, "sfdx-project.json"), "w") as f:
                json.dump({"packageDirectories": [{"path": "force-app", "default": True}],
                           "sourceApiVersion": self.version}, f)
            args = ["project", "deploy", "start", "--dry-run", "--metadata-dir", "pkg", "--single-package",
                    "--ignore-warnings", "--test-level", "RunSpecifiedTests", "--api-version", self.version,
                    "--wait", str(max(1, int(self.timeout // 60)))]
            for t in tests:
                args += ["--tests", t]
            out = self._run(args, cwd=tmp)
        r = out.get("result") or out.get("data") or {}
        if not isinstance(r, dict) or "success" not in r:
            raise OrgError("sf CLI deploy failed: " + flat(out.get("message") or "no result"))
        if not truthy(r.get("done", True)):
            raise OrgError(f"deploy timed out after {self.timeout:g}s")
        return normalize(r)


def make_client(env, version, timeout):
    instance, token, target = env.get("SF_INSTANCE"), env.get("SF_ACCESS_TOKEN"), env.get("SF_TARGET_ORG")
    if instance or token:
        if not (instance and token):
            raise OrgError("set both SF_INSTANCE and SF_ACCESS_TOKEN")
        client = SoapClient(instance, token, version, timeout)
        return client, client.instance
    if target:
        return SfClient(target, version, timeout), "sf:" + target
    raise OrgError("set SF_INSTANCE and SF_ACCESS_TOKEN, or SF_TARGET_ORG (or use --dry-run)")


# ---------------------------------------------------------------- execution

def result(status, error=None):
    return {"status": status, "error": error}


class Runner:
    def __init__(self, client, version, record, log=lambda m: None):
        self.client, self.version, self.record, self.log = client, version, record, log
        self.deploys = 0
        self.unexplained = 0

    def _split(self, cases, why):
        if len(cases) == 1:
            self.unexplained += 1
            if self.unexplained >= 5:
                raise OrgError(f"repeated unexplained deploy failures, last: {why}")
            self.record(cases[0], result("deploy-error", why))
            return
        mid = len(cases) // 2
        self.run(cases[:mid])
        self.run(cases[mid:])

    def run(self, cases):
        cases = list(cases)
        while cases:
            owner = {c.name.lower(): case for case in cases for c in case.components}
            tests = [t for case in cases for t in case.tests]
            self.deploys += 1
            self.log(f"deploy {self.deploys}: {len(cases)} case(s)")
            r = self.client.deploy(package_files(cases, self.version), tests)

            if r["compile"]:
                failed = {}
                for f in r["compile"]:
                    case = owner.get(f["name"].lower())
                    if case:
                        failed.setdefault(case.key, (case, []))[1].append(f["message"])
                if not failed and len(cases) == 1 and cases[0].metadata:
                    self.unexplained = 0
                    self.record(cases[0], result("compile-error", r["compile"][0]["message"]))
                    return
                if not failed:
                    return self._split(cases, r["compile"][0]["message"])
                self.unexplained = 0
                drop = self._culprits(failed, owner)
                for key in drop:
                    case, msgs = failed[key]
                    self.record(case, result("compile-error", msgs[0]))
                cases = [c for c in cases if c.key not in drop]
                continue

            errors, passed = {}, set()
            for f in r["failures"]:
                case = owner.get(f["name"].lower())
                if case:
                    errors.setdefault(case.key, f["message"])
            for name in r["successes"]:
                passed.add(name.lower())
            if not r["success"] and not r["failures"] and not (r["coverage"] and r["successes"]):
                return self._split(cases, r["error"] or "deploy failed without details")
            if not r["success"] and r["failures"] and not errors:
                return self._split(cases, r["failures"][0]["message"])
            self.unexplained = 0
            for case in cases:
                if case.key in errors:
                    self.record(case, result("test-failure", errors[case.key]))
                elif all(t.lower() in passed for t in case.tests):
                    self.record(case, result("pass"))
                else:
                    self.record(case, result("no-tests-run", "org ran no tests for " +
                                             ", ".join(t for t in case.tests if t.lower() not in passed)))
            return

    @staticmethod
    def _culprits(failed, owner):
        """Defer cases whose errors only point at another failing case; they are retried."""
        def dependent(key, msgs):
            for m in msgs:
                refs = {owner[w].key for w in re.findall(r"[a-z_][a-z0-9_]*", m.split(":", 2)[-1].lower()) if w in owner}
                if not (refs - {key}) & failed.keys():
                    return False
            return True
        drop = [k for k, (_, msgs) in failed.items() if not dependent(k, msgs)]
        return drop or list(failed)


# ---------------------------------------------------------------- reporting

def verdict(local, org):
    if org is None or org["status"] == "deploy-error":
        return "unknown"
    if org["status"] == "skipped":
        return "skipped"
    if local is None:
        return "unknown"
    lp, op = local["status"] == "pass", org["status"] == "pass"
    return {(True, True): "agree", (False, True): "local-only-failure",
            (True, False): "org-only-failure", (False, False): "both-fail"}[(lp, op)]


def counts(rows):
    out = {"total": len(rows)}
    for v in LABELS:
        out[v] = sum(r["verdict"] == v for r in rows)
    return out


def build_report(directory, version, target, cases, local, org):
    rows = []
    for c in cases:
        loc, o = local.get(c.key), org.get(c.key)
        row = {"area": c.area, "name": c.name, "hash": c.hash, "verdict": verdict(loc, o), "local": loc, "org": o}
        if c.renames:
            row["renamed"] = c.renames
        rows.append(row)
    areas = {}
    for r in rows:
        areas.setdefault(r["area"], []).append(r)
    return {"directory": directory, "apiVersion": version, "targetHash": target,
            "complete": all(r["org"] is not None for r in rows),
            "summary": counts(rows), "areas": {a: counts(v) for a, v in areas.items()}, "cases": rows}


def save(path, data):
    full = os.path.abspath(path)
    os.makedirs(os.path.dirname(full), exist_ok=True)
    with open(full + ".tmp", "w", encoding="utf-8") as f:
        json.dump(data, f, indent=2, ensure_ascii=False)
        f.write("\n")
    os.replace(full + ".tmp", full)


def load(path):
    try:
        with open(path, encoding="utf-8") as f:
            return json.load(f)
    except (OSError, ValueError) as e:
        raise OrgError(f"cannot read {path}: {e}") from None


def print_summary(report, out=None):
    head = f"{'area':<18}{'total':>7}{'agree':>7}{'local':>7}{'org':>7}{'both':>7}{'other':>7}"
    print(head, file=out)
    for area, n in [*report["areas"].items(), ("ALL", report["summary"])]:
        print(f"{area:<18}{n['total']:>7}" + "".join(f"{n[v]:>7}" for v in VERDICTS)
              + f"{n['skipped'] + n['unknown']:>7}", file=out)
    print(file=out)
    for r in report["cases"]:
        if r["verdict"] == "agree":
            continue
        parts = [f"{side} {r[side]['status']}: {r[side]['error']}" for side in ("local", "org")
                 if r[side] and r[side]["status"] != "pass"]
        print(f"[{r['verdict']}] {r['area']}/{r['name']}: " + (" | ".join(parts) or "no result"), file=out)
    print(file=out)
    for v, label in LABELS.items():
        if v in VERDICTS or report["summary"][v]:
            print(f"{label + ':':<36}{report['summary'][v]:>6}", file=out)


def run_local(directory, timeout, only=None):
    with tempfile.TemporaryDirectory(prefix="org-check-local-") as tmp:
        path = os.path.join(tmp, "local.json")
        cmd = [os.path.join(ROOT, "scripts", "probe.sh"), directory, "--report", path]
        if timeout:
            cmd += ["--timeout", str(timeout)]
        if only is not None:
            cmd += ["--only", os.path.join(tmp, "only.txt")]
            with open(cmd[-1], "w", encoding="utf-8") as f:
                f.write("".join(k + "\n" for k in only))
        p = subprocess.run(cmd, capture_output=True, text=True)
        if p.returncode != 0 or not os.path.exists(path):
            raise OrgError(f"local probe run failed:\n{(p.stderr or p.stdout).strip()}")
        return load(path)


def local_results(report):
    try:
        return {f"{c['area']}/{c['name']}": result(c["status"], c.get("error")) for c in report["cases"]}
    except (KeyError, TypeError):
        raise OrgError("not a probe report (expected cases with area, name, status)") from None


# ---------------------------------------------------------------- CLI

def positive(kind):
    def parse(v):
        n = kind(v)
        if n <= 0:
            raise argparse.ArgumentTypeError("must be positive")
        return n
    return parse


def parse_args(argv):
    p = argparse.ArgumentParser(
        prog="scripts/org-check.sh",
        description="Validate probes against a Salesforce org with check-only deploys and diff with the local run.",
        epilog="Auth: SF_INSTANCE and SF_ACCESS_TOKEN, or SF_TARGET_ORG (uses the sf CLI). "
               "Exit codes: 0 done, 1 mismatch with --strict, 2 error.")
    p.add_argument("dir", nargs="?", default=os.path.join(ROOT, "apex", "probes"))
    p.add_argument("--report", default=os.path.join(ROOT, "artifacts", "org-check", "report.json"),
                   help="JSON report and resume checkpoint (default: artifacts/org-check/report.json)")
    p.add_argument("--resume", action="store_true", help="reuse results in --report for unchanged cases")
    p.add_argument("--dry-run", action="store_true", help="only build the packages; no org or local run")
    p.add_argument("--out", default=os.path.join(ROOT, "artifacts", "org-check", "packages"),
                   help="package directory for --dry-run (default: artifacts/org-check/packages)")
    p.add_argument("--local-report", help="reuse a report from scripts/probe.sh --report")
    p.add_argument("--batch-size", type=positive(int), default=25, help="cases per deploy (default 25)")
    p.add_argument("--api-version", default="62.0", help="API version (default 62.0)")
    p.add_argument("--timeout", type=positive(float), help="per-case timeout for the local run, in seconds")
    p.add_argument("--deploy-timeout", type=positive(float), default=1800, help="seconds per deploy (default 1800)")
    p.add_argument("--no-name-check", action="store_true", help="do not avoid class names already in the org")
    p.add_argument("--strict", action="store_true", help="exit 1 when local and org results disagree")
    a = p.parse_args(argv)
    if not re.fullmatch(r"\d+\.0", a.api_version):
        p.error("--api-version must look like 62.0")
    return a


def dry_run(cases, a):
    runnable = [c for c in cases if not c.skip_reason()]
    invalid = []
    for c in runnable:
        for comp in c.components:
            invalid += [f"{c.key}: {comp.original}: {tok}" for tok in invalid_identifiers(comp.source)]
    if invalid:
        raise OrgError("invalid Apex identifiers (trailing '_' or '__' outside custom suffixes):\n  "
                       + "\n  ".join(invalid))
    groups = batches(runnable, a.batch_size)
    os.makedirs(a.out, exist_ok=True)
    for e in os.listdir(a.out):  # only remove output this tool wrote
        if re.fullmatch(r"batch-\d+", e):
            shutil.rmtree(os.path.join(a.out, e))
    manifest = {"apiVersion": a.api_version, "batches": [], "skipped": {}}
    for i, g in enumerate(groups, 1):
        name = f"batch-{i:03d}"
        write_package(os.path.join(a.out, name), package_files(g, a.api_version))
        manifest["batches"].append({"package": name, "cases": [c.key for c in g],
                                    "runTests": [t for c in g for t in c.tests],
                                    "renamed": {c.key: c.renames for c in g if c.renames}})
    for c in cases:
        if c.skip_reason():
            manifest["skipped"][c.key] = c.skip_reason()
            print(f"[skipped] {c.key}: {c.skip_reason()}")
    save(os.path.join(a.out, "manifest.json"), manifest)
    print(f"Built {len(groups)} package(s) for {len(runnable)} case(s) in {a.out}")
    return 0


def main(argv=None, env=None):
    a = parse_args(sys.argv[1:] if argv is None else argv)
    env = os.environ if env is None else env
    log = lambda m: print(m, file=sys.stderr, flush=True)
    try:
        if not os.path.isdir(a.dir):
            raise OrgError(f"Directory not found: {a.dir}")
        cases = discover(a.dir)
        if not cases:
            raise OrgError(f"No probe cases found in {a.dir}")
        if a.dry_run:
            assign_names(cases)
            return dry_run(cases, a)

        client, ident = make_client(env, a.api_version, a.deploy_timeout)
        target = hashlib.sha256(ident.lower().encode()).hexdigest()[:16]
        local, org = {}, {}
        if a.resume and os.path.exists(a.report):
            prev = load(a.report)
            if prev.get("targetHash") != target or prev.get("apiVersion") != a.api_version:
                raise OrgError(f"{a.report} is from another org or API version; drop --resume or pick another --report")
            old = {f"{r['area']}/{r['name']}": r for r in prev.get("cases", [])}
            for c in cases:
                r = old.get(c.key)
                if r and r.get("hash") == c.hash:
                    if r.get("local"):
                        local[c.key] = r["local"]
                    if r.get("org") and r["org"]["status"] not in ("deploy-error", "skipped"):
                        org[c.key] = r["org"]
                        c.saved_renames = r.get("renamed") or {}
            log(f"resuming: {len(org)} case(s) already checked")

        for c in cases:
            if c.skip_reason():
                org[c.key] = result("skipped", c.skip_reason())
        todo = [c for c in cases if c.key not in org]
        existing = client.existing_names() if todo and not a.no_name_check else ()
        assign_names(cases, existing)

        if a.local_report:
            local = local_results(load(a.local_report))
        elif any(c.key not in local for c in cases):
            changed = [c.key for c in cases if c.key not in local] if local else None
            log(f"running local probes for {len(changed)} changed case(s)..." if changed else "running local probes...")
            fresh = local_results(run_local(os.path.abspath(a.dir), a.timeout, changed))
            local.update({k: v for k, v in fresh.items() if k not in local})

        report = lambda: build_report(a.dir, a.api_version, target, cases, local, org)
        save(a.report, report())

        def record(case, res):
            org[case.key] = res
            save(a.report, report())

        runner = Runner(client, a.api_version, record, log)
        for g in batches(todo, a.batch_size):
            runner.run(g)
        final = report()
        save(a.report, final)
        print_summary(final)
        print(f"\n{runner.deploys} deploy(s); report written to {a.report}")
        s = final["summary"]
        return 1 if a.strict and (s["local-only-failure"] or s["org-only-failure"] or s["unknown"]) else 0
    except OrgError as e:
        print(f"org-check: {e}", file=sys.stderr)
        return 2
    except KeyboardInterrupt:
        print(f"\ninterrupted; rerun with --resume to continue from {a.report}", file=sys.stderr)
        return 130


if __name__ == "__main__":
    sys.exit(main())
