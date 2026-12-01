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


# Fetch only official registry archives at versions recorded in the verified
# artifacts. Do not execute packages, unpack source trees, or publish code.
import base64
import os
import subprocess
import tempfile
import concurrent.futures
import io
import re
import tarfile
import urllib.request
import xml.etree.ElementTree as ET

def download(url):
    request = urllib.request.Request(url, headers={"User-Agent": "GCO-distribution-audit/1.0"})
    with urllib.request.urlopen(request, timeout=25) as response:
        payload = response.read(64 * 1024 * 1024 + 1)
    if len(payload) > 64 * 1024 * 1024:
        raise ValueError("Registry archive exceeds review size limit")
    return payload

def is_notice(path):
    name = PurePosixPath(path).name.casefold()
    return bool(re.match(r"^(license|licence|copying|copyright|notice|third[-_ ]?party[-_ ]?notices?)(?:$|[-_.])", name))

def store_notices(kind, name, version, notices):
    folder = output / "registry-notices" / kind / (name + "-" + version)
    folder.mkdir(parents=True, exist_ok=True)
    records = []
    for path, body in sorted(notices.items()):
        safe = re.sub(r"[^a-zA-Z0-9._-]", "_", path)
        target = folder / safe
        if target.exists():
            raise ValueError("Notice filename collision")
        if len(body) > 2 * 1024 * 1024:
            raise ValueError("Notice too large")
        target.write_bytes(body)
        records.append({"upstreamPath": path, "outputPath": target.relative_to(output).as_posix(), "sha256": digest_bytes(body)})
    return records

def digest_bytes(body):
    return hashlib.sha256(body).hexdigest()

def rust_license(row):
    name, version = row["name"], row["version"]
    result = {"name": name, "version": version, "source": row.get("source", "project")}
    if not result["source"].startswith("registry+"):
        result["status"] = "separate source review"
        return result
    try:
        if result["source"] != "registry+https://github.com/rust-lang/crates.io-index":
            raise ValueError("Unsupported registry identity")
        url = f"https://static.crates.io/crates/{name}/{name}-{version}.crate"
        body = download(url)
        if digest_bytes(body) != row.get("checksum"):
            raise ValueError("Cargo.lock archive checksum mismatch")
        with tarfile.open(fileobj=io.BytesIO(body), mode="r:gz") as t:
            prefix = f"{name}-{version}/"
            manifest = tomllib.loads(t.extractfile(prefix + "Cargo.toml").read().decode("utf-8"))
            meta = manifest["package"]
            result["license"] = meta.get("license")
            result["licenseFile"] = meta.get("license-file")
            result["registryArchiveSha256"] = row["checksum"]
            notices = {}
            for entry in t.getmembers():
                if not entry.isfile() or not entry.name.startswith(prefix):
                    continue
                relative = entry.name[len(prefix):]
                if ".." in PurePosixPath(relative).parts:
                    raise ValueError("Unsafe member path")
                if is_notice(relative) or relative == result["licenseFile"]:
                    notices[relative] = t.extractfile(entry).read()
            result["notices"] = store_notices("rust", name, version, notices)
            result["status"] = "notice files found" if notices else "no notice file in crate"
    except Exception as e:
        result["status"] = "error"
        result["error"] = str(e)
    return result

def nuget_license(name_version):
    name, version = name_version.split("/", 1)
    result = {"name": name, "version": version}
    if name.startswith("Microsoft.") and ".Runtime." in name:
        result["status"] = "existing runtime notices in portable package"
        return result
    try:
        lower = name.lower()
        url = f"https://api.nuget.org/v3-flatcontainer/{lower}/{version}/{lower}.{version}.nupkg"
        body = download(url)
        actual = base64.b64encode(hashlib.sha512(body).digest()).decode("ascii")
        recorded = {p["sha512"].removeprefix("sha512-") for manifest in manifests.values() for p in manifest if p["nameVersion"] == name_version and p.get("sha512")}
        # NuGet deps.json uses package *content* SHA512. Signed nupkg
        # archive hashes include signature metadata and are not comparable.
        # Use the official .NET 10 NuGet verifier for signed inputs.
        result["archiveSha512"] = actual
        result["recordedContentSha512"] = sorted(recorded)
        with zipfile.ZipFile(io.BytesIO(body)) as package_zip:
            signed = ".signature.p7s" in package_zip.namelist()
        content = actual
        if signed:
            with tempfile.TemporaryDirectory() as temp:
                package = Path(temp) / (lower + "." + version + ".nupkg")
                package.write_bytes(body)
                verification = subprocess.run(
                    ["dotnet", "nuget", "verify", str(package), "--verbosity", "normal"],
                    capture_output=True, text=True, timeout=120,
                    env={**os.environ, "DOTNET_CLI_UI_LANGUAGE": "en-US"})
                log = verification.stdout + "\n" + verification.stderr
                result["nugetVerifyOutput"] = log
                match = re.findall(r"(?im)^\s*Content hash:\s*([A-Za-z0-9+/=]+)\s*$", log)
                if verification.returncode != 0 or len(match) != 1:
                    raise ValueError("Official NuGet signature/content hash verification failed")
                content = match[0]
        result["contentSha512"] = content
        result["signedPackage"] = signed
        if not recorded or recorded != {content}:
            raise ValueError("Packaged dependency content SHA512 missing or mismatched")
        result["verifiedAgainstDepsManifest"] = True
        with zipfile.ZipFile(io.BytesIO(body)) as z:
            nuspec = [n for n in z.namelist() if n.lower().endswith(".nuspec")]
            if len(nuspec) != 1:
                raise ValueError("Missing or ambiguous nuspec")
            root = ET.fromstring(z.read(nuspec[0]))
            for element in root.iter():
                if element.tag.rsplit("}", 1)[-1] == "license":
                    result["licenseType"] = element.get("type")
                    result["license"] = element.text
            declared_file = result.get("license") if result.get("licenseType") == "file" else None
            notices = {n: z.read(n) for n in z.namelist() if not n.endswith("/") and (is_notice(n) or n == declared_file)}
            result["notices"] = store_notices("nuget", name, version, notices)
            result["status"] = "notice files found" if notices else "no notice file in package"
    except Exception as e:
        result["status"] = "error"
        result["error"] = str(e)
    return result

with concurrent.futures.ThreadPoolExecutor(max_workers=8) as pool:
    rust = list(pool.map(rust_license, rows))
    nuget = list(pool.map(nuget_license, sorted(packages)))
report = {"scope": "Registry archives are checked against the exact lockfile/checksum where available. Build-only, target-specific and runtime dependencies are not equated. Declared licenses and collected notices are evidence, not a legal determination.", "rust": rust, "nuget": nuget}
(output / "registry-license-report.json").write_text(json.dumps(report, indent=2) + "\n", encoding="utf-8")
errors = [r for r in rust + nuget if r["status"] == "error"]
for row in rust + nuget:
    print("LICENSE", row["name"], row["version"], row.get("license"), row["status"], len(row.get("notices", [])), row.get("error", ""))
print("Registry collection errors:", len(errors))
if errors:
    raise RuntimeError("One or more registry archives could not be verified; inspect partial evidence")
