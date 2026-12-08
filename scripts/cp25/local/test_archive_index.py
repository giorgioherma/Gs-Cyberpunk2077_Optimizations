import json, sqlite3, struct, tempfile, unittest, zipfile
import hashlib
from pathlib import Path
from archive_index import read_index, probe, compare_base, mod_report, HEADER, INDEX, ENTRY, SEG, MAGIC, schema, recover, insert_archive

class Contract(unittest.TestCase):
    def test_index_and_probe(self):
        with tempfile.TemporaryDirectory() as td:
            w=Path(td);a=w/'old';b=w/'new';a.mkdir();b.mkdir();k=2**64-3
            def fixture(path, bad=False):
                entries=ENTRY.pack(k,0,1,0,3 if bad else 2,0,1,b'x'*20)
                segments=SEG.pack(172,2,4)+SEG.pack(174,2,8)
                idx=INDEX.pack(8,0,0,1,2,1)+entries+segments+struct.pack('<Q',99)
                h=HEADER.pack(MAGIC,12,176,len(idx),0,0,176+len(idx))
                path.write_bytes(h+bytes(176-len(h))+idx)
            paths=[a/'base.archive',b/'base.archive',a/'mod.archive']
            for path in paths:fixture(path)
            before=[p.read_bytes() for p in paths]
            with zipfile.ZipFile(w/'B1-Probe-test.zip','w') as z:
                for name,p in zip(('CP231','CP25','MOD'),paths):
                    z.writestr(name+'.json',json.dumps({'ArchiveAbsolutePath':str(p),'Files':{str(k):{'Key':k,'Size':6,'ZSize':4}}}))
            p=probe(w,{'CP231':a,'CP25':b});self.assertEqual(p['CP231']['entries'],1);self.assertEqual(p['MOD']['dependencies'],1)
            self.assertEqual(list(read_index(paths[0]))[0][2],struct.pack('<II',4,8));self.assertEqual(before,[p.read_bytes() for p in paths])
            fixture(paths[0],True)
            with self.assertRaises(ValueError):list(read_index(paths[0]))
    def test_comparison(self):
        db=sqlite3.connect(':memory:');db.executescript('CREATE TABLE archives(id INTEGER PRIMARY KEY,env,kind,path,owner); CREATE TABLE entries(archive,k,sha,raw,deps,wksize,zsize,nseg,inline,PRIMARY KEY(archive,k)) WITHOUT ROWID;')
        db.executemany('INSERT INTO archives VALUES(?,?,?,?,?)',[(1,'CP231','base_candidate','a',None),(2,'CP25','base_candidate','b',None),(3,'CP231','mod_candidate','m','owner'),(4,'CP25','base_candidate','c',None)])
        def k(i):return struct.pack('<Q',i)
        def put(a,i,s=b'x'*20,deps=b''):db.execute('INSERT INTO entries VALUES(?,?,?,?,?,?,?,?,?)',(a,k(i),s,b'size',deps,1,1,1,0))
        for i in [1,2,3,5,6]:put(1,i,bytes(20) if i==6 else b'x'*20)
        for i in [1,2,4,5,6]:put(2,i,b'y'*20 if i==2 else bytes(20) if i==6 else b'x'*20)
        put(4,5,b'z'*20)
        for i in [1,2,3,7]:put(3,i,deps=k(3)+k(8))
        self.assertEqual(compare_base(db),{'INDEX_SIGNATURE_EQUAL':1,'INDEX_SIGNATURE_DIFFERENT':1,'REMOVED':1,'ADDED':1,'MULTIPLE_INDEX_SIGNATURES':1,'ZERO_SHA1':1})
        m=mod_report(db)[0];self.assertEqual(m['resources'],{'INDEX_SIGNATURE_EQUAL':1,'INDEX_SIGNATURE_DIFFERENT':1,'REMOVED':1,'ABSENT_FROM_BOTH_BASE_INDEXES':1});self.assertEqual(m['explicit_dependencies'],{'REMOVED':1,'ABSENT_FROM_BOTH_BASE_INDEXES':1})
    def test_recover_preserves_variants_and_cache(self):
        with tempfile.TemporaryDirectory() as td:
            w=Path(td);a=w/'old';b=w/'new';a.mkdir();b.mkdir();old=w/'prior';old.mkdir()
            def fixture(path, hashes):
                entries=b''.join(ENTRY.pack(8,0,0,i,i+1,0,0,h) for i,h in enumerate(hashes))
                segments=b''.join(SEG.pack(172+i,1,1) for i in range(len(hashes)))
                idx=INDEX.pack(8,0,0,len(hashes),len(hashes),0)+entries+segments
                h=HEADER.pack(MAGIC,12,180,len(idx),0,0,180+len(idx));path.parent.mkdir(parents=True,exist_ok=True);path.write_bytes(h+bytes(180-len(h))+idx)
                st=path.stat();return {'path':'archive/pc/content/'+path.name,'owner':None,'state':'UNATTRIBUTED','bytes':st.st_size,'mtime_ns':st.st_mtime_ns,'identity':[st.st_dev,st.st_ino]}
            r1=fixture(a/'archive/pc/content/a.archive',[b'x'*20]);r2=fixture(b/'archive/pc/content/a.archive',[b'x'*20,b'y'*20]);roots={'CP231':a,'CP25':b};inv={'CP231':[r1],'CP25':[r2]}
            previous=sqlite3.connect(old/'resources.sqlite');schema(previous);insert_archive(previous,'CP231',a,r1);previous.close()
            (old/'archive-summary.json').write_text(json.dumps({'base_delta':'NOT_EVALUATED_INCOMPLETE_BASE_INDEX','archives':{'CP231/base_candidate':1},'entry_counts':{'CP231/base_candidate':1},'errors':[{'env':'CP25','path':r2['path']}]}))
            before=(old/'resources.sqlite').read_bytes(); db=sqlite3.connect(':memory:');schema(db)
            self.assertEqual(recover(db,old,inv,roots),{('CP231',r1['path'])})
            insert_archive(db,'CP25',b,r2);self.assertEqual(db.execute('SELECT count(*) FROM entries').fetchone()[0],3)
            self.assertEqual(compare_base(db),{'MULTIPLE_INDEX_SIGNATURES':1});self.assertEqual(before,(old/'resources.sqlite').read_bytes())
            with self.assertRaisesRegex(ValueError,'duplicate key'):list(read_index(b/r2['path']))
            self.assertEqual(len(list(read_index(b/r2['path'],allow_duplicates=True))),2)
if __name__=='__main__':unittest.main()
