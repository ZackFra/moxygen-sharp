#!/usr/bin/env python3
"""Builds third_party/salesforce-schema/catalog.txt, the full built-in catalog of standard objects.

  scripts/build-schema-catalog.py <sf-doc-to-json> <salesforce-key-prefixes> [--org snapshot.json] [--report]

--org takes the output of `scripts/export-schema.py --all --standard-only --no-picklists`.
It validates upstream types and fills fields and child relationships that upstream lacks,
only for objects upstream already names. Picklist values never come from the org.

Format (tab separated):
  P  index  value|value|...
  O  name  keyPrefix  flags  fields  children
     flags:    c createable, u updateable, d deletable, q queryable, s searchable,
               o owned, r has RecordTypeId, e platform event, t tooling only, n no field data
     field:    Name:T[flags][>Target,Target][#picklist]
               flags: ! required, ^ read only
     child:    Relationship:ChildObject:Field[!]   (! cascade delete)
"""
import argparse, collections, glob, json, os, re, subprocess, sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, 'third_party', 'salesforce-schema', 'catalog.txt')
NAME = re.compile(r'^[A-Z][A-Za-z0-9]*$')
CODES = {'STRING': 's', 'BOOLEAN': 'b', 'INTEGER': 'i', 'LONG': 'l', 'DOUBLE': 'd', 'CURRENCY': 'c', 'PERCENT': 'p',
         'DATE': 'D', 'DATETIME': 'T', 'TIME': 't', 'ID': 'I', 'REFERENCE': 'r', 'PICKLIST': 'k', 'MULTIPICKLIST': 'm',
         'TEXTAREA': 'a', 'PHONE': 'h', 'EMAIL': 'e', 'URL': 'u', 'BASE64': 'B', 'ANYTYPE': 'y', 'ADDRESS': 'A',
         'ENCRYPTEDSTRING': 'x', 'COMBOBOX': 'o'}
COMMON = {'Id', 'OwnerId', 'RecordTypeId', 'CreatedDate', 'CreatedById', 'LastModifiedDate', 'LastModifiedById', 'SystemModstamp', 'IsDeleted'}
DROP_FIELDS = {'MayEdit', 'IsLocked', 'FullName', 'ManageableState', 'Metadata', 'SymbolTable', 'ChangeEventHeader', 'ReplayId', 'EventUuid'}
RENAME = {'feedSignal': 'FeedSignal', 'serviceresource': 'ServiceResource', 'worktype': 'WorkType', 'Community (Zone)': 'Community'}
# Tooling-only objects that Apex code commonly names.
TOOLING = {'FlowDefinition', 'CustomField', 'CustomObject', 'ValidationRule', 'TraceFlag', 'SandboxInfo', 'SandboxProcess',
           'WorkflowRule', 'WorkflowAlert', 'WorkflowFieldUpdate', 'WorkflowOutboundMessage', 'WorkflowTask',
           'ApexCodeCoverage', 'ApexCodeCoverageAggregate', 'ApexOrgWideCoverage', 'SubscriberPackage', 'SubscriberPackageVersion',
           'InstalledSubscriberPackage', 'InstalledSubscriberPackageVersion', 'Package2', 'Package2Version', 'Package2Member',
           'CompactLayoutInfo', 'CompactLayoutItemInfo', 'EntityLimit', 'ReleaseUpdate', 'SecurityHealthCheck',
           'SecurityHealthCheckRisks', 'RemoteProxy', 'DelegateGroup', 'DelegateGroupMember', 'GlobalValueSet',
           'MetadataComponentDependency', 'UserAccessPolicy', 'UserCriteria', 'RestrictionRule', 'FlexiPage', 'QuickActionDefinition'}
# Documentation entries that are not sObjects.
JUNK = {'QueryResult', 'SOQLResult', 'ApexResult', 'SymbolTable', 'DeployDetails', 'DeployTestResult', 'Name', 'AggregateResult',
        'Activity', 'Index', 'MenuItem', 'DataType', 'CustomObjects', 'ExternalObjects', 'FrequentlyOccurringFields',
        'SalesforceSurveysObjectModel'}
