"""Read-only CP25 inventory checkpoint. Python 3.10+. No network or mod execution."""
import argparse
import collections
import hashlib
import json
import os
from pathlib import Path
import shutil
import stat
import tempfile

VERSION = '1.1'
REPARSE = 0x400

def blocked(s):
    return stat.S_ISLNK(s.st_mode) or bool(getattr(s, 'st_file_attributes', 0) & REPARSE)

def check_path(p):
    p = Path(os.path.abspath(p))
    for q in reversed((p, *p.parents)):
        if blocked(q.lstat()):
            raise ValueError('Reparse point in root: ' + str(q))
    if not p.is_dir():
        raise ValueError('Not a directory: ' + str(p))
    return p

def validate(paths):
    roots = [check_path(p) for p in paths]
    for i, a in enumerate(roots):
        for b in roots[i+1:]:
            if a == b or a in b.parents or b in a.parents:
                raise ValueError('Overlapping roots: ' + str(a) + ' / ' + str(b))
    return roots

def walk(root, issues):
    pending = [root]
    while pending:
        d = pending.pop()
        try:
            with os.scandir(d) as entries:
                children = sorted(entries, key=lambda e: (e.name.casefold(), e.name))
        except OSError as e:
            issues.append({'path': str(d.relative_to(root)), 'reason': type(e).__name__})
            continue
        for entry in children:
            p = Path(entry.path)
            try:
                s = p.lstat()  # do not use DirEntry.stat: Windows identity may be zero
                if blocked(s):
                    issues.append({'path': str(p.relative_to(root)), 'reason': 'REPARSE_SKIPPED'})
                elif stat.S_ISDIR(s.st_mode):
                    pending.append(p)
                elif stat.S_ISREG(s.st_mode):
                    yield p, s
            except OSError as e:
                issues.append({'path': str(p.relative_to(root)), 'reason': type(e).__name__})

def key(s):
    return (s.st_dev, s.st_ino) if s.st_ino and s.st_dev else None

def fingerprint(p, s):
    h = hashlib.sha256()
    with p.open('rb') as f:
        if key(os.fstat(f.fileno())) != key(s):
            raise OSError('File identity changed')
        for chunk in iter(lambda: f.read(1024 * 1024), b''):
            h.update(chunk)
    t = p.lstat()
    if (key(t), t.st_size, t.st_mtime_ns) != (key(s), s.st_size, s.st_mtime_ns):
        raise OSError('File changed during hash')
    return h.hexdigest()

def modlike(rel):
    p = rel.casefold()
    return (p.startswith(('archive/pc/mod/', 'r6/scripts/', 'r6/tweaks/', 'r6/input/', 'r6/config/', 'red4ext/', 'mods/', 'bin/x64/plugins/', 'engine/config/'))
            or Path(p).suffix in {'.lua','.reds','.asi','.dll','.xl','.yaml','.yml','.archive','.tweak'})

def manifest_info(root, p, issues):
    try:
        if p.stat().st_size > 64 * 1024 * 1024:
            raise ValueError('manifest too large')
        obj = json.loads(p.read_text(encoding='utf-8-sig'))
        if not isinstance(obj, dict):
            raise ValueError('unknown schema')
        rows = obj.get('files', [])
        if not isinstance(rows, list):
            raise ValueError('unknown file schema')
        return {'path': p.relative_to(root).as_posix(), 'keys': sorted(obj),
                'method': obj.get('deploymentMethod') if obj.get('deploymentMethod') in ('hardlink','hardlink_activator','symlink','symlink_activator','move','move_activator') else 'UNKNOWN', 'count': len(rows),
                'entry_keys': sorted({k for row in rows[:20] if isinstance(row, dict) for k in row})}
    except (OSError, ValueError, UnicodeError) as e:
        issues.append({'path': p.relative_to(root).as_posix(), 'reason': 'MANIFEST_' + type(e).__name__})
        return None

