#!/usr/bin/env python3
"""Read dependency evidence from exact public build artifacts; never execute payloads."""
import hashlib
import json
import sys
import tomllib
import zipfile
from pathlib import Path, PurePosixPath

portable, grsp, output = map(Path, sys.argv[1:])
output.mkdir(parents=True, exist_ok=True)
expected = {
    portable: "dbc8cc974b86b978ea2182dd001ef4b27607786912f77b67d57e90b85adc979c",
    grsp: "c50bf738bb780e37f84c33df5d87e7b23718767f812cc366013f14742af8a261",
}
for path, wanted in expected.items():
    if hashlib.sha256(path.read_bytes()).hexdigest() != wanted:
        raise ValueError(f"Exact artifact hash mismatch: {path.name}")
with zipfile.ZipFile(portable) as z:
    manifests = {}
    packages = {}
    for entry in z.infolist():
        if not entry.filename.endswith(".deps.json"):
            continue
        data = json.loads(z.read(entry).decode("utf-8-sig"))
        rows = []
        for name, info in data.get("libraries", {}).items():
            if info.get("type") == "package":
                row = {"nameVersion": name, "sha512": info.get("sha512"), "path": info.get("path")}
                rows.append(row)
                packages.setdefault(name, []).append(entry.filename)
        manifests[entry.filename] = rows
    if not manifests or not any("SharpVectors" in p for p in packages):
        raise ValueError("Expected managed dependency evidence missing")
    (output / "managed-dependencies.json").write_text(json.dumps({"manifests": manifests, "packages": packages}, indent=2) + "\n")
with zipfile.ZipFile(grsp) as z:
    locks = [n for n in z.namelist() if PurePosixPath(n).name == "Cargo.lock"]
    if len(locks) != 1:
        raise ValueError("Expected exactly one owner Cargo.lock")
    lock = z.read(locks[0])
    data = tomllib.loads(lock.decode("utf-8"))
    rows = data.get("package", [])
    if not any(p["name"] == "red4ext-rs" for p in rows):
        raise ValueError("Expected native dependency evidence missing")
    (output / "GRSP-Cargo.lock").write_bytes(lock)
    (output / "rust-dependencies.json").write_text(json.dumps(rows, indent=2) + "\n")
# Crates.io/NuGet metadata is evidence of declared license, not a full-text notice
# or proof that all listed packages are included in shipped machine code.
print("PASS exact portable/GRSP artifact hashes and dependency metadata")
print("Managed package count:", len(packages))
print("Rust lock package count:", len(rows))
for n in sorted(packages):
    print("MANAGED", n)
for row in rows:
    print("RUST", row["name"], row["version"], row.get("source", "project"))