SKIP_ASSOC = {'Share', 'History', 'Feed', 'ChangeEvent', 'OwnerSharingRule'}
GENERIC_CHILDREN = {'AttachedContentDocuments', 'AttachedContentNotes', 'Attachments', 'CombinedAttachments', 'ContentDocumentLinks',
                    'Feeds', 'FeedSubscriptionsForEntity', 'Histories', 'Notes', 'NotesAndAttachments', 'ProcessInstances',
                    'ProcessSteps', 'RecordActions', 'RecordActionHistories', 'Shares', 'TopicAssignments', 'FlowOrchestrationWorkItems',
                    'ApprovalSubmissions', 'ApprovalWorkItems', 'ActivityHistories', 'OpenActivities', 'Emails', 'Events', 'Tasks',
                    'LookedUpFromActivities', 'ParentEntities', 'DuplicateRecordItems', 'RelatedRecords', 'FirstPublishLocationLinks',
                    'LinkedEntityLinks', 'UserDefinedLabelAssignments', 'NetworkUserHistoryRecentToRecord', 'VideoRelatedRecords',
                    'VoiceCallRelatedRecords', 'EngagementInitiatedTopic', 'SurveySubjectEntities', 'RecordAlertWhat', 'RecordAlertParent'}
REFS = {'UserOrGroupId': ['Group', 'User'], 'AssigneeId': ['User'], 'ApproverId': ['User'], 'SubmitterId': ['User'],
        'ManagerId': ['User'], 'ProductId': ['Product2'], 'PricebookId': ['Pricebook2'], 'QueueId': ['Group'],
        'SubmittedById': ['User'], 'ApprovedById': ['User'], 'AssignedToId': ['User'], 'AssignedUserId': ['User'],
        'RelatedToId': ['Account', 'Contact', 'Opportunity', 'Lead', 'Case']}
MAX_REFS, MAX_PICK = 10, 80
BAD_VALUE = re.compile(r'__|://|@|\||[<>"\\\t\r\n]|^(00D|005|0[0-9A-Za-z]{2})[A-Za-z0-9]{12}([A-Za-z0-9]{3})?$|\.com\b|\.salesforce|sfdc|SDO|demo', re.I)


def load_docs(repo):
    base = os.path.join(repo, 'packages/salesforce-object-reference/src/doc')
    docs = {}
    for f in sorted(glob.glob(os.path.join(base, 'objects/*/*.json'))):
        for name, v in json.load(open(f, encoding='utf-8')).items():
            clean = RENAME.get(name) or re.sub(r'\s*\((Beta|Pilot|Developer Preview)\)$', '', name)
            clean = re.sub(r'^([A-Z][a-z]+( [A-Z][a-z]+)+)$', lambda m: m.group(1).replace(' ', ''), clean)
            if not NAME.match(clean) or clean in JUNK:
                continue
            v = dict(v)
            v['properties'] = {k.replace('\u200b', '').strip(): p for k, p in (v.get('properties') or {}).items()}
            docs[clean] = v
    glob_ = {o['name']: o for o in json.load(open(os.path.join(base, 'globalDescribe.json'), encoding='utf-8'))['sobjects']
             if NAME.match(o['name']) and not o.get('custom')}
    # Apex names ignore case; the global describe spelling wins.
    canon = {n.lower(): n for n in glob_}
    merged = {}
    for n in sorted(docs, key=lambda n: -len(docs[n]['properties'])):
        c = canon.setdefault(n.lower(), n)
        if c in merged:
            for f, p in docs[n]['properties'].items():
                merged[c]['properties'].setdefault(f, p)
        else:
            merged[c] = docs[n]
    docs = merged
    return docs, glob_


