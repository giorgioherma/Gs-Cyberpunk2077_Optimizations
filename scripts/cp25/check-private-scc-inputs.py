"""Check exact private cache identity and obtain public official SCC directly."""
import hashlib
import io
import json
from pathlib import Path, PurePosixPath
import sys
import urllib.request
import zipfile

root = Path(sys.argv[1])
expected = {
    "scc.exe": "f7bf0a5a0986aec61d360ae79a3e957b8e21c0781309193a2a056c7bde0e90bc",
    "scc_lib.dll": "114851d192ec815119bbfa2272da572bf026fea8e5c0a910a4c8ad84b877dc09",
    "final.redscripts": "b78043064ae90fb80861b0d885d1c8dbcd22070f1db71f20664d19f2d83c4aac",
}
def sha(data):
    return hashlib.sha256(data).hexdigest()

with urllib.request.urlopen("https://github.com/jac3km4/redscript/releases/download/v0.5.32/redscript-v0.5.32-windows.zip", timeout=60) as response:
    compiler = response.read()
if sha(compiler) != "882c57a80b07e453bc8a34cd8430f460aceed789581de8743638e19dcfb7936f":
    raise SystemExit("CP25_OFFICIAL_SCC_ARCHIVE_MISMATCH")
found = dict.fromkeys(expected, False)
examined = dict.fromkeys(expected, 0)
with zipfile.ZipFile(io.BytesIO(compiler)) as z:
    for name in ("scc.exe", "scc_lib.dll"):
        matches = [i for i in z.infolist() if not i.is_dir() and PurePosixPath(i.filename).name.lower() == name]
        examined[name] = len(matches)
        found[name] = len(matches) == 1 and sha(z.read(matches[0])) == expected[name]
for archive in root.rglob("*.zip"):
    with zipfile.ZipFile(archive) as z:
        for i in z.infolist():
            if i.is_dir() or PurePosixPath(i.filename.replace("\\", "/")).name.lower() != "final.redscripts":
                continue
            examined["final.redscripts"] += 1
            if sha(z.read(i)) == expected["final.redscripts"]:
                found["final.redscripts"] = True
print(json.dumps({"exactCp25Inputs": found, "candidateCounts": examined, "actualSccExecuted": False}))
if not all(found.values()):
    raise SystemExit("CP25_PRIVATE_FIXTURE_MISSING_OR_SCC_MISMATCH")
