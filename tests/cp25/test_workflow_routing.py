"""Regression of the actual selector, including multi-commit push diffs."""
import importlib.util
from pathlib import Path
import subprocess
import tempfile
import unittest

ROOT = Path(__file__).resolve().parents[2]
spec = importlib.util.spec_from_file_location("cp25_route", ROOT / "scripts/cp25/ci/route_checkpoints.py")
route = importlib.util.module_from_spec(spec)
spec.loader.exec_module(route)

class Routing(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.addCleanup(self.temp.cleanup)
        self.root = Path(self.temp.name)
        for name in route.ROUTES:
            self.write(name, "existing historical request\n")

    def write(self, name, value):
        path = self.root / (route.CHECKPOINTS + name + ".txt")
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(value, encoding="utf-8")
        return str(path.relative_to(self.root)).replace("\\", "/")

    def test_each_checkpoint_is_independent(self):
        for name, expected in route.ROUTES.items():
            with self.subTest(name=name):
                self.assertEqual(route.select({route.CHECKPOINTS + name + ".txt"}, self.root), set(expected))
        self.assertEqual(route.select({"docs/LATEST-WORK.md"}, self.root), set())

    def test_modes_and_combined_requests(self):
        for name, modes in route.MODES.items():
            for mode, expected in modes.items():
                with self.subTest(name=name, mode=mode):
                    path = self.write(name, mode + "\nunique ID\n")
                    self.assertEqual(route.select({path}, self.root), set(expected))
        core = self.write("cp25-engine-core", "core\nrequest 1\n")
        grsp = self.write("cp25-grsp", "test\nrequest 2\n")
        self.assertEqual(route.select({core, grsp}, self.root), {"core", "grsp"})

    def test_deleted_and_invalid_mode_requests_fail(self):
        path = self.write("cp25-engine-core", "core\n")
        with self.assertRaises(ValueError):
            route.select({path}, self.root)
        (self.root / path).unlink()
        with self.assertRaises(ValueError):
            route.select({path}, self.root)

    def test_actual_workflow_entry_points(self):
        expected = {
            "native": {"cp25-cet-native", "cp25-grsp", "cp25-engine-core", "cp25-engine-sdk"},
            "optimization": {"cp25", "cp25-redruntime", "cp25-scc-fixture", "cp25-legacy-corpus",
                             "cp25-mod-compatibility", "cp25-semantic-release"},
            "integration": {"cp25-profiler-inputs"},
        }
        workflows = ROOT / ".github/workflows"
        self.assertEqual({p.name for p in workflows.glob("cp25-*.yml")},
                         {f"cp25-{name}.yml" for name in expected})
        for name, checkpoints in expected.items():
            text = (workflows / f"cp25-{name}.yml").read_text(encoding="utf-8")
            trigger = text.split("\npermissions:", 1)[0]
            paths = {line.strip().split("'")[1] for line in trigger.splitlines()
                     if line.strip().startswith("- '.ci/checkpoints/")}
            self.assertEqual(paths, {route.CHECKPOINTS + p + ".txt" for p in checkpoints})
            self.assertIn("branches: [ 'dev/cp25-compatibility' ]", trigger)
            self.assertNotIn("workflow_dispatch:", trigger)
            for checkpoint in checkpoints:
                outputs = set(route.ROUTES[checkpoint])
                for routes in route.MODES.get(checkpoint, {}).values():
                    outputs.update(routes)
                for output in outputs:
                    self.assertIn(f"needs.route.outputs.{output} == 'true'", text)
            self.assertNotIn("contents: write", text)

    def test_actual_git_push_range_not_last_commit(self):
        def git(*args):
            return subprocess.check_output(["git", *args], cwd=self.root, text=True).strip()
        git("init", "-q")
        git("config", "user.email", "ci@example.invalid")
        git("config", "user.name", "CI fixture")
        git("add", ".")
        git("commit", "-qm", "base")
        before = git("rev-parse", "HEAD")
        p = self.write("cp25-grsp", "test\nrequest 1\n")
        git("add", p)
        git("commit", "-qm", "request")
        (self.root / "unrelated.txt").write_text("unrelated")
        git("add", "unrelated.txt")
        git("commit", "-qm", "ordinary source change")
        after = git("rev-parse", "HEAD")
        changed = route.changed_files(before, after, self.root)
        self.assertEqual(changed, {p})
        self.assertEqual(route.select(changed, self.root), {"grsp"})
        # CI starts from a depth-one checkout: verify the exact-before fetch.
        with tempfile.TemporaryDirectory() as clone:
            subprocess.run(["git", "clone", "-q", "--depth=1", "--no-tags", self.root.as_uri(), clone], check=True)
            self.assertEqual(route.changed_files(before, after, Path(clone)), {p})

if __name__ == "__main__":
    unittest.main()
