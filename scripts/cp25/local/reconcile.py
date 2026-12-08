"""Reconcile CP25 inventory with read-only Vortex manifests and existing JSON backups."""
import argparse
import collections
import hashlib
import json
import os
from pathlib import Path, PureWindowsPath
import stat
import tempfile
from inventory import blocked, key, validate, write_json


def relative(value, empty=False):
    if value == '' and empty:
        return Path()
    if not isinstance(value, str) or not value:
        raise ValueError('INVALID_RELATIVE_PATH')
    p = PureWindowsPath(value)
    if p.anchor or any(x in ('.', '..') or ':' in x for x in p.parts) or not p.parts:
        raise ValueError('INVALID_RELATIVE_PATH')
    return Path(*p.parts)


def safe(root, rel):
    p = root
    for part in rel.parts:
        p = p / part
        if blocked(p.lstat()):
            raise ValueError('REPARSE_PATH')
    return p


def read_json(root, rel, limit=256*1024*1024):
    p = safe(root, rel)
    s = p.lstat()
    if not stat.S_ISREG(s.st_mode) or s.st_size > limit:
        raise ValueError('UNSUPPORTED_JSON_INPUT')
    data = json.loads(p.read_text(encoding='utf-8-sig'))
    t = p.lstat()
    if (key(s), s.st_size, s.st_mtime_ns) != (key(t), t.st_size, t.st_mtime_ns):
        raise ValueError('JSON_INPUT_DRIFT')
    return data


def unchanged(p, row):
    s = p.lstat()
    return (not blocked(s) and stat.S_ISREG(s.st_mode) and key(s) is not None
            and list(key(s)) == list(row['identity'] or [])
            and s.st_size == row['bytes'] and s.st_mtime_ns == row['mtime_ns'])


def indexed(rows, field):
    result = collections.defaultdict(list)
    for r in rows:
        result[field(r).casefold()].append(r)
    return result


def reconcile(inv, game, staging):
    if not inv['summary']['metadata_stable']:
        raise ValueError('UNSTABLE_INVENTORY')
    deployed = indexed(inv['deployed'], lambda r: r['path'])
    staged = indexed(inv['staged'], lambda r: r['owner']+'/'+r['path'])
    expected = {r['path'].casefold() for r in inv['deployed'] if r['state']=='HARDLINK_IDENTITY'}
    rows, seen, confirmed = [], set(), set()
    for m in inv['manifests']:
        rel = relative(m['path']); manifest = safe(game, rel)
        old = deployed.get(rel.as_posix().casefold(), [])
        if len(old)!=1 or not unchanged(manifest, old[0]):
            raise ValueError('MANIFEST_DRIFT')
        obj = read_json(game, rel)
        if (obj.get('deploymentMethod')!='hardlink_activator' or Path(obj['stagingPath'])!=staging
                or Path(obj['targetPath'])!=manifest.parent or len(obj['files'])!=m['count']):
            raise ValueError('MANIFEST_ROOT_OR_SCHEMA_MISMATCH')
        for entry in obj['files']:
            record = {'state':'UNRESOLVED'}
            try:
                owner = relative(entry['source'])
                if len(owner.parts)!=1 or entry.get('merged'):
                    raise ValueError('COMPOSITE_OR_INVALID_OWNER')
                path = relative(entry['relPath']); target = relative(entry.get('target') or '', True)
                game_rel = manifest.parent.relative_to(game)/target/path
                stage_rel = owner/path
                gk = game_rel.as_posix().casefold()
                record.update(owner=owner.name, path=game_rel.as_posix())
                if gk in seen:
                    confirmed.discard(gk)
                    raise ValueError('DUPLICATE_MANIFEST_TARGET')
                seen.add(gk)
                gs, ss = deployed.get(gk, []), staged.get(stage_rel.as_posix().casefold(), [])
                if len(gs)!=1 or len(ss)!=1:
                    raise ValueError('MISSING_OR_AMBIGUOUS_PATH')
                g,s=gs[0],ss[0]
                if g['state']!='HARDLINK_IDENTITY' or g['owner'].casefold()!=owner.name.casefold() or g['identity']!=s['identity']:
                    raise ValueError('OWNER_OR_IDENTITY_MISMATCH')
                if not unchanged(safe(game,game_rel),g) or not unchanged(safe(staging,stage_rel),s):
                    raise ValueError('FILE_DRIFT')
                record.update(state='MANIFEST_AND_HARDLINK',owner=g['owner']); confirmed.add(gk)
            except (OSError, ValueError, KeyError, TypeError) as e:
                record['state']=str(e) if isinstance(e, ValueError) else type(e).__name__
            rows.append(record)
    # A duplicate target invalidates all occurrences, including the first one.
    for r in rows:
        if r['state']=='MANIFEST_AND_HARDLINK' and r['path'].casefold() not in confirmed:
            r['state']='DUPLICATE_MANIFEST_TARGET'
    counts=collections.Counter(r['state'] for r in rows)
    return {'summary':{'manifest_entries':len(rows),'states':dict(counts),'unmatched_hardlink_files':len(expected-confirmed),
                       'inventory_scan_issues':sum(len(v) for v in inv['issues'].values())},'rows':rows,
            'unmatched_hardlink_paths':sorted(expected-confirmed),'inventory_issues':inv['issues']}


