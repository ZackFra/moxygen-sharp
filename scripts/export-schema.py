#!/usr/bin/env python3
"""Exports a per-project moxygen-schema.json from a Salesforce org.

  scripts/export-schema.py [--objects GLOB ...] [--namespace NS ...] [--missing] [-o moxygen-schema.json]

Only read-only REST describe calls are made. Auth: SF_INSTANCE and SF_ACCESS_TOKEN,
or SF_TARGET_ORG (uses the sf CLI).
"""
import argparse, fnmatch, json, os, re, sys
from concurrent.futures import ThreadPoolExecutor

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import org_check  # noqa: E402
from org_check import OrgError  # noqa: E402

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
CATALOG = os.path.join(ROOT, 'third_party', 'salesforce-schema', 'catalog.txt')
NAME = re.compile(r'^[A-Za-z][A-Za-z0-9_]*$')
STANDARD = re.compile(r'^[A-Z][A-Za-z0-9]*$')
ASSOCIATED = ('Share', 'History', 'Feed', 'ChangeEvent', 'OwnerSharingRule', 'Tag')
TYPES = {'STRING', 'BOOLEAN', 'INTEGER', 'DOUBLE', 'DATE', 'DATETIME', 'TIME', 'ID', 'REFERENCE', 'CURRENCY', 'PERCENT',
         'PICKLIST', 'MULTIPICKLIST', 'TEXTAREA', 'PHONE', 'EMAIL', 'URL', 'ENCRYPTEDSTRING', 'DATACATEGORYGROUPREFERENCE',
         'BASE64', 'ANYTYPE', 'COMPLEXVALUE', 'ADDRESS', 'LOCATION', 'COMBOBOX', 'JSON', 'LONG'}


class Describer:
    """GET-only access to the global and per-object describe endpoints."""

    def __init__(self, client):
        self.client = client

    def _get(self, name=None):
        if name is not None and not NAME.match(name):
            raise OrgError('invalid object name')
        c = self.client
        if isinstance(c, org_check.SfClient):
            out = c._run(['sobject', 'describe', '--sobject', name] if name else ['sobject', 'list', '--sobject', 'all'])
            if out.get('status') != 0:
                return None
            return out['result'] if name else {'sobjects': [{'name': n} for n in out['result']]}
        path = f'/services/data/v{c.version}/sobjects/' + (f'{name}/describe' if name else '')
        try:
            status, raw = c._http(path, headers={'Authorization': 'Bearer ' + c._token, 'Accept': 'application/json'}, retries=3)
        except OrgError:
            raise OrgError('request to org failed') from None
        if status == 401:
            raise OrgError('org rejected SF_ACCESS_TOKEN (HTTP 401)')
        if status != 200:
            if name is None:
                raise OrgError(f'global describe failed (HTTP {status})')
            return None
        try:
            return json.loads(raw)
        except ValueError:
            raise OrgError('unexpected response from describe endpoint') from None

    def objects(self):
        data = self._get()
        if data is None:
            raise OrgError('global describe failed')
        return data.get('sobjects', [])

    def describe(self, name):
        return self._get(name)


def display_type(t):
    t = (t or 'string').upper()
    t = {'INT': 'INTEGER'}.get(t, t)
    return t if t in TYPES else 'STRING'


def is_standard(name):
    return bool(name) and bool(STANDARD.match(name))


