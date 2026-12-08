import json, os, sys, tempfile, unittest
from pathlib import Path
from unittest.mock import patch
from nexus_metadata import assess, clean, write_atomic, main, Stop, Client

class Contract(unittest.TestCase):
    def test_exact_release_links(self):
        def f(i,c='MAIN',name='mod 2.5'):
            return {'file_id':i,'category_name':c,'name':name}
        fs=[f(1,'OLD_VERSION'),f(2,'OLD_VERSION'),f(3,'MAIN','Supports patch 2.5'),f(4,'OPTIONAL')]
        d=clean({'files':fs,'file_updates':[{'old_file_id':1,'new_file_id':2},{'old_file_id':2,'new_file_id':3}]})
        self.assertEqual(assess(d,1)['available_linked_ids'],[3])
        self.assertEqual(assess(d,1)['linked_patch_mention_ids'],[3])
        self.assertFalse(assess(d,1)['installed_patch_mention'])
        self.assertEqual(assess(d,4)['state'],'NO_LINKED_REPLACEMENT_FOUND')
        self.assertEqual(assess(d,9)['state'],'INSTALLED_FILE_NOT_LISTED')
        d['updates'].append([2,4]);self.assertEqual(assess(d,1)['state'],'MULTIPLE_LINKED_REPLACEMENTS')
        d['updates'].append([2,1]);self.assertEqual(assess(d,1)['state'],'LINKED_CHAIN_REVIEW')
        with self.assertRaises(ValueError):clean({'files':[f(1),f(1)],'file_updates':[]})
    def test_output_safety(self):
        with tempfile.TemporaryDirectory() as td:
            b=Path(td);x=b/'x';x.write_text('original');y=b/'y';os.link(x,y)
            with self.assertRaises(ValueError):write_atomic(y,{'bad':1})
            self.assertEqual(x.read_text(),'original')
    def test_cache_resume_resource_error_and_quota(self):
        with tempfile.TemporaryDirectory() as td:
            w=Path(td);folder=w/'reconcile-1';folder.mkdir();source=folder/'identity-summary.json'
            def row(i,m,f,kind,meta='BACKUP_CANDIDATE'):
                return {'owner_id':str(i),'hardlink_files':1,'metadata_state':meta,'file_kinds':{kind:1},'nexus_candidates':[{'mod_id':m,'file_id':f}] if m else []}
            rows=[row(1,1,1,'.dll'),row(2,1,2,'.reds'),row(3,2,1,'.archive'),row(4,3,1,'.archive'),row(5,None,None,'.archive','LOCAL_METADATA_CANDIDATE')]
            source.write_text(json.dumps({'environments':{'CP231':{'summary':{'unmatched_hardlink_files':0,'states':{'MANIFEST_AND_HARDLINK':5},'manifest_entries':5},'owners':rows}}}))
            original=source.read_bytes(); requests=[];data={'files':[{'file_id':1,'category_name':'MAIN'},{'file_id':2,'category_name':'OPTIONAL'}],'file_updates':[]}
            class Fake:
                def __init__(self,*args):self.calls=0;self.remaining=1
                def request(self,route):
                    requests.append(route);self.calls+=1
                    if route=='/users/validate.json':return 'OK',{'secret':'never export'}
                    mid=int(route.split('/')[-2]);return ('OK',data) if mid==1 else ('HTTP_403',None) if mid==2 else (_ for _ in ()).throw(Stop('RATE_LIMIT'))
            def run():
                with patch('nexus_metadata.Client',Fake),patch.dict(os.environ,{'NEXUS_API_KEY':'fake-secret'}),patch.object(sys,'argv',['test','--work',str(w)]):main()
            run();s=json.loads(next(w.glob('nexus-*/nexus-summary.json')).read_text());self.assertEqual(s['mod_metadata_status'],{'OK':1,'HTTP_403':1,'NOT_QUERIED':1});self.assertEqual(s['owner_packages'],4);self.assertEqual(s['stop_reason'],'RATE_LIMIT');self.assertEqual(len(list((w/'nexus-cache').glob('*.json'))),2)
            self.assertEqual(requests[1:],[f'/games/cyberpunk2077/mods/{i}/files.json' for i in (1,2,3)])
            requests.clear();run();self.assertEqual(requests,['/users/validate.json','/games/cyberpunk2077/mods/3/files.json']);self.assertEqual(source.read_bytes(),original)
            self.assertNotIn('fake-secret',''.join(p.read_text() for p in (w/'nexus-cache').glob('*.json')))
            self.assertNotIn('never export',''.join(p.read_text() for p in w.glob('nexus-*/nexus-summary.json')))
    def test_quota(self):
        c=Client('fake',10);c.quota({'X-RL-Hourly-Remaining':'0','X-RL-Daily-Remaining':'123'});self.assertEqual(c.remaining,0)
        with self.assertRaises(Stop):c.request('/users/validate.json')

if __name__=='__main__':unittest.main()
