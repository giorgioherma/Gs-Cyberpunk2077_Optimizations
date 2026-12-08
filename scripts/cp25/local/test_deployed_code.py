import json
from pathlib import Path
import struct
import tempfile
from types import SimpleNamespace
import unittest
from deployed_code import collect_sources, declarations, find_rtti, native_file, ref_id, scan_native, scan_owner, snapshot


def row(root, rel, raw, owner='owner'):
    p = root/rel
    p.parent.mkdir(parents=True, exist_ok=True)
    p.write_bytes(raw)
    s = p.stat()
    return {'path':rel, 'owner':owner,'state':'HARDLINK_IDENTITY' if owner else 'UNATTRIBUTED','identity':[s.st_dev,s.st_ino],'bytes':s.st_size,'mtime_ns':s.st_mtime_ns}


class Contract(unittest.TestCase):
    def test_native_identity_and_drift(self):
        with tempfile.TemporaryDirectory() as d:
            a,b=Path(d)/'a',Path(d)/'b';a.mkdir();b.mkdir()
            h=bytearray(90);h[:2]=b'MZ';struct.pack_into('<I',h,60,64);h[64:68]=b'PE\0\0';struct.pack_into('<HHIIIHHH',h,68,0x8664,1,123,0,0,2,0x2000,0x20b)
            ar=[row(a,'x/a.dll',h),row(a,'x/b.asi',h+b'a'),row(a,'x/c.dll',h+b'b'),row(a,'x/drift.dll',h)]
            br=[row(b,'x/a.dll',h),row(b,'x/b.asi',h+b'b'),row(b,'x/new.dll',h+b'a')]
            (a/'x/drift.dll').write_bytes(b'drift')
            before=(a/'x/a.dll').read_bytes()
            r=scan_native({'CP231':a,'CP25':b},{'CP231':ar,'CP25':br})
            self.assertEqual(r['owned_source_same_path_counts'],{'EXACT_BYTES':1,'DIFFERENT_BYTES':1,'NOT_IN_TARGET_INVENTORY':1})
            self.assertEqual(r['files']['CP231'][1]['target_same_sha256_paths'],['x/new.dll'])
            self.assertEqual(r['files']['CP231'][0]['pe']['machine'],'0x8664')
            self.assertEqual(len(r['errors']),1);self.assertEqual(before,(a/'x/a.dll').read_bytes())
    def test_owner_context_and_file_attribution(self):
        with tempfile.TemporaryDirectory() as d:
            root=Path(d);ref=('hook','Example','Missing');ref2=('type','NewType','')
            rows=[row(root,'bin/x64/plugins/cyber_engine_tweaks/mods/m/a.lua',b'one'),row(root,'bin/x64/plugins/cyber_engine_tweaks/mods/m/b.lua',b'two'),row(root,'x/binary.lua',b'\x1b123'),row(root,'r6/scripts/example.reds',b'class NewType {}'),row(root,'other/unused.lua',b'ignored',None)]
            lua,err=collect_sources(root,rows,'.lua');red,_=collect_sources(root,rows,'.reds');self.assertEqual(len(lua['owner']),3);self.assertFalse(err)
            class Decl:
                def __init__(self):self.src=[]
                def add(self,s):self.src.append(s)
            def scan(files,declarations,red_files):
                self.assertEqual(len(files),3);self.assertFalse(declarations);self.assertEqual(len(red_files),1)
                return {'state':'RTTI_MIGRATION_REVIEW','findings':[{'referenceId':ref_id(ref),'state':'OLD_ONLY'},{'referenceId':ref_id(ref2),'state':'NOT_FOUND_IN_EITHER'}]}
            e=SimpleNamespace(Declarations=Decl,references=lambda s:({ref} if s=='one' else {ref2},0),typed_references=lambda s,p:set(),declared_reference=lambda r,ds:any('NewType' in t for d in ds for t in d.src))
            sd,_=declarations(e,red);td=Decl()
            r=scan_owner(e,SimpleNamespace(scan=scan),lua['owner'],red['owner'],sd,td)
            self.assertEqual(r['findings'][0]['files'],[rows[0]['path']]);self.assertEqual(r['findings'][1]['files'],[rows[1]['path']]);self.assertTrue(r['findings'][1]['source_declaration_candidate']);self.assertFalse(r['findings'][1]['target_declaration_candidate']);self.assertEqual(r['files'][2]['read_state'],'BYTECODE');self.assertEqual(r['verdict'],'NOT_ESTABLISHED')
    def test_dump_discovery(self):
        with tempfile.TemporaryDirectory() as d:
            work=Path(d);research=work/'research';folder=research/'RTTI RESULTS';folder.mkdir(parents=True)
            e=SimpleNamespace(DUMPS={'231':('old.zip',''),'25':('new.zip','')},DIFF='diff.zip')
            self.assertIsNone(find_rtti(e,work,None));
            for n in ('old.zip','new.zip','diff.zip'):(folder/n).touch()
            self.assertEqual(find_rtti(e,work,None),research);self.assertEqual(find_rtti(e,work,folder),research)

if __name__=='__main__':unittest.main()
