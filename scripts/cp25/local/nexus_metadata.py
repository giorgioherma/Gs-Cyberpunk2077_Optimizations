"""Local CP25 Nexus release metadata only. Python 3.10+, no downloads or installs."""
import argparse
import collections
import getpass
import hashlib
import json
import os
from pathlib import Path
import re
import stat
import tempfile
import time
import urllib.error
import urllib.request

API = 'https://api.nexusmods.com/v1'
ACTIVE = {'MAIN', 'UPDATE', 'OPTIONAL', 'MISCELLANEOUS'}
PATCH = re.compile(r'\b(?:game|patch|cyberpunk(?:\s+2077)?|update)\s*(?:version\s*)?v?2[.]5(?:0)?\b|\b2[.]5(?:0)?\s*(?:game|patch|compatib|support)', re.I)


def require(ok, code):
    if not ok:
        raise ValueError(code)


def safe_dir(path):
    path = Path(os.path.abspath(path))
    for p in reversed((path, *path.parents)):
        s = p.lstat()
        require(stat.S_ISDIR(s.st_mode) and not getattr(s, 'st_file_attributes', 0) & 0x400, 'UNSAFE_DIRECTORY')
    return path


def read_json(path):
    s = path.lstat()
    require(stat.S_ISREG(s.st_mode) and not getattr(s, 'st_file_attributes', 0) & 0x400, 'UNSAFE_INPUT')
    return json.loads(path.read_text(encoding='utf-8-sig'))


def write_atomic(path, data):
    if path.exists() or path.is_symlink():
        s = path.lstat()
        require(stat.S_ISREG(s.st_mode) and s.st_nlink == 1 and not getattr(s, 'st_file_attributes', 0) & 0x400, 'UNSAFE_OUTPUT')
    fd, name = tempfile.mkstemp(dir=path.parent, prefix='.metadata-')
    try:
        with os.fdopen(fd, 'w', encoding='utf-8') as f:
            json.dump(data, f, ensure_ascii=True, indent=2)
            f.write('\n')
        os.replace(name, path)
    finally:
        if os.path.exists(name): os.unlink(name)


def positive(x):
    return type(x) is int and x > 0


def clean(body):
    require(isinstance(body, dict) and isinstance(body.get('files'), list) and isinstance(body.get('file_updates'), list), 'NEXUS_SCHEMA')
    files = []
    ids = set()
    for r in body['files']:
        require(isinstance(r, dict) and positive(r.get('file_id')) and r['file_id'] not in ids, 'NEXUS_FILE_ID')
        ids.add(r['file_id'])
        files.append({k: r.get(k) for k in ('file_id', 'name', 'version', 'category_name', 'uploaded_timestamp', 'description')})
    updates = []
    for r in body['file_updates']:
        require(isinstance(r, dict) and positive(r.get('old_file_id')) and positive(r.get('new_file_id')), 'NEXUS_UPDATE_ID')
        updates.append([r['old_file_id'], r['new_file_id']])
    return {'files': files, 'updates': updates}


def assess(data, installed):
    files = {f['file_id']: f for f in data['files']}
    edges = collections.defaultdict(set)
    for a,b in data['updates']: edges[a].add(b)
    seen, pending = {installed}, [installed]
    while pending:
        a = pending.pop()
        for b in sorted(edges[a]):
            if b not in seen: seen.add(b); pending.append(b)
    indegree = {i: 0 for i in seen}
    for i in seen:
        for j in edges[i]: indegree[j] += 1
    queue = collections.deque(i for i in seen if not indegree[i]); visited = 0
    while queue:
        i = queue.popleft(); visited += 1
        for j in edges[i]:
            indegree[j] -= 1
            if not indegree[j]: queue.append(j)
    cycle = visited != len(seen)
    old = files.get(installed, {})
    leaves = sorted(i for i in seen if i != installed and not edges[i])
    active = [i for i in leaves if str(files.get(i, {}).get('category_name')).upper() in ACTIVE]
    if edges[installed] and (cycle or not leaves or any(i not in active for i in leaves)):
        state = 'LINKED_CHAIN_REVIEW'
    elif len(active) > 1: state = 'MULTIPLE_LINKED_REPLACEMENTS'
    elif active: state = 'LINKED_REPLACEMENT_AVAILABLE'
    elif installed not in files: state = 'INSTALLED_FILE_NOT_LISTED'
    else: state = 'NO_LINKED_REPLACEMENT_FOUND'
    def mention(i):
        f = files.get(i, {})
        return bool(PATCH.search(' '.join(str(f.get(k) or '') for k in ('name','description'))))
    return {'state': state, 'installed_listed': installed in files, 'installed_category': old.get('category_name'),
            'installed_patch_mention': mention(installed), 'linked_leaf_ids': leaves, 'available_linked_ids': active,
            'linked_patch_mention_ids': [i for i in active if mention(i)]}


class Stop(Exception): pass


class NoRedirect(urllib.request.HTTPRedirectHandler):
    def redirect_request(self, *args, **kwargs): return None


