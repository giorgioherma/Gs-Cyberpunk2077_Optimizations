"""CP25 read-only archive index assessment. Layout: WolvenKit 9.1.0 ArchiveReader.
No extraction; stored index equality is not full content equality.
"""
import argparse
import collections
import hashlib
import json
import os
from pathlib import Path, PureWindowsPath
import sqlite3
import struct
import tempfile
import zipfile

HEADER=struct.Struct('<IIQIQIQ')
INDEX=struct.Struct('<IIQIII')
ENTRY=struct.Struct('<QqIIIII20s')
SEG=struct.Struct('<QII')
MAGIC=1380009042

def require(ok, reason):
    if not ok: raise ValueError(reason)

def read_index(path, allow_duplicates=False):
    with path.open('rb') as f:
        size=os.fstat(f.fileno()).st_size
        magic,version,pos,length,debug,debugsize,declared=HEADER.unpack(f.read(HEADER.size))
        require(magic==MAGIC and version==12,'unsupported archive magic/version')
        require(pos>=172 and INDEX.size<=length<=size-pos,'invalid index range')
        f.seek(pos); data=f.read(length)
        require(len(data)==length,'truncated index')
    off,ts,crc,n,ns,nd=INDEX.unpack_from(data)
    end=INDEX.size+n*ENTRY.size+ns*SEG.size+nd*8
    require(end<=length,'invalid table counts')
    segments=list(SEG.iter_unpack(data[INDEX.size+n*ENTRY.size:INDEX.size+n*ENTRY.size+ns*SEG.size]))
    for offset,z,s in segments:
        require(offset<=size and z<=size-offset,'invalid segment range')
    deps=data[INDEX.size+n*ENTRY.size+ns*SEG.size:end]
    seen=set()
    for key,stamp,inline,start,stop,ds,de,sha in ENTRY.iter_unpack(data[INDEX.size:INDEX.size+n*ENTRY.size]):
        require(allow_duplicates or key not in seen,'duplicate key inside archive');seen.add(key)
        require(start<stop<=ns and ds<=de<=nd, f'invalid entry range: key={key} segments={start}:{stop}/{ns} dependencies={ds}:{de}/{nd}')
        ss=segments[start:stop]
        # WolvenKit reports decompressed first segment + compressed buffer sizes.
        wk_size=ss[0][2]+sum(x[1] for x in ss[1:]); zsize=sum(x[1] for x in ss)
        raw_sizes=b''.join(struct.pack('<I',x[2]) for x in ss)
        dep=deps[ds*8:de*8]
        yield (struct.pack('<Q',key),sha,raw_sizes,dep,wk_size,zsize,len(ss),inline)

