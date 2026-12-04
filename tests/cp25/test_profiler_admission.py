"""Actual producer-tree identity and pinned artifact admission regressions."""
import hashlib
import importlib.util
import io
import json
from pathlib import Path
import subprocess
import tempfile
import unittest
from unittest.mock import patch
import zipfile

ROOT = Path(__file__).resolve().parents[2]
spec = importlib.util.spec_from_file_location("stage_profiler_inputs", ROOT / "scripts/cp25/stage-profiler-inputs.py")
stage = importlib.util.module_from_spec(spec)
spec.loader.exec_module(stage)


class SourceIdentity(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.addCleanup(self.temp.cleanup)
        self.root = Path(self.temp.name)
        self.git("init", "-q")
        self.git("config", "user.email", "test@example.invalid")
        self.git("config", "user.name", "CI fixture")
        self.path = self.root / "components/grsp/src/lib.rs"
        self.path.parent.mkdir(parents=True)
        self.path.write_text("original")
        self.git("add", ".")
        self.git("commit", "-qm", "producer")
        self.source = self.git("rev-parse", "HEAD")

    def git(self, *args):
        return subprocess.check_output(["git", *args], cwd=self.root, text=True).strip()

    def verify(self):
        return stage.verify_generating_source(self.source, stage.NATIVE_INPUTS["GrspNative"], self.root, False)

    def test_exact_source_allows_unrelated_manager_changes(self):
        (self.root / "manager.txt").write_text("manager edit")
        self.git("add", ".")
        self.git("commit", "-qm", "manager change")
        self.assertEqual(self.verify(), 1)

    def test_dirty_and_committed_native_changes_refused(self):
        self.path.write_text("modified")
        with self.assertRaisesRegex(RuntimeError, "dirty"):
            self.verify()
        self.git("add", ".")
        self.git("commit", "-qm", "native change")
        with self.assertRaisesRegex(RuntimeError, "differs"):
            self.verify()

    def test_added_native_input_refused(self):
        (self.path.parent / "new.rs").write_text("new")
        with self.assertRaisesRegex(RuntimeError, "dirty"):
            self.verify()
        self.git("add", ".")
        self.git("commit", "-qm", "new input")
        with self.assertRaisesRegex(RuntimeError, "differs"):
            self.verify()


class ArtifactIdentity(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.addCleanup(self.temp.cleanup)
        self.work = Path(self.temp.name)
        self.prefix = "GrspNative"
        self.source = "a" * 40
        self.branch = stage.CENTRAL_BRANCH
        self.workflow = ".github/workflows/cp25-grsp-native.yml"
        self.filename = "G-REDscript-Profiler.dll"
        self.producer = "GRSP_CP25_EXPERIMENTAL_NATIVE"
        self.data = b"MZ" + b"\0" * 2048
        self.digest = hashlib.sha256(self.data).hexdigest()
        self.proof = dict(schema=1, producer=self.producer, targetGame="2.5",
                          sourceCommit=self.source, sourcePath="components/grsp", dllSha256=self.digest)
        self.meta = dict(id=17, expired=False, name="artifact", workflow_run=dict(
            id=42, head_sha=self.source, head_branch=self.branch))
        self.run = dict(conclusion="success", status="completed", head_sha=self.source,
                        head_branch=self.branch, path=self.workflow)

    def verify(self):
        archive = io.BytesIO()
        with zipfile.ZipFile(archive, "w") as z:
            z.writestr(self.filename, self.data)
            z.writestr("provenance.json", json.dumps(self.proof))
            z.writestr("SHA256.txt", self.digest + "  " + self.filename)
        raw = archive.getvalue()
        digest = hashlib.sha256(raw).hexdigest()
        pins = dict(GrspNativeArtifact=17, GrspNativeRun=42, GrspNativeArtifactName="artifact",
                    GrspNativeArchiveSha256=digest)
        self.meta["digest"] = "sha256:" + digest
        def download(*args, stdout, check):
            stdout.write(raw)
        with patch.object(stage, "gh", side_effect=[self.meta, self.run]), patch.object(stage.subprocess, "run", side_effect=download):
            return stage.artifact(pins, self.prefix, stage.CENTRAL_REPO, self.source, self.branch,
                                  self.workflow, self.filename, self.producer, self.work)

    def test_matching_archive_and_owner_accepted(self):
        data, _, meta = self.verify()
        self.assertEqual(data, self.data)
        self.assertEqual(meta["dllSha256"], self.digest)
        self.assertEqual(meta["sourcePath"], "components/grsp")

    def test_wrong_owner_refused(self):
        self.proof["sourcePath"] = "components/cet"
        with self.assertRaisesRegex(RuntimeError, "component source path mismatch"):
            self.verify()

    def test_wrong_producer_workflow_refused(self):
        self.run["path"] = ".github/workflows/build-windows.yml"
        with self.assertRaisesRegex(RuntimeError, "producer run mismatch"):
            self.verify()

    def test_wrong_dll_provenance_refused(self):
        self.proof["dllSha256"] = "0" * 64
        with self.assertRaisesRegex(RuntimeError, "DLL provenance"):
            self.verify()


if __name__ == "__main__":
    unittest.main()
