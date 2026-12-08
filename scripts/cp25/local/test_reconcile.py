import json, os, tempfile, unittest
from pathlib import Path
from inventory import scan
from reconcile import reconcile, backups, identity_rows, relative

class Contract(unittest.TestCase):
    def test_manifest_and_metadata(self):
        with tempfile.TemporaryDirectory() as td:
            base=Path(td); g=base/'game'; s=base/'stage'; v=base/'vortex'
            for p in (g,s,v):p.mkdir()
            owner='One-123'; sp=s/owner/'r6/scripts/a.reds';sp.parent.mkdir(parents=True);sp.write_bytes(b'code')
            other=s/'Two'/'r6/scripts/a.reds';other.parent.mkdir(parents=True);other.write_bytes(b'other')
            gp=g/'r6/scripts/a.reds';gp.parent.mkdir(parents=True);os.link(sp,gp)
            manifest=g/'vortex.deployment.json';obj={'deploymentMethod':'hardlink_activator','stagingPath':str(s),'targetPath':str(g),'files':[{'source':owner,'relPath':'r6\\scripts\\a.reds','target':'','time':0}]};manifest.write_text(json.dumps(obj))
            b=v/'temp/state_backups_full/hourly.json';b.parent.mkdir(parents=True);b.write_text(json.dumps({'persistent':{'mods':{'cyberpunk2077':{'different-vortex-id':{'installationPath':owner,'attributes':{'source':'nexus','modId':123,'fileId':456,'version':'1.0','secret':'never export'}},'local':{'installationPath':'Two','attributes':{}}}}},'account':{'apiKey':'never export'}}))
            before={p:p.read_bytes() for root in (g,s,v) for p in root.rglob('*') if p.is_file()}
            inv=json.loads(json.dumps(scan(g,s)));rec=reconcile(inv,g,s);self.assertEqual(rec['summary']['states'],{'MANIFEST_AND_HARDLINK':1});self.assertEqual(rec['summary']['unmatched_hardlink_files'],0)
            meta,info=backups(v);rows,private=identity_rows(inv,rec,meta,'CP231');self.assertEqual(rows[0]['nexus_candidates'],[{'mod_id':123,'file_id':456,'version':'1.0'}]);self.assertEqual(rows[1]['metadata_state'],'LOCAL_METADATA_CANDIDATE');self.assertEqual(rows[1]['nexus_candidates'],[]);self.assertEqual(rows[0]['file_kinds'],{'.reds':1});self.assertEqual(rows[0]['deployed_bytes'],4);self.assertEqual(rows[0]['upstream_content_equivalence'],'NOT_EVALUATED');self.assertNotIn(owner,json.dumps(rows));self.assertNotIn('never export',json.dumps(rows));self.assertEqual(before,{p:p.read_bytes() for p in before})
            # stale deployment and duplicate target are not admitted
            obj['files'].append(obj['files'][0]);manifest.write_text(json.dumps(obj))
            with self.assertRaises(ValueError):reconcile(inv,g,s)
            rec=reconcile(json.loads(json.dumps(scan(g,s))),g,s);self.assertEqual(rec['summary']['states'],{'DUPLICATE_MANIFEST_TARGET':2});self.assertEqual(rec['summary']['unmatched_hardlink_files'],1)
            obj['files']=[{'source':'Two','relPath':'r6/scripts/a.reds'}];manifest.write_text(json.dumps(obj));rec=reconcile(json.loads(json.dumps(scan(g,s))),g,s);self.assertEqual(rec['summary']['states'],{'OWNER_OR_IDENTITY_MISMATCH':1})
    def test_paths(self):
        for p in ('../foo','C:/x','/x','\\\\host\\share','a:stream',''):
            with self.assertRaises(ValueError):relative(p)
if __name__=='__main__':unittest.main()
