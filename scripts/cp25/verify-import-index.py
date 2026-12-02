"""Reject any staged change outside the import, and verify exact staged bytes/modes."""
import json
import subprocess
from pathlib import Path
import hashlib

root = Path(__file__).resolve().parents[2]
def git(*args):
    return subprocess.check_output(["git", *args], cwd=root)
ledger = "integrations/cp25/ImportedSourceLedger.json"
data = json.loads((root / ledger).read_text())
expected = {f["path"]: f for record in data["imports"] for f in record["files"]}
staged = set(git("diff", "--cached", "--name-only", "-z").decode().strip("\0").split("\0"))
assert staged == set(expected) | {ledger}, "Unexpected or missing staged source"
for path, item in expected.items():
    raw = git("show", ":" + path)
    assert hashlib.sha256(raw).hexdigest() == item["sha256"], path
    assert git("ls-files", "-s", "--", path).decode().split()[0] == item["mode"], path
print("PASS: exact source blobs, modes and staged path ownership", len(expected))