def upstream_type(f, p, props):
    t, fmt = (p.get('type') or '').lower(), p.get('format')
    desc = (p.get('description') or '').lower()
    if fmt in ('reference', 'salesforce-id') or t in ('reference', 'id'):
        return 'REFERENCE'
    m = {'date-time': 'DATETIME', 'date': 'DATE', 'time': 'TIME', 'currency': 'CURRENCY', 'percent': 'PERCENT',
         'uri': 'URL', 'phone': 'PHONE', 'email': 'EMAIL', 'byte': 'BASE64'}
    if fmt in m:
        return m[fmt]
    if fmt == 'enum' or 'enum' in p or t == 'picklist':
        return 'MULTIPICKLIST' if re.search(r'multi-?select|multipicklist', desc) else 'PICKLIST'
    m2 = {'boolean': 'BOOLEAN', 'number': 'INTEGER', 'double': 'DOUBLE', 'integer': 'INTEGER', 'int': 'INTEGER',
          'currency': 'CURRENCY', 'datetime': 'DATETIME', 'date': 'DATE', 'url': 'URL', 'textarea': 'TEXTAREA'}
    if t == 'number' and p.get('multipleOf'):
        return 'DOUBLE'
    if t in m2:
        return m2[t]
    if t == 'object':
        return 'ANYTYPE'
    if re.match(r'^(Is|Has|Can)[A-Z]', f) or re.match(r'^(Options|Preferences)(Is|Has|Can|Allow|Enable|Show|Hide)', f):
        return 'BOOLEAN'
    if f.endswith('Email') or f == 'Email':
        return 'EMAIL'
    if (p.get('maxLength') or 0) > 255 or re.search(r'(Description|Comments|Street|Body)$', f):
        return 'TEXTAREA'
    return 'STRING'


def guess_refs(o, f, p, known):
    if f in REFS:
        return REFS[f]
    if not f.endswith('Id'):
        return []
    stem = f[:-2]
    for cand in (stem, re.sub(r'^(Parent|Root|Master|Source|Target|Related|Primary|Original|Previous|Next|Child|Default|Originating|Replaced)', '', stem)):
        if cand in known and cand != 'User' or cand == 'User':
            return [known[cand]]
    if stem in ('Parent', 'Root', 'Master'):
        return [o]
    desc = p.get('description') or ''
    hits = [w for w in re.findall(r'\b[A-Z][a-z0-9]+(?:[A-Z][a-z0-9]*)+\b', desc) if w in known and w != o]
    if len(set(hits)) == 1:
        return [hits[0]]
    return []


def picklist(values):
    if not values or len(values) > MAX_PICK:
        return None
    out = []
    for v in values:
        v = str(v).strip()
        if not v or len(v) > 80 or BAD_VALUE.search(v):
            return None
        if v not in out:
            out.append(v)
    return tuple(out)


