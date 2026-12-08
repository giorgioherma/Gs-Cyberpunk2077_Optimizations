"""Plan isolated SCC candidate composition from existing effective inventories.
No writes to games, no source changes or compilation. Retain all owner evidence.
"""
import argparse
import collections
import hashlib
import json
from pathlib import Path
import tempfile

from deployed_code import snapshot, find_rtti, git_blob, ENGINE_BLOB


def compiler_scope(path):
    p = path.casefold().split('/')
    return p[-1].endswith('.reds') and (p[:2] == ['r6', 'scripts'] and len(p) >= 3 or p[:2] == ['red4ext', 'plugins'] and len(p) >= 4)


def root_key(path):
    parts = path.split('/')
    return '/'.join(parts[:3]) if len(parts) > 3 else '/'.join(parts[:2])


def oid(env, owner):
    return hashlib.sha256((env+'\0'+owner).encode('utf-8')).hexdigest()[:20] if owner is not None else None


def groups(env, rows):
    by_owner = collections.defaultdict(list)
    for r in rows:
        if compiler_scope(r['path']):
            by_owner[r.get('owner')].append(r)
    out = []
    for owner, files in sorted(by_owner.items(), key=lambda x: x[0] or ''):
        out.append({'owner':owner,'owner_id':oid(env,owner),'files':len(files),
                    'roots':dict(collections.Counter(root_key(r['path']) for r in files))})
    return out


def overlap(source, target):
    t = {r['path'].casefold():r for r in target}
    matches = collections.defaultdict(list)
    for s in source:
        r = t.get(s['path'].casefold())
        if r is not None:
            matches[(s.get('owner'),r.get('owner'))].append(s['path'])
    return [{'source_owner':a,'source_owner_id':oid('CP231',a),'target_owner':b,'target_owner_id':oid('CP25',b),'same_paths':len(p),'examples':p[:5]} for (a,b),p in sorted(matches.items(),key=lambda x: (x[0][0] or '', x[0][1] or ''))]


def main():
    p=argparse.ArgumentParser(description=__doc__)
    for key in ('work','source-game','target-game'): p.add_argument('--'+key,type=Path,required=True)
    p.add_argument('--rtti-search',type=Path,action='append',default=[])
    a=p.parse_args(); w=a.work.resolve()
    roots={'CP231':a.source_game.resolve(),'CP25':a.target_game.resolve()}
    if any(w==r or w.is_relative_to(r) or r.is_relative_to(w) for r in roots.values()): raise ValueError('workspace overlaps game')
    invdir=max((p for p in w.glob('inventory-*') if all((p/(e+'.private.json')).is_file() for e in roots)),key=lambda p:p.stat().st_mtime_ns)
    inv={}; identity={}; ignored={}
    for env in roots:
        raw=(invdir/(env+'.private.json')).read_bytes(); d=json.loads(raw)
        if not d['summary']['metadata_stable']: raise ValueError('unstable inventory')
        identity[env]=hashlib.sha256(raw).hexdigest()
        inv[env]=[r for r in d['deployed'] if compiler_scope(r['path'])]
        ignored[env]=[{'path':r['path'],'owner':r.get('owner')} for r in d['deployed'] if r['path'].casefold().endswith('.reds') and not compiler_scope(r['path'])]
    baseline=max((p for p in w.glob('D1-SCC-*') if (p/'baseline'/'scc-result.json').is_file()),key=lambda p:p.stat().st_mtime_ns)
    status=json.loads((baseline/'baseline'/'scc-result.json').read_text(encoding='utf-8-sig'))
    if status.get('success') is not True or status.get('compilerVersion')!='0.5.32': raise ValueError('no successful target baseline')
    base=baseline/'baseline'/'source'
    expected={p.relative_to(base).as_posix().casefold():p for p in base.rglob('*.reds') if compiler_scope(p.relative_to(base).as_posix())}
    drift=[]
    for row in inv['CP25']:
        try:
            p=expected.pop(row['path'].casefold(),None)
            if p is None or hashlib.sha256(p.read_bytes()).hexdigest()!=snapshot(roots['CP25'],row).sha256:
                drift.append({'path':row['path'],'reason':'BASELINE_BYTES_OR_PATH_MISMATCH'})
        except (OSError,ValueError) as e: drift.append({'path':row['path'],'reason':str(e)})
    drift.extend({'path':p,'reason':'NOT_IN_INVENTORY'} for p in expected)
    report={'inventory_sha256':identity,'baseline':baseline.name,'target_baseline_drift':drift,'source_groups':groups('CP231',inv['CP231']),'target_groups':groups('CP25',inv['CP25']),'same_path_owner_pairs':overlap(inv['CP231'],inv['CP25']),'other_redscript_paths':ignored,'scope':'candidate composition evidence only; owner pairs not automatic replacements'}
    out=Path(tempfile.mkdtemp(prefix='D2-plan-',dir=w))/'candidate-plan.json'
    out.write_text(json.dumps(report,indent=2),encoding='utf-8')
    print('Owner plan saved:',out,flush=True)
    # Separate, narrowly scoped RTTI query; preserve plan even if dumps fail.
    try:
        import cet_rtti_compatibility as engine
        if git_blob(Path(engine.__file__).read_bytes())!=ENGINE_BLOB: raise ValueError('RTTI engine blob mismatch')
        root=find_rtti(engine,w,None,a.rtti_search)
        if root is None: raise ValueError('RTTI_PAIR_MISSING')
        pair=engine.Pair(root)
        refs=[('hook','LoadListItem','SetMetadata'),('method','gametargetingTargetingSystem','GetCrosshairData')]
        report['targeted_rtti']=[{'reference':ref,'CP231':sorted(pair.old.lookup(*ref),key=repr),'CP25':sorted(pair.new.lookup(*ref),key=repr)} for ref in refs]
    except (OSError,ValueError,RuntimeError,ImportError) as e: report['targeted_rtti_error']=str(e)
    out.write_text(json.dumps(report,indent=2),encoding='utf-8')
    print('SEND ME:',out,flush=True)


if __name__=='__main__':main()