def positive(value):
    return int(value) if type(value) is int and value>0 else int(value) if isinstance(value,str) and value.isascii() and value.isdecimal() and len(value)<=15 and int(value)>0 else None


def backups(vortex):
    folder = Path('temp/state_backups_full')
    result=collections.defaultdict(list); info=[]
    try:
        root=safe(vortex,folder)
        if not root.is_dir(): return result,info
    except (OSError, ValueError): return result,info
    # Never open the live LevelDB or create a backup inside Vortex data.
    for p in sorted(root.glob('*.json')):
        try:
            data=read_json(vortex,folder/p.name)
            mods=data.get('persistent',data).get('mods',{}).get('cyberpunk2077',{})
            if not isinstance(mods,dict) or not mods:
                raise ValueError('NO_CP2077_MODS')
            n=0
            for mod in mods.values():
                if not isinstance(mod,dict): continue
                attrs=mod.get('attributes',{})
                if not isinstance(attrs,dict): continue
                install=mod.get('installationPath')
                if not isinstance(install,str) or not install: continue
                source=attrs.get('source')
                mid,fid=positive(attrs.get('modId')),positive(attrs.get('fileId'))
                if source!='nexus' or not mid:
                    if source!='nexus' and not mid and not fid:
                        result[install.casefold()].append((None,None,None))
                    continue
                version=attrs.get('version')
                version=version if isinstance(version,str) and len(version)<=100 and not any(c in version for c in ('/','\\','\n','\r')) else None
                result[install.casefold()].append((mid,fid,version)); n+=1
            info.append({'status':'OK','nexus_records':n})
        except (OSError,ValueError,TypeError,AttributeError):
            info.append({'status':'UNSUPPORTED_OR_UNREADABLE'})
    return result,info


def identity_rows(inv, rec, meta, env):
    owners=collections.Counter(r['owner'] for r in rec['rows'] if r['state']=='MANIFEST_AND_HARDLINK')
    kinds=collections.defaultdict(collections.Counter)
    sizes=collections.Counter()
    for r in inv['deployed']:
        if r['state']=='HARDLINK_IDENTITY' and r['owner']:
            suffix=Path(r['path']).suffix.casefold()
            kind=suffix if suffix in ('.archive','.reds','.lua','.dll','.asi','.xl','.yaml','.yml','.tweak','.xml','.json') else 'other'
            kinds[r['owner']][kind]+=1
            sizes[r['owner']]+=r['bytes']
    rows=[]; private=[]
    for owner in sorted(inv['owners'],key=str.casefold):
        # Opaque owner identity; do not export folder names or raw metadata.
        oid=hashlib.sha256((env+'\0'+owner).encode('utf-8')).hexdigest()[:20]
        candidates=sorted(set(meta.get(owner.casefold(),[])),key=str)
        row={'owner_id':oid,'hardlink_files':inv['active'].get(owner,0),'manifest_verified_files':owners.get(owner,0),
             'staged_files':inv['owners'][owner],'deployed_bytes':sizes[owner],'file_kinds':dict(kinds[owner]),
             'upstream_content_equivalence':'NOT_EVALUATED','metadata_state':('LOCAL_METADATA_CANDIDATE' if candidates==[(None,None,None)] else
                               'BACKUP_CANDIDATE' if len(candidates)==1 else 'CONFLICTING_BACKUP' if candidates else 'NO_BACKUP_MATCH'),
             'nexus_candidates':[{'mod_id':m,'file_id':f,'version':v} for m,f,v in candidates if m is not None]}
        rows.append(row);private.append(dict(row,staging_owner=owner))
    return rows,private


def main():
    p=argparse.ArgumentParser(description=__doc__)
    for n in ('source-game','source-staging','target-game','target-staging','vortex-data','work'): p.add_argument('--'+n,required=True,type=Path)
    a=p.parse_args(); sg,ss,tg,ts,v,w=validate([a.source_game,a.source_staging,a.target_game,a.target_staging,a.vortex_data,a.work])
    available=[x for x in w.glob('inventory-*') if x.is_dir() and not blocked(x.lstat()) and (x/'summary.json').is_file()]
    if not available: raise SystemExit('NO_A1_INVENTORY')
    folder=max(available,key=lambda x:(x.stat().st_mtime_ns,x.name))
    meta,info=backups(v); out=Path(tempfile.mkdtemp(prefix='reconcile-',dir=w)); report={'backup_results':info,'environments':{}}
    for env,game,stage in [('CP231',sg,ss),('CP25',tg,ts)]:
        print('Reconciling '+env,flush=True)
        inv=read_json(folder,Path(env+'.private.json')); rec=reconcile(inv,game,stage)
        rows,private=identity_rows(inv,rec,meta,env)
        write_json(out/(env+'.private.json'),{'reconciliation':rec,'owners':private})
        report['environments'][env]={'summary':rec['summary'],'owner_metadata_states':dict(collections.Counter(r['metadata_state'] for r in rows if r['hardlink_files'])),'owners':rows}
    write_json(out/'identity-summary.json',report)
    print('Share only: '+str(out/'identity-summary.json'),flush=True)


if __name__=='__main__': main()