def build(doc_repo, prefix_repo, org):
    docs, glob_ = load_docs(doc_repo)
    prefixes = {}
    for k, v in json.load(open(os.path.join(prefix_repo, 'key-prefixes.json'))).items():
        if NAME.match(v):
            prefixes.setdefault(v.lower(), k)
    names = set()
    for n, v in docs.items():
        g = glob_.get(n)
        if g and g.get('associateEntityType') in SKIP_ASSOC:
            continue
        if n.endswith('OwnerSharingRule'):
            continue
        tooling = v.get('module') in ('Tooling API', 'Metadata API') and not g
        if tooling and n not in TOOLING:
            continue
        names.add(n)
    for n, g in glob_.items():
        if g.get('associateEntityType') not in SKIP_ASSOC and n not in JUNK:
            names.add(n)
    known = {n: n for n in names | set(glob_) | {'Account', 'Contact', 'User', 'Group', 'Pricebook2', 'PricebookEntry', 'RecordType'}}

    # Targets seen elsewhere for the same field name help resolve undocumented lookups.
    seen_refs = collections.defaultdict(collections.Counter)
    for v in docs.values():
        for f, p in v['properties'].items():
            if p.get('x-object') in known and f != 'ParentId':
                seen_refs[f][p['x-object']] += 1

    stats = collections.Counter()
    catalog = {}
    for n in sorted(names):
        v, g, live = docs.get(n, {}), glob_.get(n, {}), org.get(n)
        props = v.get('properties', {})
        livef = (live or {}).get('fields', {})
        fields, seen = {}, set()

        def add(f, t, refs=(), flags='', pick=None):
            if f.lower() in seen or f in COMMON or f in DROP_FIELDS or not NAME.match(f):
                return
            if t == 'REFERENCE':
                refs = [r for r in dict.fromkeys(refs) if r in known][:MAX_REFS]
                if not refs:
                    t = 'ID'
            if t not in CODES:
                t = 'ANYTYPE'
            seen.add(f.lower())
            fields[f] = [t, flags, refs if t == 'REFERENCE' else [], pick]

        for f, p in props.items():
            if not NAME.match(f) or f in COMMON:
                continue
            if f.endswith('ID') and f[:-2] + 'Id' in props:
                continue
            if f + 'Id' in props and (props[f + 'Id'].get('format') in ('reference', 'salesforce-id')):
                continue
            t = upstream_type(f, p, props)
            if f in ('LastViewedDate', 'LastReferencedDate'):
                t = 'DATETIME'
            if f.endswith('Address') and f[:-7] + 'Street' in props:
                t = 'ADDRESS'
            if f in ('OldValue', 'NewValue'):
                t = 'ANYTYPE'
            refs = [p['x-object']] if p.get('x-object') else list(p.get('x-objects') or [])
            lf = livef.get(f)
            if lf:
                lt = lf['type']
                stats['checked'] += 1
                same = lt == t or (lt in ('STRING', 'TEXTAREA', 'COMBOBOX') and t in ('STRING', 'TEXTAREA')) or (lt == 'ID' and t == 'REFERENCE')
                if not same:
                    stats[f'fixed {t}->{lt}'] += 1
                    t = lt
                if t == 'REFERENCE' and not [r for r in refs if r in known]:
                    refs = lf.get('referenceTo', [])
                    stats['refs filled'] += 1
            if t == 'REFERENCE' and not refs:
                refs = guess_refs(n, f, p, known)
                if not refs and seen_refs.get(f):
                    top, cnt = seen_refs[f].most_common(1)[0]
                    if cnt * 2 > sum(seen_refs[f].values()):
                        refs = [top]
            flags = ('!' if p.get('nullable') is False and t != 'BOOLEAN' and not p.get('readOnly') else '') + ('^' if p.get('readOnly') else '')
            add(f, t, refs, flags, picklist(p.get('enum')) if t in ('PICKLIST', 'MULTIPICKLIST') else None)
        for f, lf in livef.items():
            if f.lower() in seen or f in COMMON or f in DROP_FIELDS:
                continue
            flags = ('!' if lf.get('nillable') is False and lf['type'] != 'BOOLEAN' and lf.get('createable', True) else '') + \
                    ('^' if lf.get('calculated') or (lf.get('createable') is False and lf.get('updateable') is False) else '')
            before = len(fields)
            add(f, lf['type'], lf.get('referenceTo', []), flags)
            stats['fields filled'] += len(fields) - before

        src = g or v if ('createable' in g or 'createable' in v) else (live or {})
        flags = ''
        for key, ch, default in (('createable', 'c', True), ('updateable', 'u', True), ('deletable', 'd', True),
                                 ('queryable', 'q', True), ('searchable', 's', False)):
            if src.get(key, default):
                flags += ch
        documented = 'Id' in props or 'CreatedDate' in props
        if 'OwnerId' in props or 'OwnerId' in livef or (not documented and not live and 'c' in flags):
            flags += 'o'
        if 'RecordTypeId' in props or 'RecordTypeId' in livef:
            flags += 'r'
        if 'ReplayId' in props or 'ReplayId' in livef or (g and not g.get('queryable') and g.get('createable') and n.endswith('Event')):
            flags += 'e'
        if n in TOOLING and not g:
            flags += 't'
        if not fields:
            flags += 'n'
            if 'e' not in flags:
                fields['Name'] = ['STRING', '', [], None]
        kids = {}
        for c in v.get('childRelationships') or []:
            kids.setdefault(c.get('relationshipName'), (c.get('childObject'), c.get('field'), c.get('cascadeDelete')))
        for c in (live or {}).get('childRelationships', []):
            if c['relationshipName'] not in kids:
                kids[c['relationshipName']] = (c['childSObject'], c['field'], c.get('cascadeDelete'))
                stats['children filled'] += 1
        prefix = g.get('keyPrefix') or v.get('keyPrefix') or prefixes.get(n.lower()) or (live or {}).get('keyPrefix') or ''
        catalog[n] = {'prefix': prefix, 'flags': flags, 'fields': fields, 'kids': kids}

    # Drop dangling relationships and back-fill lookup targets from them.
    for n, o in catalog.items():
        kept = {}
        for rel, (child, f, casc) in o['kids'].items():
            if not rel or not NAME.match(rel) or child not in catalog or f in COMMON or rel in GENERIC_CHILDREN or rel.endswith('Id'):
                continue
            spec = catalog[child]['fields'].get(f)
            if spec is None:
                if 'n' not in catalog[child]['flags'] or not NAME.match(f or ''):
                    continue
                spec = catalog[child]['fields'][f] = ['ID', '', [], None]
            if spec[0] == 'ID':
                spec[0], spec[2] = 'REFERENCE', [n]
            elif spec[0] != 'REFERENCE':
                continue
            elif n not in spec[2]:
                if len(spec[2]) >= MAX_REFS:
                    continue
                spec[2].append(n)
            kept[rel] = (child, f, casc)
        o['kids'] = kept

    # Upstream documents children for few parents; derive the conventional name for the rest.
    linked = {(n, c, f) for n, o in catalog.items() for c, f, _ in o['kids'].values()}
    covered = {n for n, o in catalog.items() if o['kids']}
    for child, o in catalog.items():
        if 'e' in o['flags']:
            continue
        for f, (t, _, refs, _) in o['fields'].items():
            if t != 'REFERENCE' or len(refs) != 1 or refs[0] not in catalog or refs[0] in ('User', 'Group'):
                continue
            parent = refs[0]
            if (parent, child, f) in linked or (parent in covered and 'n' not in o['flags'] and docs.get(parent, {}).get('childRelationships')):
                continue
            kids = catalog[parent]['kids']
            rel = plural(child)
            if parent == child:
                rel = 'Child' + rel
            elif f != parent + 'Id' and sum(1 for x in o['fields'].values() if x[2] == [parent]) > 1:
                continue
            if rel not in kids and rel not in catalog[parent]['fields']:
                kids[rel] = (child, f, False)
                stats['children derived'] += 1
    return catalog, stats


