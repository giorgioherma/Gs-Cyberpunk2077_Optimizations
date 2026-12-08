import os, tempfile, unittest
from pathlib import Path
from inventory import scan,validate

class Contract(unittest.TestCase):
    def test_inventory(self):
        with tempfile.TemporaryDirectory() as td:
            base=Path(td); game=base/'game'; stage=base/'stage'; work=base/'work'
            for p in (game,stage,work): p.mkdir()
            def file(root,rel,b):
                p=root/rel;p.parent.mkdir(parents=True,exist_ok=True);p.write_bytes(b);return p
            a=file(stage,'A/r6/scripts/x.reds',b'one');file(stage,'B/r6/scripts/x.reds',b'two')
            dest=game/'r6/scripts/x.reds';dest.parent.mkdir(parents=True);os.link(a,dest)
            file(stage,'B/r6/scripts/y.reds',b'copy');file(game,'r6/scripts/y.reds',b'copy')
            file(stage,'C/r6/scripts/z.reds',b'old');file(game,'r6/scripts/z.reds',b'custom')
            file(game,'archive/pc/mod/a.archive',b'unknown')
            file(stage,'D/bin/x64/plugins/a.dll',b'not deployed')
            file(stage,'A/archive/pc/mod/x.archive',b'asset')
            dest2=game/'archive/pc/mod/x.archive';os.link(stage/'A/archive/pc/mod/x.archive',dest2)
            amb=file(stage,'E/ambiguous.dat',b'a');(stage/'F').mkdir();os.link(amb,stage/'F/ambiguous.dat');os.link(amb,game/'ambiguous.dat')
            file(game,'vortex.deployment.json',b'{"deploymentMethod":"hardlink","files":[{"relPath":"x","source":"A"}]}')
            before={p:p.read_bytes() for root in (game,stage) for p in root.rglob('*') if p.is_file()}
            r=scan(game,stage); rows={x['path']:x for x in r['deployed']}
            self.assertEqual(rows['r6/scripts/x.reds']['owner'],'A')
            self.assertEqual(rows['r6/scripts/x.reds']['path_candidates'],['A','B'])
            self.assertEqual(rows['r6/scripts/y.reds']['state'],'BYTE_MATCH_UNVERIFIED')
            self.assertEqual(rows['r6/scripts/z.reds']['state'],'PATH_MATCH_DIFFERENT')
            self.assertEqual(rows['archive/pc/mod/a.archive']['state'],'UNATTRIBUTED')
            self.assertEqual(rows['ambiguous.dat']['state'],'AMBIGUOUS_HARDLINK')
            self.assertEqual(r['active'],{'A':2});self.assertEqual(r['summary']['manifest_shapes'][0]['count'],1)
            self.assertEqual(r,scan(game,stage))
            self.assertEqual(before,{p:p.read_bytes() for p in before})
            with self.assertRaises(ValueError):validate([game,game/'r6'])
            self.assertEqual(validate([game,stage,work]),[game,stage,work])
    @unittest.skipIf(os.name=='nt','symlink creation may require privilege')
    def test_symlink(self):
        with tempfile.TemporaryDirectory() as td:
            b=Path(td);g=b/'game';s=b/'stage';g.mkdir();s.mkdir();(s/'mod').mkdir();(s/'mod'/'x').write_bytes(b'x');(g/'x').symlink_to(s/'mod'/'x')
            r=scan(g,s);self.assertEqual(r['summary']['game_files'],0);self.assertEqual(r['summary']['game_scan_issues'],1)
            with self.assertRaises(ValueError):validate([g/'x'])
if __name__=='__main__':unittest.main()
