import importlib.util
from pathlib import Path
import unittest

path=Path(__file__).resolve().parents[2]/"scripts/cp25/audit-mod-release-candidates.py"
spec=importlib.util.spec_from_file_location("release_audit",path)
audit=importlib.util.module_from_spec(spec);spec.loader.exec_module(audit)

class AuditTests(unittest.TestCase):
    def test_inventory_all_existing_stages(self):
        rows=audit.inventory()
        self.assertEqual(len([r for r in rows if r["domain"]=="CET"]),111)
        self.assertEqual([r["order"] for r in rows if r["domain"]=="REDscript"],list(range(11,55)))
        self.assertEqual(len(rows),155)
    def test_name_is_only_candidate(self):
        payload={"data":{"mods":[{"game":{"domain_name":"cyberpunk2077"},"name":"Dark Future","game_scoped_id":"1","version":"2.5","updated_at":"2026-12-01"},
                                 {"game":{"domain_name":"cyberpunk2077"},"name":"Dark Future Addon","game_scoped_id":"2"},
                                 {"game":{"domain_name":"skyrim"},"name":"Dark Future","game_scoped_id":"3"},
                                 {"game":{"domain_name":"cyberpunk2077"},"name":"Dark Future","game_scoped_id":"bad"}]}}
        rows=audit.candidates("dark_future",payload)
        self.assertEqual(len(rows),2)
        self.assertTrue(rows[0]["exactNameCandidate"])
        self.assertFalse(rows[1]["exactNameCandidate"])
        self.assertNotIn("compatible",rows[0])
        self.assertNotIn("identityConfirmed",rows[0])
    def test_detail_identity_and_port_not_inferred(self):
        c={"modId":"123","url":"https://www.nexusmods.com/cyberpunk2077/mods/123"}
        m={"game_scoped_id":"123","name":"Example","version":"2.5","description":"Does not support patch 2.5.","main_file_version":{"game_scoped_id":"777"}}
        f={"game_scoped_id":"777","manifest_url":"https://example.test/manifest","version":"2.5"}
        evidence=audit.detail_evidence(c,m,f)
        self.assertTrue(evidence["game25MentionInDescription"])
        self.assertFalse(evidence["portVerified"])
        self.assertFalse(evidence["identityConfirmed"])
        self.assertTrue(evidence["mainFile"]["publicManifestAvailable"])
        with self.assertRaises(ValueError):audit.detail_evidence(c,m,{"game_scoped_id":"778"})
        with self.assertRaises(ValueError):audit.detail_evidence(c,{"game_scoped_id":"124"})
    def test_normalization(self):
        self.assertEqual(audit.query_name("custom_quickslots"),"custom quickslots")
        self.assertEqual(audit.query_name("CyberTrials"),"Cyber Trials")
if __name__=="__main__":unittest.main()