class Client:
    def __init__(self, token, budget):
        self.token, self.budget, self.calls, self.remaining = token, budget, 0, None
        self.opener = urllib.request.build_opener(NoRedirect())
    def request(self, route):
        for attempt in range(3):
            if self.calls >= self.budget: raise Stop('REQUEST_BUDGET')
            if self.remaining == 0: raise Stop('RATE_LIMIT')
            if self.calls: time.sleep(1)
            self.calls += 1
            req = urllib.request.Request(API + route, headers={'apikey': self.token, 'Accept':'application/json', 'User-Agent':'GCO-CP25-local-assessment/1', 'Application-Name':'GCO-CP25-local-assessment', 'Application-Version':'1.0'})
            try:
                with self.opener.open(req, timeout=30) as r:
                    self.quota(r.headers)
                    return 'OK', json.load(r)
            except urllib.error.HTTPError as e:
                self.quota(e.headers)
                if e.code in (401, 429): raise Stop('HTTP_'+str(e.code)) from None
                if e.code in (403,404,410,451): return 'HTTP_'+str(e.code), None
                if e.code >= 500 and attempt < 2: continue
                return 'HTTP_'+str(e.code), None
            except (urllib.error.URLError, TimeoutError, OSError):
                if attempt < 2: continue
                raise Stop('NETWORK_FAILURE') from None
            except (ValueError, UnicodeError): return 'INVALID_JSON', None
        raise Stop('RETRY_EXHAUSTED')
    def quota(self, headers):
        values = [int(headers[k]) for k in ('X-RL-Hourly-Remaining','X-RL-Daily-Remaining') if str(headers.get(k,'')).isdigit()]
        if values: self.remaining = min(values)


def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument('--work',type=Path,default=Path(__file__).absolute().parent)
    p.add_argument('--max-requests',type=int,default=700)
    a = p.parse_args(); require(1 <= a.max_requests <= 1500,'INVALID_BUDGET')
    w = safe_dir(a.work)
    folders = [x for x in w.glob('reconcile-*') if x.is_dir() and not x.is_symlink() and (x/'identity-summary.json').is_file()]
    require(bool(folders),'NO_A2_REPORT')
    source = safe_dir(max(folders,key=lambda x:(x.stat().st_mtime_ns,x.name)))/'identity-summary.json'
    report = read_json(source)
    env = report['environments']['CP231']
    require(env['summary']['unmatched_hardlink_files']==0 and env['summary']['states']=={'MANIFEST_AND_HARDLINK':env['summary']['manifest_entries']},'INCOMPLETE_MANIFEST_RECONCILIATION')
    owners = [r for r in env['owners'] if r['hardlink_files'] and r['metadata_state']=='BACKUP_CANDIDATE']
    by_mod = collections.defaultdict(list)
    for r in owners:
        require(len(r['nexus_candidates'])==1,'AMBIGUOUS_IDENTITY')
        c=r['nexus_candidates'][0]; require(positive(c['mod_id']) and positive(c['file_id']),'INVALID_NEXUS_ID')
        by_mod[c['mod_id']].append(r)
    priority = lambda mid: (not any('.dll' in r['file_kinds'] or '.asi' in r['file_kinds'] for r in by_mod[mid]),not any('.reds' in r['file_kinds'] or '.lua' in r['file_kinds'] for r in by_mod[mid]),mid)
    cache = w/'nexus-cache'; cache.mkdir(exist_ok=True); cache=safe_dir(cache)
    evidence = {}; pending = []
    for mid in sorted(by_mod,key=priority):
        path=cache/(str(mid)+'.json')
        old = read_json(path) if path.exists() or path.is_symlink() else None
        if isinstance(old,dict) and old.get('schema')==1 and old.get('mod_id')==mid and 0<=time.time()-old.get('checked_at',0)<86400*(7 if old.get('status')=='OK' else 1): evidence[mid]=old
        else: pending.append(mid)
    client=None; stopped=None
    if pending:
        token=os.environ.get('NEXUS_API_KEY') or getpass.getpass('Nexus API key (hidden; local only): ')
        require(bool(token.strip()),'NO_API_KEY')
        client=Client(token.strip(),a.max_requests)
        try:
            status,_=client.request('/users/validate.json')
            if status!='OK': raise Stop('AUTH_'+status)
            for i,mid in enumerate(pending,1):
                print(f'Metadata {i}/{len(pending)} — Nexus mod {mid}',flush=True)
                status,body=client.request(f'/games/cyberpunk2077/mods/{mid}/files.json')
                row={'schema':1,'mod_id':mid,'checked_at':int(time.time()),'status':status}
                if status=='OK':
                    try: row['data']=clean(body)
                    except ValueError: row['status']='SCHEMA_REVIEW'
                # Retry transient errors on a later invocation; cache only valid or explicit resource-level results.
                if row['status'] in {'OK','HTTP_403','HTTP_404','HTTP_410','HTTP_451'}: write_atomic(cache/(str(mid)+'.json'),row)
                evidence[mid]=row
        except Stop as e: stopped=str(e)
        except KeyboardInterrupt: stopped='USER_INTERRUPT'
    rows=[]
    for mid in sorted(by_mod):
        e=evidence.get(mid,{'status':'NOT_QUERIED'})
        for r in by_mod[mid]:
            fid=r['nexus_candidates'][0]['file_id']; state=assess(e['data'],fid) if e['status']=='OK' else {'state':e['status']}
            rows.append({'owner_id':r['owner_id'],'mod_id':mid,'file_id':fid,**state})
    summary={'schema':1,'scope':'release metadata; no compatibility verdicts','input_sha256':hashlib.sha256(source.read_bytes()).hexdigest(),
             'mod_ids':len(by_mod),'owner_packages':len(owners),'mod_metadata_status':dict(collections.Counter(evidence.get(mid,{'status':'NOT_QUERIED'})['status'] for mid in by_mod)),
             'owner_states':dict(collections.Counter(r['state'] for r in rows)),'requests_this_run':client.calls if client else 0,'quota_remaining':client.remaining if client else None,'stop_reason':stopped,'rows':rows}
    out=Path(tempfile.mkdtemp(prefix='nexus-',dir=w))/'nexus-summary.json';write_atomic(out,summary)
    print('Share only: '+str(out),flush=True)


if __name__=='__main__': main()