def probe(w, roots):
    candidates=sorted(w.glob('B1-Probe-*.zip'),key=lambda p:p.stat().st_mtime_ns,reverse=True)
    require(bool(candidates),'B1 probe ZIP not found in workspace')
    with zipfile.ZipFile(candidates[0]) as z:
        report={}
        for name,env in [('CP231','CP231'),('CP25','CP25'),('MOD','CP231')]:
            d=json.loads(z.read(name+'.json'));p=Path(d['ArchiveAbsolutePath']);require(p.is_relative_to(roots[env]),'probe outside expected game')
            rows={int.from_bytes(r[0],'little'):r for r in read_index(p)}
            files=d['Files'];require(len(rows)==len(files),'probe count mismatch')
            for k,v in files.items():
                require(int(k)==v['Key'] and int(k) in rows,'probe key mismatch')
                require(rows[int(k)][4:6]==(v['Size'],v['ZSize']),'probe size mismatch')
            report[name]={'archive':p.name,'entries':len(rows),'nonzero_sha1':sum(r[1]!=bytes(20) for r in rows.values()),'dependencies':sum(len(r[3])//8 for r in rows.values())}
    return report

def unchanged(path,row):
    s=path.lstat();return not path.is_symlink() and not getattr(s,'st_file_attributes',0)&0x400 and s.st_size==row['bytes'] and s.st_mtime_ns==row['mtime_ns'] and [s.st_dev,s.st_ino]==row['identity']

def category(row):
    path=row['path'].casefold()
    if not row.get('owner') and row['state']=='UNATTRIBUTED' and path.startswith(('archive/pc/content/','archive/pc/ep1/')):return 'base_candidate'
    return 'mod_candidate'

def compare_base(db):
    db.execute('CREATE TABLE delta(k BLOB PRIMARY KEY, state TEXT NOT NULL) WITHOUT ROWID')
    db.execute('CREATE INDEX entries_key ON entries(k,archive)')
    q='SELECT e.k,a.env,e.sha,e.raw,e.deps,e.inline FROM entries e JOIN archives a ON a.id=e.archive WHERE a.kind=\'base_candidate\' ORDER BY e.k'
    current=None; sides=collections.defaultdict(set);batch=[];counts=collections.Counter()
    def finish():
        a,b=sides['CP231'],sides['CP25']
        if not a: state='ADDED'
        elif not b: state='REMOVED'
        elif len(a)>1 or len(b)>1: state='MULTIPLE_INDEX_SIGNATURES'
        elif any(x[0]==bytes(20) for x in a|b):state='ZERO_SHA1'
        elif a==b:state='INDEX_SIGNATURE_EQUAL'
        else:state='INDEX_SIGNATURE_DIFFERENT'
        counts[state]+=1;batch.append((current,state))
    for k,env,sha,raw,deps,inline in db.execute(q):
        if current is not None and current!=k:
            finish();sides.clear()
            if len(batch)>=10000:db.executemany('INSERT INTO delta VALUES(?,?)',batch);batch.clear()
        current=k;sides[env].add((sha,raw,deps,inline))
    if current is not None:finish()
    db.executemany('INSERT INTO delta VALUES(?,?)',batch);db.commit();return dict(counts)

def mod_report(db):
    result=[]
    for aid,path,owner in db.execute("SELECT id,path,owner FROM archives WHERE env='CP231' AND kind='mod_candidate' ORDER BY path"):
        counts=dict(db.execute('SELECT COALESCE(d.state,\'ABSENT_FROM_BOTH_BASE_INDEXES\'),count(DISTINCT e.k) FROM entries e LEFT JOIN delta d ON d.k=e.k WHERE e.archive=? GROUP BY 1',(aid,)))
        # Explicit archive-index dependencies only; absent dependency may come from another mod.
        deps={d[0] for (blob,) in db.execute('SELECT deps FROM entries WHERE archive=?',(aid,)) for d in struct.iter_unpack('<8s',blob)}
        dep_counts=collections.Counter()
        for k in deps:
            r=db.execute('SELECT state FROM delta WHERE k=?',(k,)).fetchone();dep_counts[r[0] if r else 'ABSENT_FROM_BOTH_BASE_INDEXES']+=1
        result.append({'path':path,'owner':owner,'resources':counts,'explicit_dependencies':dict(dep_counts)})
    return result

def schema(db):
    db.executescript("""
    CREATE TABLE archives(id INTEGER PRIMARY KEY,env TEXT,kind TEXT,path TEXT,owner TEXT);
    CREATE TABLE entries(archive INTEGER,k BLOB,sha BLOB,raw BLOB,deps BLOB,wksize INTEGER,zsize INTEGER,nseg INTEGER,inline INTEGER);
    CREATE INDEX entries_archive ON entries(archive,k);
    """)


def insert_archive(db, env, root, row):
    path=root/row['path'];kind=category(row)
    require(unchanged(path,row),'archive changed since inventory')
    with db:
        aid=db.execute('INSERT INTO archives(env,kind,path,owner) VALUES(?,?,?,?)',(env,kind,row['path'],row.get('owner'))).lastrowid
        db.executemany('INSERT INTO entries VALUES(?,?,?,?,?,?,?,?,?)',((aid,*r) for r in read_index(path,allow_duplicates=True)))
        require(unchanged(path,row),'archive changed during index read')


def recover(db, oldfolder, inventory, roots):
    previous=json.loads((oldfolder/'archive-summary.json').read_text(encoding='utf-8-sig'))
    require(previous['base_delta']=='NOT_EVALUATED_INCOMPLETE_BASE_INDEX','not an incomplete original scan')
    expected={(e,r['path']):r for e,rs in inventory.items() for r in rs}
    # Attach the original database read-only. Copy existing successful rows, not archive payloads.
    old=sqlite3.connect((oldfolder/'resources.sqlite').resolve().as_uri()+'?mode=ro',uri=True)
    try:
        prior=old.execute('SELECT id,env,kind,path,owner FROM archives').fetchall()
        failed={(r['env'],r['path']) for r in previous['errors']}
        done={(e,p) for _,e,_,p,_ in prior}
        require(len(done)==len(prior) and not done & failed and done|failed==set(expected),'original database/inventory coverage mismatch')
        require(len(prior)==sum(previous['archives'].values()),'original archive count mismatch')
        require(old.execute('SELECT count(*) FROM entries').fetchone()[0]==sum(previous['entry_counts'].values()),'original entry count mismatch')
        for _,e,kind,p,owner in prior:
            row=expected[e,p];require(kind==category(row) and owner==row.get('owner') and unchanged(roots[e]/p,row),'cached archive identity mismatch: '+p)
        with db:
            db.executemany('INSERT INTO archives VALUES(?,?,?,?,?)',prior)
            db.executemany('INSERT INTO entries VALUES(?,?,?,?,?,?,?,?,?)',old.execute('SELECT archive,k,sha,raw,deps,wksize,zsize,nseg,inline FROM entries'))
    finally:old.close()
    return done


def main():
    p=argparse.ArgumentParser(description=__doc__);p.add_argument('--work',type=Path,required=True);p.add_argument('--source-game',type=Path,required=True);p.add_argument('--target-game',type=Path,required=True);p.add_argument('--resume',action='store_true');a=p.parse_args()
    w=a.work.resolve();roots={'CP231':a.source_game.resolve(),'CP25':a.target_game.resolve()}
    require(all(w!=r and not w.is_relative_to(r) and not r.is_relative_to(w) for r in roots.values()),'workspace overlaps game')
    invdir=max((p for p in w.glob('inventory-*') if (p/'summary.json').is_file()),key=lambda p:p.stat().st_mtime_ns)
    pre=probe(w,roots);print('B1 cross-check PASS: '+json.dumps(pre),flush=True)
    inventory={}
    for env in roots:
        inv=json.loads((invdir/(env+'.private.json')).read_text(encoding='utf-8-sig'));inventory[env]=[r for r in inv['deployed'] if r['path'].casefold().endswith('.archive')]
    oldfolder=None
    if a.resume:
        oldfolder=max((x for x in w.glob('B2-index-*') if (x/'resources.sqlite').is_file() and (x/'archive-summary.json').is_file()),key=lambda x:x.stat().st_mtime_ns)
    out=Path(tempfile.mkdtemp(prefix='B2-recovery-' if a.resume else 'B2-index-',dir=w));db=sqlite3.connect(out/'resources.sqlite');schema(db);errors=[];done=set()
    if oldfolder:
        done=recover(db,oldfolder,inventory,roots);print(f'Reused {len(done)} indexed archives',flush=True)
    for env,root in roots.items():
        rows=[r for r in inventory[env] if (env,r['path']) not in done]
        for i,row in enumerate(rows,1):
            print(f'{env} {i}/{len(rows)} {row["path"]}',flush=True)
            try:insert_archive(db,env,root,row)
            except (OSError,ValueError,struct.error,sqlite3.IntegrityError) as e:errors.append({'env':env,'path':row['path'],'kind':category(row),'error':str(e)})
    scanned={e+'/'+k:n for e,k,n in db.execute('SELECT env,kind,count(*) FROM archives GROUP BY env,kind')}
    totals={e+'/'+k:n for e,k,n in db.execute('SELECT a.env,a.kind,count(*) FROM entries e JOIN archives a ON a.id=e.archive GROUP BY a.env,a.kind')}
    duplicates=[{'env':e,'path':p,'duplicate_keys':n,'extra_entries':extra,'different_signatures':different} for e,p,n,extra,different in db.execute("""
      SELECT a.env,a.path,count(*),sum(n-1),sum(different) FROM
      (SELECT archive,k,count(*) n, count(DISTINCT hex(sha)||':'||hex(raw)||':'||hex(deps)||':'||inline)>1 different FROM entries GROUP BY archive,k HAVING count(*)>1) d
      JOIN archives a ON a.id=d.archive GROUP BY a.id ORDER BY a.env,a.path
    """)]
    summary={'probe':pre,'archives':scanned,'entry_counts':totals,'errors':errors,'reused_archives':len(done),'duplicate_keys':duplicates,'base_candidate_provenance':'not verified vanilla','scope':'stored archive index signatures, not complete content or load precedence'}
    if not any(x['kind']=='base_candidate' for x in errors) and all(scanned.get(e+'/base_candidate') for e in roots):
        print('Comparing base resource indexes...',flush=True);summary['base_delta']=compare_base(db);summary['mod_archives']=mod_report(db)
    else:summary['base_delta']='NOT_EVALUATED_INCOMPLETE_BASE_INDEX'
    db.close();(out/'archive-summary.json').write_text(json.dumps(summary,indent=2),encoding='utf-8');print('SEND ME: '+str(out/'archive-summary.json'),flush=True)

if __name__=='__main__':main()
