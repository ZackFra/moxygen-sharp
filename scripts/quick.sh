#!/usr/bin/env bash
# Runs a few coverage test classes without rebuilding the whole suite.
# Usage: scripts/quick.sh ClassName... (a substring such as Wide17 also works)
# Copies apex/coverage with every helper class and trigger but only the chosen test classes.
set -uo pipefail
root="$(cd "$(dirname "$0")/.." && pwd)"
export PATH="$HOME/.dotnet:$PATH" MSBUILDDISABLENODEREUSE=1
[ $# -gt 0 ] || { echo "usage: scripts/quick.sh ClassName..." >&2; exit 2; }
dotnet build "$root/src/MoxygenSharp.Cli" --nologo -v quiet -clp:ErrorsOnly || exit 2
tmp="$(mktemp -d)"; trap 'rm -rf "$tmp"' EXIT
cp -r "$root/apex/coverage" "$tmp/coverage"
kept="$(python3 - "$tmp/coverage/classes" "$@" <<'PY'
import os, re, sys
d, wants = sys.argv[1], sys.argv[2:]
test = re.compile(r'@istest\b[^{;]*\bclass\s+\w+', re.I)
kept = 0
drop, used = {}, set()
words = lambda t: set(re.findall(r'\w+', t.lower()))
for dp, _, fs in os.walk(os.path.dirname(d)):
    if dp == d: continue
    for f in fs:
        if f.endswith(('.trigger', '.component', '.flow-meta.xml', '.page', '.cls')):
            used |= words(open(os.path.join(dp, f), errors='replace').read())
for f in os.listdir(d):
    if not f.endswith('.cls'): continue
    path = os.path.join(d, f)
    if any(w.lower() in f[:-4].lower() for w in wants):
        kept += 1
        used |= words(open(path, errors='replace').read())
        continue
    src = re.sub(r'/\*.*?\*/|//[^\n]*', '', open(path, errors='replace').read(), flags=re.S)
    head = src.split('{', 1)[0]
    if test.search(head) or re.search(r'\bstatic\s+testmethod\b|@istest\b', src, re.I):
        drop[f[:-4].lower()] = (path, src)
    else:
        used |= words(src)
# Test classes that kept code refers to stay.
todo = [n for n in drop if n in used]
while todo:
    _, src = drop.pop(todo.pop())
    todo += [w for w in words(src) if w in drop and w not in todo]
for path, _ in drop.values():
    for x in (path, path + '-meta.xml'):
        if os.path.exists(x): os.remove(x)
print(kept)
PY
)"
[ $kept -gt 0 ] || { echo "no class matches $*" >&2; exit 2; }
dotnet "$root/src/MoxygenSharp.Cli/bin/Debug/net10.0/moxygen-sharp.dll" test "$tmp/coverage"
