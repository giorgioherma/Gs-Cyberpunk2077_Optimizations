#!/usr/bin/env python3
"""Stage and verify a distribution-only repack of the exact GCO archive."""
import argparse
import hashlib
import json
import shutil
import stat
import zipfile
from pathlib import Path, PurePosixPath

from distribution_notices import files as license_files
def digest(data):
    return hashlib.sha256(data).hexdigest()

def inventory(z):
    rows, seen = {}, set()
    for item in z.infolist():
        name = item.filename
        folded = name.rstrip("/").casefold()
        if (not name or "\\" in name or ":" in name or PurePosixPath(name).is_absolute()
                or any(p in ("", ".", "..") for p in name.rstrip("/").split("/"))
                or folded in seen or stat.S_ISLNK(item.external_attr >> 16)
                or item.flag_bits & 1):
            raise ValueError(f"Unsafe or duplicate path: {name}")
        seen.add(folded)
        if not item.is_dir():
            rows[name] = digest(z.read(item))
    return rows

def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("--original", required=True, type=Path)
    p.add_argument("--candidate", required=True, type=Path)
    p.add_argument("--guide", required=True, type=Path)
    mode = p.add_mutually_exclusive_group(required=True)
    mode.add_argument("--stage", type=Path)
    mode.add_argument("--verify", type=Path)
    p.add_argument("--expected-repack-sha")
    p.add_argument("--report", type=Path)
    a = p.parse_args()
    c = json.loads(a.candidate.read_text(encoding="utf-8"))
    original_sha = digest(a.original.read_bytes())
    if original_sha != c["package"]["artifacts"][0]["sha256"]:
        raise ValueError("Original archive identity mismatch")
    root = c["packageRoot"]
    guide = a.guide.read_bytes()
    if not guide.startswith(b"%PDF-"):
        raise ValueError("Instructions file is not a PDF")
    guide_path = "GCO-INSTRUCTIONS.pdf"
    old_guide = c.get("guide", {"path": "START-HERE.txt"})["path"]
    additions = {root + "THIRD-PARTY-NOTICES/" + n: data for n, data in license_files().items()}
    with zipfile.ZipFile(a.original) as original:
        old = inventory(original)
        if set(k.casefold() for k in old) & set(k.casefold() for k in additions):
            raise ValueError("Notice path already exists in original archive")
        if old_guide not in old or any(not (n == old_guide or n.startswith(root)) for n in old):
            raise ValueError("Unexpected original layout")
        preserved = {k: v for k, v in old.items() if k != old_guide}
        expected = preserved | {k: digest(v) for k, v in additions.items()} | {guide_path: digest(guide)}
        if a.stage:
            a.stage.mkdir(parents=True, exist_ok=False)
            for item in original.infolist():
                if item.filename == old_guide:
                    continue
                target = a.stage.joinpath(*PurePosixPath(item.filename).parts)
                if item.is_dir():
                    target.mkdir(parents=True, exist_ok=True)
                else:
                    target.parent.mkdir(parents=True, exist_ok=True)
                    with original.open(item) as src, target.open("xb") as dst:
                        shutil.copyfileobj(src, dst)
            for path, data in additions.items():
                target = a.stage / path
                target.parent.mkdir(parents=True, exist_ok=True)
                with target.open("xb") as dst:
                    dst.write(data)
            (a.stage / guide_path).write_bytes(guide)
            staged = {f.relative_to(a.stage).as_posix(): digest(f.read_bytes()) for f in a.stage.rglob("*") if f.is_file()}
            if staged != expected:
                raise ValueError("Staging content mismatch")
            print(f"PASS staged {len(preserved)} unchanged original files, PDF guide and {len(additions)} notice files")
            return
    if not a.expected_repack_sha or not a.report:
        raise ValueError("Verification requires uploaded artifact digest and report")
    repack_sha = digest(a.verify.read_bytes())
    if repack_sha != a.expected_repack_sha.removeprefix("sha256:"):
        raise ValueError("Uploaded repack digest mismatch")
    with zipfile.ZipFile(a.verify) as repack:
        actual = inventory(repack)
    if actual != expected:
        raise ValueError(f"Repack mismatch: missing={sorted(expected.keys()-actual.keys())}; extra={sorted(actual.keys()-expected.keys())}; changed={sorted(k for k in expected.keys() & actual.keys() if expected[k]!=actual[k])}")
    result = {"originalArchiveSha256": original_sha, "repackArchiveSha256": repack_sha,
              "originalFilesUnchanged": len(preserved), "addedNotices": {k: actual[k] for k in additions},
              "guide": {"path": guide_path, "sha256": actual[guide_path]},
              "replacedGuide": old_guide, "totalFiles": len(actual),
              "modifiedOriginalAppFiles": 0, "removedOriginalAppFiles": 0,
              "scope": "Exact downloaded artifact comparison; not runtime or malware validation."}
    a.report.parent.mkdir(parents=True, exist_ok=True)
    a.report.write_text(json.dumps(result, indent=2) + "\n", encoding="utf-8")
    print(json.dumps(result, indent=2))
if __name__ == "__main__":
    main()