def convert(d, standard_only=False, picklists=True):
    keep = is_standard if standard_only else (lambda n: bool(n) and bool(NAME.match(n)))
    out = {'keyPrefix': d.get('keyPrefix') or ''}
    if not standard_only and d.get('label'):
        out['label'] = d['label']
    for flag in ('createable', 'updateable', 'deletable', 'queryable', 'searchable'):
        out[flag] = bool(d.get(flag))
    if d.get('customSetting'):
        out['customSetting'] = 'Hierarchy' if any(f['name'] == 'SetupOwnerId' for f in d.get('fields', [])) else 'List'
    fields = {}
    for f in d.get('fields', []):
        n = f.get('name')
        if not keep(n) or (standard_only and f.get('custom')):
            continue
        e = {'type': display_type(f.get('type'))}
        if e['type'] == 'REFERENCE':
            refs = [r for r in f.get('referenceTo') or [] if keep(r)]
            if refs:
                e['referenceTo'] = refs
                if keep(f.get('relationshipName')):
                    e['relationshipName'] = f['relationshipName']
            else:
                e['type'] = 'ID'
        if picklists and f.get('picklistValues'):
            vals = [v['value'] for v in f['picklistValues'] if v.get('active', True) and v.get('value')]
            if vals:
                e['picklistValues'] = vals
        if f.get('nillable') is False:
            e['nillable'] = False
        if f.get('createable') is False:
            e['createable'] = False
        if f.get('updateable') is False:
            e['updateable'] = False
        if f.get('calculated'):
            e['calculated'] = True
        if f.get('length') and e['type'] in ('STRING', 'TEXTAREA'):
            e['length'] = f['length']
        if f.get('scale'):
            e['scale'] = f['scale']
        fields[n] = e
    out['fields'] = fields
    kids = []
    for c in d.get('childRelationships') or []:
        if keep(c.get('relationshipName')) and keep(c.get('childSObject')) and keep(c.get('field')):
            k = {'relationshipName': c['relationshipName'], 'childSObject': c['childSObject'], 'field': c['field']}
            if c.get('cascadeDelete'):
                k['cascadeDelete'] = True
            kids.append(k)
    if kids:
        out['childRelationships'] = kids
    return out


def known_objects():
    if not os.path.exists(CATALOG):
        return set()
    with open(CATALOG, encoding='utf-8') as f:
        return {line.split('\t')[1].lower() for line in f if line.startswith('O\t')}


def select(listed, args, known):
    chosen = []
    for o in listed:
        n = o.get('name', '')
        if not NAME.match(n):
            continue
        low = n.lower()
        hit = any(fnmatch.fnmatchcase(low, g.lower()) for g in args.objects)
        if not hit and n.endswith(ASSOCIATED) and not args.associated:
            continue
        hit = hit or any(low.startswith(ns.lower().rstrip('_') + '__') for ns in args.namespace)
        hit = hit or (args.missing and is_standard(n) and low not in known)
        hit = hit or args.all
        if hit:
            chosen.append(n)
    return sorted(set(chosen))


def write(path, objects):
    with open(path, 'w', encoding='utf-8') as f:
        f.write('{\n"version": 1,\n"objects": {\n')
        f.write(',\n'.join(json.dumps(k) + ': ' + json.dumps(v, ensure_ascii=False) for k, v in sorted(objects.items())))
        f.write('\n}\n}\n')


def main(argv=None, env=None):
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument('--objects', nargs='+', default=[], metavar='GLOB', help='object API names or globs')
    p.add_argument('--namespace', nargs='+', default=[], metavar='NS', help='managed package namespace prefixes')
    p.add_argument('--missing', action='store_true', help='standard objects absent from the built-in catalog')
    p.add_argument('--all', action='store_true', help='every object in the org')
    p.add_argument('--associated', action='store_true', help='include Share, History, Feed and ChangeEvent objects')
    p.add_argument('--standard-only', action='store_true', help='drop custom and namespaced objects, fields and labels')
    p.add_argument('--no-picklists', action='store_true', help='omit picklist values')
    p.add_argument('-o', '--output', default='moxygen-schema.json')
    p.add_argument('--api-version', default='62.0')
    p.add_argument('--jobs', type=int, default=8)
    args = p.parse_args(argv)
    if not (args.objects or args.namespace or args.missing or args.all):
        p.error('choose objects with --objects, --namespace, --missing or --all')
    try:
        client, _ = org_check.make_client(os.environ if env is None else env, args.api_version, 120)
        d = Describer(client)
        names = select(d.objects(), args, known_objects())
        if args.standard_only:
            names = [n for n in names if is_standard(n)]
        with ThreadPoolExecutor(max(1, args.jobs)) as pool:
            results = list(pool.map(d.describe, names))
    except OrgError as e:
        print(f'error: {e}', file=sys.stderr)
        return 2
    objects = {n: convert(r, args.standard_only, not args.no_picklists) for n, r in zip(names, results) if r}
    write(args.output, objects)
    skipped = len(names) - len(objects)
    print(f'Wrote {len(objects)} objects to {args.output}' + (f' ({skipped} could not be described)' if skipped else ''))
    return 0


if __name__ == '__main__':
    sys.exit(main())
