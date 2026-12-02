"""Stage exact CP2.5 profiler artifacts; never build native or use Current pins."""
import argparse
import hashlib
import json
from pathlib import Path, PurePosixPath
import re
import shutil
import subprocess
import urllib.request
import zipfile

ROOT = Path(__file__).resolve().parents[2]

def require(value, message):
    if not value:
        raise RuntimeError(message)

def sha(data):
    return hashlib.sha256(data).hexdigest()

def gh(path):
    return json.loads(subprocess.check_output(["gh", "api", path]))

def read_member(z, name):
    hits = [x for x in z.infolist() if not x.is_dir() and x.filename == name]
    require(len(hits) == 1, "Missing or ambiguous archive member: " + name)
    return z.read(hits[0])

def artifact(pins, prefix, repo, source, branch, expected_workflow, filename, producer, work):
    aid = pins[prefix + "Artifact"]
    run = pins[prefix + "Run"]
    archive_hash = pins[prefix + "ArchiveSha256"]
    name = pins[prefix + "ArtifactName"]
    base = "repos/" + repo + "/actions/"
    meta = gh(base + "artifacts/" + str(aid))
    origin = meta["workflow_run"]
    require(meta["id"] == aid and not meta["expired"] and meta["name"] == name and
            meta["digest"] == "sha256:" + archive_hash and origin["id"] == run and
            origin["head_sha"] == source and origin["head_branch"] == branch,
            prefix + " artifact metadata mismatch")
    ci = gh(base + "runs/" + str(run))
    require(ci["conclusion"] == "success" and ci["status"] == "completed" and
            ci["head_sha"] == source and ci["head_branch"] == branch and
            ci["path"] == expected_workflow, prefix + " producer run mismatch")
    path = work / (prefix + ".zip")
    with path.open("wb") as stream:
        subprocess.run(["gh", "api", base + "artifacts/" + str(aid) + "/zip"], stdout=stream, check=True)
    require(sha(path.read_bytes()) == archive_hash, prefix + " archive digest mismatch")
    with zipfile.ZipFile(path) as z:
        require(z.testzip() is None, prefix + " corrupt archive")
        data = read_member(z, filename)
        proof = json.loads(read_member(z, "provenance.json").decode("utf-8-sig"))
        sidecar = read_member(z, "SHA256.txt").decode("utf-8-sig").strip().split()
    digest = sha(data)
    require(data[:2] == b"MZ" and len(data) > 1024, prefix + " not a PE payload")
    require(proof["schema"] == 1 and proof["producer"] == producer and proof["targetGame"] == "2.5" and
            proof["sourceCommit"] == source and proof["dllSha256"] == digest and
            sidecar == [digest, filename], prefix + " DLL provenance/sidecar mismatch")
    return data, proof, {"repository": repo, "run": run, "artifact": aid, "source": source,
                         "archiveSha256": archive_hash, "dllSha256": digest}

def unchanged_native():
    ledger = json.loads((ROOT / "integrations/cp25/ImportedSourceLedger.json").read_text())
    files = {f["path"]: f["gitBlob"] for record in ledger["imports"] for f in record["files"]}
    roots = ["components/cet/native-profiler-build/", "components/grsp/src/"]
    exact = {"components/grsp/Cargo.toml"}
    current = subprocess.check_output(["git", "ls-tree", "-r", "-z", "HEAD"], cwd=ROOT).split(b"\0")
    selected = {}
    for entry in current:
        if not entry:
            continue
        meta, path = entry.split(b"\t", 1)
        p = path.decode()
        if p in exact or any(p.startswith(r) for r in roots):
            selected[p] = meta.decode().split()[2]
    expected = {p: oid for p, oid in files.items() if p in exact or any(p.startswith(r) for r in roots)}
    require(selected and selected == expected, "Native generating source differs from imported verified donor; rebuild/pin required")
    subprocess.run(["git", "diff", "--exit-code", "HEAD", "--", *roots, *exact], cwd=ROOT, check=True)