def plural(n):
    if re.search(r'[^aeiou]y$', n):
        return n[:-1] + 'ies'
    return n + ('es' if re.search(r'(s|x|z|ch|sh)$', n) else 's')


def write(catalog, header):
    picks = {}
    lines = []
    nf = nk = 0
    for n, o in catalog.items():
        fs = []
        for f, (t, flags, refs, pick) in o['fields'].items():
            s = f'{f}:{CODES[t]}{flags}'
            if refs:
                s += '>' + ','.join(refs)
            if pick:
                s += '#' + str(picks.setdefault(pick, len(picks)))
            fs.append(s)
        ks = [f'{r}:{c}:{f}' + ('!' if casc else '') for r, (c, f, casc) in o['kids'].items()]
        nf += len(fs)
        nk += len(ks)
        lines.append('\t'.join(['O', n, o['prefix'], o['flags'], ' '.join(fs), ' '.join(ks)]))
    with open(OUT, 'w', encoding='utf-8', newline='\n') as out:
        out.write(header)
        for p, i in picks.items():
            out.write(f'P\t{i}\t{"|".join(p)}\n')
        out.write('\n'.join(lines) + '\n')
    print(f'{len(catalog)} objects, {nf} fields, {nk} child relationships, {len(picks)} picklists, {os.path.getsize(OUT) // 1024} KiB')


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument('docs')
    ap.add_argument('prefixes')
    ap.add_argument('--org')
    ap.add_argument('--report', action='store_true')
    a = ap.parse_args()
    org = json.load(open(a.org, encoding='utf-8'))['objects'] if a.org else {}
    catalog, stats = build(a.docs, a.prefixes, org)
    sha = lambda r: subprocess.check_output(['git', '-C', r, 'rev-parse', 'HEAD'], text=True).strip()
    header = f'# sf-explorer/sf-doc-to-json {sha(a.docs)}\n# vladimyr/salesforce-key-prefixes {sha(a.prefixes)}\n'
    if org:
        header += '# types validated and gaps filled from REST describe of a test org (no picklist values)\n'
    write(catalog, header)
    if a.report:
        for k, v in stats.most_common():
            print(f'{v:6} {k}')


if __name__ == '__main__':
    sys.exit(main())
