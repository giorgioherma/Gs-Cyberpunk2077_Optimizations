"""Read-only private fixture identity check. Never expose source or binary content."""
import hashlib
import json
from pathlib import Path, PurePosixPath
import sys
import zipfile

root = Path(sys.argv[1])
expected = {
    "scc.exe": "f7bf0a5a0986aec61d360ae79a3e957b8e21c0781309193a2a056c7bde0e90bc",
    "scc_lib.dll": "114851d192ec815119bbfa2272da572bf026fea8e5c0a910a4c8ad84b877dc09",
    "final.redscripts": "b78043064ae90fb80861b0d885d1c8dbcd22070f1db71f20664d19f2d83c4aac",
}
found = dict.fromkeys(expected, False)
examined = dict.fromkeys(expected, 0)
for archive in root.rglob("*.zip"):
    with zipfile.ZipFile(archive) as z:
        for i in z.infolist():
            name = PurePosixPath(i.filename.replace("\\", "/")).name.lower()
            if name not in expected or i.is_dir():
                continue
            examined[name] += 1
            if hashlib.sha256(z.read(i)).hexdigest() == expected[name]:
                found[name] = True
print(json.dumps({"exactCp25Inputs": found, "candidateCounts": examined, "actualSccExecuted": False}))
if not all(found.values()):
    raise SystemExit("CP25_PRIVATE_FIXTURE_MISSING: existing authorized fixture does not contain every exact 2.5 input")