def scan(game, staging):
    si, gi = [], []
    by_id, by_rel = collections.defaultdict(list), collections.defaultdict(list)
    owners, active, status, types = collections.Counter(), collections.Counter(), collections.Counter(), collections.Counter()
    staged, deployed, manifests = [], [], []
    for p,s in walk(staging, si):
        parts = p.relative_to(staging).parts
        if len(parts) < 2:
            continue
        owner, rel = parts[0], '/'.join(parts[1:])
        row = (owner,rel,p,s)
        owners[owner] += 1
        staged.append({'owner':owner,'path':rel,'bytes':s.st_size,'identity':key(s),'mtime_ns':s.st_mtime_ns})
        if key(s): by_id[key(s)].append(row)
        by_rel[rel.casefold()].append(row)
    for p,s in walk(game, gi):
        rel = p.relative_to(game).as_posix()
        if p.name.casefold() in {'vortex.deployment.json','__vortex_deployment.json'}:
            info=manifest_info(game,p,gi)
            if info: manifests.append(info)
        candidates = by_rel.get(rel.casefold(), [])
        links = by_id.get(key(s), []) if key(s) else []
        linked = sorted({r[0] for r in links})
        possible = sorted({r[0] for r in candidates})
        winner = None
        if len(linked)==1:
            state,winner='HARDLINK_IDENTITY',linked[0]
        elif linked:
            state='AMBIGUOUS_HARDLINK'
        else:
            # Equal bytes provide a candidate, not proof of deployment ownership.
            same = [r for r in candidates if r[3].st_size==s.st_size]
            matches = set()
            if same:
                try:
                    digest = fingerprint(p,s)
                    for owner,_,sp,ss in same:
                        if fingerprint(sp,ss)==digest: matches.add(owner)
                    possible=sorted(matches) if matches else possible
                    state='BYTE_MATCH_UNVERIFIED' if matches else 'PATH_MATCH_DIFFERENT'
                except OSError:
                    state='HASH_FAILED'
            else:
                state='PATH_MATCH_DIFFERENT' if candidates else 'UNATTRIBUTED'
        if winner: active[winner]+=1
        status[state]+=1
        kind='POTENTIALLY_MOD_RELEVANT' if modlike(rel) else 'OTHER_UNCLASSIFIED'
        types[kind]+=1
        deployed.append({'path':rel,'bytes':s.st_size,'identity':key(s),'mtime_ns':s.st_mtime_ns,'kind':kind,'state':state,'owner':winner,'path_candidates':possible,'hardlink_candidates':linked})
    def snapshot(rows, staged_tree=False):
        return {(r['owner']+'/'+r['path'] if staged_tree else r['path']): (r['identity'],r['bytes'],r['mtime_ns']) for r in rows}
    def current(root, staged_tree=False):
        problems=[]
        values={p.relative_to(root).as_posix():(key(s),s.st_size,s.st_mtime_ns) for p,s in walk(root,problems) if not staged_tree or len(p.relative_to(root).parts)>=2}
        return values
    stable = snapshot(staged,True)==current(staging,True) and snapshot(deployed)==current(game)
    summary={'metadata_stable':stable,'staged_files':len(staged),'game_files':len(deployed),'staged_owner_folders':len(owners),
             'identity_verified_owners':len(active),'ownership_states':dict(status),'file_scope':dict(types),
             'manifest_shapes':[{k:v for k,v in m.items() if k!='path'} for m in manifests],
             'staging_scan_issues':len(si),'game_scan_issues':len(gi),
             'folders_without_verified_winner':len(set(owners)-set(active)),
             'base_archive_candidates':sum(r['path'].casefold().startswith(('archive/pc/content/','archive/pc/ep1/')) and r['path'].casefold().endswith('.archive') for r in deployed),
             'baseline_candidates':{name:next((r['bytes'] for r in deployed if r['path'].casefold()==name),None) for name in ('bin/x64/cyberpunk2077.exe','r6/cache/tweakdb.bin','r6/cache/tweakdb_ep1.bin','r6/cache/final.redscripts','r6/cache/final.redscripts.modded')}}
    return {'summary':summary,'deployed':deployed,'staged':staged,'owners':dict(owners),'active':dict(active),'manifests':manifests,'issues':{'staging':si,'game':gi}}

def write_json(path, data):
    # exclusive creation inside a fresh workspace child, never replace an existing file
    with path.open('x',encoding='utf-8') as f:
        json.dump(data,f,ensure_ascii=True,indent=2)
        f.write('\n')

def main():
    parser=argparse.ArgumentParser(description=__doc__)
    for name in ('source-game','source-staging','target-game','target-staging','vortex-data','work'):
        parser.add_argument('--'+name,required=True,type=Path)
    args=parser.parse_args()
    sg,ss,tg,ts,v,w=validate([args.source_game,args.source_staging,args.target_game,args.target_staging,args.vortex_data,args.work])
    out=Path(tempfile.mkdtemp(prefix='inventory-',dir=w))
    summary={'scanner':VERSION,'scope':'initial identity inventory; no compatibility verdicts','workspace_free_bytes':shutil.disk_usage(w).free,'vortex_top_level':{},'environments':{},'tool_discovery':{n:bool(shutil.which(n)) for n in ('WolvenKit.CLI.exe','wolvenkit.cli','dotnet','git')}}
    # Do not open the live LevelDB or read any account/credential values.
    for name in ('state.v2','state.v2.json','state.json','profiles','cyberpunk2077'):
        p=v/name
        try:
            s=p.lstat(); summary['vortex_top_level'][name]='REPARSE' if blocked(s) else 'DIRECTORY' if stat.S_ISDIR(s.st_mode) else 'FILE'
        except FileNotFoundError: summary['vortex_top_level'][name]='ABSENT'
    for name,game,stage in [('CP231',sg,ss),('CP25',tg,ts)]:
        print('Scanning '+name,flush=True)
        result=scan(game,stage)
        write_json(out/(name+'.private.json'),result)
        summary['environments'][name]=result['summary']
    write_json(out/'summary.json',summary)
    print('Completed inventory checkpoint: '+str(out/'summary.json'),flush=True)
    if not all(e['metadata_stable'] for e in summary['environments'].values()):
        raise SystemExit('INPUT_DRIFT: do not use inventory as stable evidence; close games and Vortex and rerun')

if __name__=='__main__': main()
