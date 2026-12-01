#!/usr/bin/env python3
"""Stage verified license notices only, shared by portable build and repack."""
import argparse
import hashlib
import json
import zipfile
from pathlib import Path

DIST = Path(__file__).resolve().parents[2] / "docs" / "distribution"
EVIDENCE_SHA256 = "7586796a362f368288834537f7946571ca35a7f361bf9a1b514224f743818cba"
BASE = ("CET-LICENSE.txt", "CET-ThirdParty_LICENSES.txt", "RED4ext-SDK-LICENSE.md",
        "RED4ext-SDK-THIRD_PARTY_LICENSES.md", "red4ext-rs-LICENSE.txt",
        "SharpVectors-LICENSE.txt", "README.md")
ADDITIONAL = ("FreeType-FTL.txt", "FreeType-LICENSE.txt", "GRSP-RED4ext-SDK-LICENSE.md",
    "GRSP-RED4ext-SDK-THIRD_PARTY_LICENSES.md", "OpenResty-LuaJIT-COPYRIGHT.txt",
    "TiltedCore-LICENSE.txt", "const-combine-LICENSE.txt", "dotnet-runtime-10.0.0-LICENSE.txt",
    "mimalloc-LICENSE.txt", "zlib-LICENSE.txt", "README.md")

def digest(data):
    return hashlib.sha256(data).hexdigest()

def files():
    result = {n: (DIST / "notices" / n).read_bytes() for n in BASE}
    result.update({"additional/" + n: (DIST / "dependency-notice-evidence" / n).read_bytes()
                   for n in ADDITIONAL})
    evidence = DIST / "dependency-license-evidence.zip"
    if digest(evidence.read_bytes()) != EVIDENCE_SHA256:
        raise ValueError("Registry evidence archive hash mismatch")
    with zipfile.ZipFile(evidence) as z:
        report = json.loads(z.read("registry-license-report.json"))
        if any(row["status"] == "error" for row in report["rust"] + report["nuget"]):
            raise ValueError("Registry evidence contains failed verification")
        declared = {}
        for row in report["rust"] + report["nuget"]:
            for item in row.get("notices", []):
                path = item["outputPath"]
                if (not path.startswith("registry-notices/") or
                    "\\" in path or ":" in path or
                    any(p in ("", ".", "..") for p in path.split("/")) or
                    path.casefold() in {p.casefold() for p in declared}):
                    raise ValueError(f"Unsafe or duplicate notice path: {path}")
                declared[path] = item["sha256"]
        actual = [n for n in z.namelist() if n.startswith("registry-notices/") and not n.endswith("/")]
        if len(actual) != 94 or sorted(actual) != sorted(declared):
            raise ValueError("Registry notice inventory mismatch")
        for path, sha in declared.items():
            body = z.read(path)
            if digest(body) != sha:
                raise ValueError(f"Registry notice hash mismatch: {path}")
            result[path] = body
    return result

def stage(target):
    target.mkdir(parents=True, exist_ok=False)
    expected = files()
    for path, body in expected.items():
        dest = target / path
        dest.parent.mkdir(parents=True, exist_ok=True)
        with dest.open("xb") as f:
            f.write(body)
    actual = {p.relative_to(target).as_posix(): digest(p.read_bytes())
              for p in target.rglob("*") if p.is_file()}
    if actual != {p: digest(body) for p, body in expected.items()}:
        raise ValueError("Staged notice inventory differs from verified inputs")
    print(f"PASS {len(actual)} notice/index files, including 94 verified registry notices")

if __name__ == "__main__":
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("--stage", required=True, type=Path)
    stage(p.parse_args().stage)
