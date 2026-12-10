#!/usr/bin/env python3
"""Read-only review of the exact portable GCO archive. Never execute/extract it."""
import argparse
import hashlib
import json
import stat
import zipfile
from pathlib import Path, PurePosixPath

def sha_stream(stream):
    h = hashlib.sha256()
    for chunk in iter(lambda: stream.read(1024 * 1024), b""):
        h.update(chunk)
    return h.hexdigest()

def verify(archive, candidate, out):
    out.mkdir(parents=True, exist_ok=True)
    with archive.open("rb") as f:
        digest = sha_stream(f)
    expected = candidate["package"]["artifacts"][0]["sha256"]
    if digest != expected:
        raise ValueError(f"Exact archive SHA256 mismatch: {digest} != {expected}")
    root = candidate["packageRoot"]
    guide = candidate.get("guide", {"path": "START-HERE.txt"})
    guide_path = guide["path"]
    if guide_path not in ("START-HERE.txt", "GCO-INSTRUCTIONS.pdf"):
        raise ValueError("Invalid distribution guide contract")
    if guide_path.endswith(".pdf") and not guide.get("sha256"):
        raise ValueError("PDF guide requires exact source SHA-256")
    rows, seen, errors = {}, set(), []
    with zipfile.ZipFile(archive) as z:
        for i in z.infolist():
            name = i.filename
            p = PurePosixPath(name)
            folded = name.rstrip("/").casefold()
            if (not name or "\\" in name or ":" in name or p.is_absolute()
                    or any(v in ("", ".", "..") for v in name.rstrip("/").split("/"))
                    or folded in seen or stat.S_ISLNK(i.external_attr >> 16)
                    or i.flag_bits & 1):
                raise ValueError(f"Unsafe, encrypted or duplicate ZIP path: {name}")
            seen.add(folded)
            if i.is_dir():
                continue
            if name != guide_path and not name.startswith(root):
                errors.append(f"Unexpected top-level file: {name}")
            with z.open(i) as f:
                magic = f.read(8)
            with z.open(i) as f:
                h = sha_stream(f)
            pe = magic.startswith(b"MZ")
            nested = (p.suffix.lower() in {".zip", ".7z", ".rar", ".tar", ".gz", ".bz2", ".xz"}
                      or magic.startswith((b"PK\x03\x04", b"7z\xbc\xaf\x27\x1c", b"Rar!\x1a\x07")))
            rows[name] = dict(path=name, bytes=i.file_size, sha256=h, pe=pe, nestedArchive=nested)
            if nested:
                errors.append(f"Nested archive requires review: {name}")
        if guide_path not in rows:
            errors.append("Missing adjacent distribution guide")
        elif guide.get("sha256") and rows[guide_path]["sha256"] != guide["sha256"]:
            errors.append("Distribution guide hash mismatch")
        if guide_path.endswith(".pdf"):
            if guide_path in rows and not z.read(guide_path).startswith(b"%PDF-"):
                errors.append("Distribution guide is not a PDF")
            if any(PurePosixPath(n).name.casefold() == "start-here.txt" for n in rows):
                errors.append("Legacy text guide in PDF distribution")
        if root + guide_path in rows:
            errors.append("Duplicate guide inside application")
        def check_hash(relative, wanted):
            actual = rows.get(root + relative, {}).get("sha256")
            if actual != str(wanted).lower():
                errors.append(f"Payload hash mismatch or missing: {relative}")
        def read_json(relative):
            return json.loads(z.read(root + relative).decode("utf-8-sig"))
        build = read_json("BUILD-INFO.json")
        for key, wanted in {
            "version": candidate["version"], "sourceCommit": candidate["package"]["sourceCommit"],
            "githubRunId": str(candidate["package"]["runId"]), "githubRunAttempt": str(candidate["runAttempt"])
        }.items():
            if str(build.get(key)) != wanted:
                errors.append(f"BUILD-INFO mismatch: {key}")
        for path, digest in candidate["payloadSha256"].items():
            check_hash(path, digest)
        manifest = read_json("components/manifest.json")
        for row in manifest["components"] + manifest["analysisTools"]:
            check_hash(row["executable"], row["sha256"])
            for f in row.get("files", []):
                check_hash(f["path"], f["sha256"])
        for row in manifest["payloads"]:
            check_hash(row["path"], row["sha256"])
        prov = read_json("components/COMPONENT-PROVENANCE.json")
        if "centralCp25" in candidate:
            cp = candidate["centralCp25"]
            source = candidate["package"]["sourceCommit"]
            def expect(obj, fields, label):
                for key, wanted in fields.items():
                    if obj.get(key) != wanted:
                        errors.append(f"{label} mismatch: {key}")
            expect(build, {"targetGame": "2.5", "developmentSnapshot": True,
                           "readyForIntegratedPackage": False, "nativeRuntimeValidated": False,
                           "privateDispatchAdmission": "refused",
                           "correctedProfilerDispatchCandidate": True,
                           "correctedProfilerSha256": cp["engine"]["correctedProfilerSha256"]}, "CP2.5 build")
            expect(manifest, {"schemaVersion": 3, "targetGame": "2.5"}, "CP2.5 manifest")
            expect(manifest["frameworks"], cp["frameworks"], "CP2.5 framework")
            components = {row["id"]: row for row in manifest["components"]}
            if set(components) != set(cp["components"]) or len(manifest["components"]) != len(components):
                errors.append("Unexpected CP2.5 component inventory")
            for key, fields in cp["components"].items():
                expect(components[key], dict(fields, sourceCommit=source), key)
            if len(manifest["analysisTools"]) != 1:
                errors.append("Unexpected CP2.5 analysis-tool inventory")
            expect(manifest["analysisTools"][0], dict(cp["engine"], sourceCommit=source), "CP2.5 engine")
            controller = manifest["controllerPayload"]
            expect(controller, cp["controller"], "CP2.5 controller")
            check_hash(controller["dllPath"], controller["dllSha256"])
            check_hash(controller["iniPath"], controller["iniSha256"])
            if z.read(root + controller["iniPath"]).decode("ascii").splitlines() != ["[Controller]", "KeepEnabled=0"]:
                errors.append("CP2.5 controller default INI mismatch")
            expect(prov, {"targetGame": "2.5", "sourceCommit": source, "engineAdmission": "admitted",
                          "engineRuntimeValidated": False, "privateDispatchAdmission": "refused",
                          "controllerPayload": controller}, "CP2.5 provenance")
            forbidden = {"cyberpunk2077.exe", "red4ext.dll", "cyberpunk2077_addresses.json",
                         "scc.exe", "scc_lib.dll", "scc.dll", "final.redscripts",
                         "cp25-runtime-fixture.zip", "cp25-private-scc-fixture.zip", "verified-inputs.json"}
            for name in rows:
                p = PurePosixPath(name)
                if p.name.casefold() in forbidden or {".git", ".cp25-runtime"}.intersection(p.parts):
                    errors.append(f"Private or external fixture: {name}")
                if name.startswith(root + "RESULTS/"):
                    errors.append(f"Capture data in distribution: {name}")
        else:
            cet, native_profiler, engine, grsp, framework = candidate["producers"]
            for obj, key, expected_value in [
                (prov["cet"], "sourceSha", cet["sourceCommit"]),
                (prov["cet"], "runId", cet["runId"]),
                (prov["cetResolver"], "sourceSha", cet["sourceCommit"]),
                (prov["cetResolver"], "nativeSourceSha", engine["sourceCommit"]),
                (prov["cetResolver"], "nativeOwnerRunId", engine["runId"]),
                (prov["grsp"], "sourceSha", grsp["sourceCommit"]),
                (prov["grsp"], "nativeOwnerRunId", grsp["runId"]),
                (prov["presentMon"], "executableSha256", candidate["releaseInputs"]["presentMon"]["sha256"]),
            ]:
                if str(obj.get(key)) != str(expected_value):
                    errors.append(f"Component provenance mismatch: {key}")
        if sum(PurePosixPath(p).name.lower() == "coreclr.dll" for p in rows) != 1:
            errors.append("Expected exactly one bundled coreclr.dll")
        # Historical reviewed artifacts retain their exact pinned names.
        # The target-labelled layout must use its matching public executable.
        launcher = "Gs-Cyberpunk2077_Optimizer.exe"
        for game in ("2.31", "2.5"):
            if root.rstrip("/").endswith(" for v" + game):
                launcher = f"Gs-Cyberpunk2077_Optimizer_v{game}.exe"
                if build.get("targetGame") != game:
                    errors.append("Game target and packaged root disagree")
        for rel in (launcher, "app/G-Total-Optimizer.App.exe"):
            if not rows.get(root + rel, {}).get("pe"):
                errors.append(f"Missing expected PE: {rel}")
    files = sorted(rows.values(), key=lambda row: row["path"])
    report = {
        "scope": "Exact archive byte identity, inventory and packaged manifest consistency only; not malware analysis or runtime safety approval.",
        "archiveSha256": expected, "sourceCommit": candidate["package"]["sourceCommit"],
        "runId": candidate["package"]["runId"], "artifactId": candidate["package"]["artifacts"][0]["id"],
        "files": len(files), "peFiles": sum(f["pe"] for f in files),
        "nestedArchives": [f["path"] for f in files if f["nestedArchive"]],
        "licenseNoticePaths": [f["path"] for f in files if any(s in PurePosixPath(f["path"]).name.lower() for s in ("license", "notice", "ofl"))],
        "buildInfo": build, "componentProvenance": prov, "issues": errors,
    }
    (out / "archive-inventory.json").write_text(json.dumps(files, indent=2) + "\n", encoding="utf-8")
    (out / "SHA256SUMS.txt").write_text("".join(f'{f["sha256"]}  {f["path"]}\n' for f in files), encoding="utf-8")
    (out / "pe-inventory.json").write_text(json.dumps([f for f in files if f["pe"]], indent=2) + "\n", encoding="utf-8")
    (out / "review-result.json").write_text(json.dumps(report, indent=2) + "\n", encoding="utf-8")
    if errors:
        raise ValueError("\n".join(errors))
    print(f"PASS exact archive and owner manifest checks: {len(files)} files, {report['peFiles']} PE files")

def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--archive", required=True, type=Path)
    parser.add_argument("--candidate", required=True, type=Path)
    parser.add_argument("--out", required=True, type=Path)
    args = parser.parse_args()
    verify(args.archive, json.loads(args.candidate.read_text(encoding="utf-8")), args.out)

if __name__ == "__main__":
    main()
