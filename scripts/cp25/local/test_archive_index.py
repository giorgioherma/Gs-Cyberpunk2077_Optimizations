import json, sqlite3, struct, tempfile, unittest, zipfile
from pathlib import Path
from archive_index import read_index, probe, compare_base, mod_report, HEADER, INDEX, ENTRY, SEG, MAGIC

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
if __name__=='__main__':unittest.main()