def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--pins", type=Path, required=True)
    parser.add_argument("--work", type=Path, required=True)
    args = parser.parse_args()
    p = json.loads(args.pins.read_text(encoding="utf-8-sig"))
    require(p["TargetGame"] == "2.5" and p["CetVersion"] == "1.38.1" and p["Red4extVersion"] == "1.31.0",
            "Wrong package target")
    work = args.work
    require(not work.exists(), "Use a fresh staging directory")
    work.mkdir(parents=True)
    unchanged_native()
    cet, cproof, cmeta = artifact(p, "CetNative", "giorgioherma/G-CET_Runtime_Profiler",
        p["CetOwnerSource"], p["CetOwnerBranch"], ".github/workflows/cp25-gco-native.yml",
        "cyber_engine_tweaks.PROFILER.dll", "GCET_CP25_GCO_NATIVE", work)
    require(cproof["targetCET"] == p["CetVersion"] and cproof["officialCetSha256"] == p["CetOfficialSha256"] and
            cmeta["dllSha256"] == p["CetNativeDllSha256"],
            "CET target provenance mismatch")
    grsp, gproof, gmeta = artifact(p, "GrspNative", "giorgioherma/GRSP-G-REDscript-Profiler",
        p["GrspNativeSource"], p["GrspManagerBranch"], ".github/workflows/cp25-native-port.yml",
        "G-REDscript-Profiler.dll", "GRSP_CP25_EXPERIMENTAL_NATIVE", work)
    require(gproof["targetGameFileVersion"] == p["GameFileVersion"] and
            gproof["targetExecutableSha256"] == p["GameExecutableSha256"] and
            gproof["targetRED4ext"] == p["Red4extVersion"] and
            gproof["strictF11StopOnly"] is True and gproof["nativeVariant"] == "gco_explicit_f11" and
            gmeta["dllSha256"] == p["GrspNativeDllSha256"], "GRSP target/F11 provenance mismatch")
    # Official CET input is only a disposable installer baseline, not a distributed game file.
    official_zip = work / "official-cet.zip"
    urllib.request.urlretrieve(p["CetOfficialArchiveUrl"], official_zip)
    require(sha(official_zip.read_bytes()) == p["CetOfficialArchiveSha256"], "Official CET archive mismatch")
    with zipfile.ZipFile(official_zip) as z:
        matches = [i.filename for i in z.infolist() if not i.is_dir() and
                   PurePosixPath(i.filename).name == "cyber_engine_tweaks.asi"]
        require(len(matches) == 1, "Official ASI ambiguous or absent")
        official = read_member(z, matches[0])
    require(sha(official) == p["CetOfficialSha256"], "Official CET ASI hash mismatch")
    (work / "official.asi").write_bytes(official)
    croot, groot = work / "cet", work / "grsp"
    shutil.copytree(ROOT / "components/cet/payload", croot / "payload")
    (groot / "payload").mkdir(parents=True)
    shutil.copyfile(ROOT / "components/grsp/CaptureTitle.txt", groot / "payload/CaptureTitle.txt")
    cm = json.loads((ROOT / "components/cet/MANIFEST.json").read_text())
    gm = json.loads((ROOT / "components/grsp/MANIFEST.json").read_text())
    require(cm["targetCET"]["version"] == p["CetVersion"] and
            cm["targetCET"]["officialSha256"] == p["CetOfficialSha256"], "CET source manifest mismatch")
    require(not cm["targetCET"]["profilerSha256"] or cm["targetCET"]["profilerSha256"] == cmeta["dllSha256"],
            "CET source manifest native mismatch")
    scheduler = croot / "payload/0-Engine/modules/G-CET/Scheduler.lua"
    require(sha(scheduler.read_bytes()) == cm["zeroEngine"]["profilerSchedulerSha256"], "Scheduler payload mismatch")
    for marker in cm["liveResultFiles"]:
        require(marker.encode() in cet, "CET native writer missing: " + marker)
    for marker in ["GCO-F11-Complete.flag", "CP25-EXPERIMENTAL-ALLOW.txt", "RSP_CallbackPressure.csv",
                   "RSP_CallbackTargets.csv", "RSP_CallbackReuse.csv", "RSP_ProxyAttribution.csv", "RSP_ProxyChildren.csv"]:
        require(marker.encode() in grsp, "GRSP native writer missing: " + marker)
    (croot / "payload/cyber_engine_tweaks.PROFILER.dll").write_bytes(cet)
    (groot / "payload/G-REDscript-Profiler.dll").write_bytes(grsp)
    cm["targetCET"]["profilerSha256"] = cmeta["dllSha256"]
    cm["nativeStagingRequired"] = False
    gm["gco_native_sha256"] = gmeta["dllSha256"]
    gm["gco_native_staging_required"] = False
    for root, manifest in [(croot, cm), (groot, gm)]:
        (root / "MANIFEST.json").write_text(json.dumps(manifest, indent=2) + "\n", encoding="utf-8")
    proof = {"targetGame": "2.5", "cet": cmeta, "grsp": gmeta,
             "officialCetSha256": sha(official), "schedulerSha256": sha(scheduler.read_bytes())}
    (work / "verified-inputs.json").write_text(json.dumps(proof, indent=2) + "\n", encoding="utf-8")
    print(json.dumps(proof))
    print("PASS exact artifacts, native generating source, official CET and staged owner manifests")

if __name__ == "__main__":
    main()
