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
CENTRAL_REPO = "giorgioherma/Gs-Cyberpunk2077_Optimizations"
CENTRAL_BRANCH = "dev/cp25-compatibility"
NATIVE_INPUTS = {
    "CetNative": ("components/cet/native-profiler-build",),
    "GrspNative": ("components/grsp/src", "components/grsp/Cargo.toml",
                   "components/grsp/Cargo.lock", "components/grsp/build.rs",
                   "components/grsp/.cargo", "components/grsp/rust-toolchain",
                   "components/grsp/rust-toolchain.toml", ".cargo", "Cargo.toml",
                   "Cargo.lock", "rust-toolchain", "rust-toolchain.toml"),
}
OWNER_PATHS = {"CetNative": "components/cet", "GrspNative": "components/grsp"}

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

def verified_archive(pins, prefix, repo, source, branch, expected_workflow, work):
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
    return path, {"repository": repo, "run": run, "artifact": aid, "source": source,
                  "workflow": expected_workflow, "archiveSha256": archive_hash}


def artifact(pins, prefix, repo, source, branch, expected_workflow, filename, producer, work):
    path, meta = verified_archive(pins, prefix, repo, source, branch, expected_workflow, work)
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
    require(proof.get("sourcePath") == OWNER_PATHS[prefix], prefix + " component source path mismatch")
    meta.update(sourcePath=OWNER_PATHS[prefix], dllSha256=digest)
    return data, proof, meta

def verify_generating_source(source, paths, root=ROOT, fetch_missing=True):
    """Compare actual producer tree to the current source, not a donor version lock."""
    require(re.fullmatch(r"[0-9a-f]{40}", source), "Invalid producer commit")
    def git(*args):
        return subprocess.check_output(["git", *args], cwd=root)
    present = subprocess.run(["git", "cat-file", "-e", source + "^{commit}"],
                             cwd=root, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    if present.returncode and fetch_missing:
        subprocess.run(["git", "fetch", "--no-tags", "--depth=1", "origin", source],
                       cwd=root, check=True)
    def entries(commit):
        # Full git tree records include mode, object type, blob ID and path.
        return set(git("ls-tree", "-r", "-z", commit, "--", *paths).split(b"\0")) - {b""}
    expected, actual = entries(source), entries("HEAD")
    require(expected and actual == expected, "Native generating source differs from selected producer; rebuild/pin required")
    require(not git("status", "--porcelain=v1", "--untracked-files=all", "--", *paths),
            "Native generating worktree is dirty; refuse artifact reuse")
    return len(actual)


def stage_native(p, prefix, filename, producer, work):
    source = p[prefix + "Source"]
    branch = p[prefix + "Branch"]
    require(branch == CENTRAL_BRANCH, prefix + " wrong producer branch")
    # Historical workflow identities remain valid after CI consolidation.
    workflow = p[prefix + "Workflow"]
    allowed = {"CetNative": {".github/workflows/cp25-cet-native.yml", ".github/workflows/cp25-native.yml"},
               "GrspNative": {".github/workflows/cp25-grsp-native.yml", ".github/workflows/cp25-native.yml"}}
    require(workflow in allowed[prefix], prefix + " unexpected producer workflow")
    count = verify_generating_source(source, NATIVE_INPUTS[prefix])
    data, proof, meta = artifact(p, prefix, CENTRAL_REPO, source, branch, workflow,
                                 filename, producer, work)
    require(meta["dllSha256"] == p[prefix + "DllSha256"], prefix + " selected DLL mismatch")
    meta["verifiedGeneratingFiles"] = count
    return data, proof, meta


def stage_engine_candidate(p, work):
    prefix = "EngineNative"
    source = p[prefix + "Source"]
    workflow = p[prefix + "Workflow"]
    require(p[prefix + "Branch"] == CENTRAL_BRANCH and
            workflow in {".github/workflows/cp25-engine-sdk.yml", ".github/workflows/cp25-native.yml"},
            "G-Engine producer scope mismatch")
    root = "components/cet/native-static-locations"
    count = verify_generating_source(source, (root + "/src", root + "/include", root + "/CMakeLists.txt"))
    path, meta = verified_archive(p, prefix, CENTRAL_REPO, source, CENTRAL_BRANCH, workflow, work)
    filename = "G-Engine.dll"
    with zipfile.ZipFile(path) as z:
        require(z.testzip() is None, "G-Engine corrupt archive")
        data = read_member(z, filename)
        proof = json.loads(read_member(z, "provenance.json").decode("utf-8-sig"))
        sidecar = read_member(z, "SHA256.txt").decode("utf-8-sig").strip().split()
    digest = sha(data)
    require(data[:2] == b"MZ" and len(data) > 1024 and
            digest == p[prefix + "DllSha256"] and sidecar == [digest, filename] and
            proof["producer"] == "GCO_CP25_ENGINE_SDK_CANDIDATE" and
            proof["sourceCommit"] == source and str(proof["producerRun"]) == str(p[prefix + "Run"]) and
            proof["targetGame"] == p["TargetGame"] and proof["gameFileVersion"] == p["GameFileVersion"] and
            proof["red4extVersion"] == p["Red4extVersion"] and proof["sdkCommit"] == p["EngineSdkCommit"] and
            proof["dllSha256"] == digest and proof["compiled"] is True and
            proof.get("officialDiscoveryCandidate") is True and
            proof.get("individualSuppression") is True and proof.get("aggregateSuppression") is True and
            proof.get("correctedProfilerDispatchCandidate") is True and
            proof.get("correctedProfilerSha256") == p["CetNativeDllSha256"] and
            proof["runtimeValidated"] is False and
            proof["cp25PrivateDispatchAdmitted"] is False,
            "G-Engine candidate identity/SDK/PE proof mismatch")
    engine = work / "engine"
    engine.mkdir()
    (engine / filename).write_bytes(data)
    meta.update(sourcePath=root, dllSha256=digest, verifiedGeneratingFiles=count,
                compiled=True, runtimeValidated=proof["runtimeValidated"],
                privateDispatchAdmitted=proof["cp25PrivateDispatchAdmitted"],
                officialDiscoveryCandidate=True, individualSuppression=True, aggregateSuppression=True,
                correctedProfilerDispatchCandidate=True, correctedProfilerSha256=proof["correctedProfilerSha256"])
    # Do not place the candidate inside any owner payload. The package builder
    # must make a separate explicit service-admission decision.
    return meta


def stage_controller_candidate(p, work):
    prefix = "ControllerNative"
    source = p[prefix + "Source"]
    workflow = p[prefix + "Workflow"]
    root = "components/controller"
    require(p[prefix + "Branch"] == CENTRAL_BRANCH and
            workflow == ".github/workflows/cp25-native.yml", "G-Controller producer scope mismatch")
    count = verify_generating_source(source, (root + "/src", root + "/include", root + "/CMakeLists.txt"))
    path, meta = verified_archive(p, prefix, CENTRAL_REPO, source, CENTRAL_BRANCH, workflow, work)
    filename = "G-Controller.dll"
    with zipfile.ZipFile(path) as z:
        require(z.testzip() is None, "G-Controller corrupt archive")
        data = read_member(z, filename)
        proof = json.loads(read_member(z, "provenance.json").decode("utf-8-sig"))
    digest = sha(data)
    require(data[:2] == b"MZ" and len(data) > 1024 and digest == p[prefix + "DllSha256"] and
            proof["dllSha256"] == digest and proof["sourceCommit"] == source and
            str(proof["producerRun"]) == str(p[prefix + "Run"]) and proof["sdkCommit"] == p["EngineSdkCommit"] and
            proof["automaticDormancyCandidate"] is True and proof["idleMilliseconds"] == 8000 and
            proof["manualToggle"] is False and proof["menuDependency"] is False and proof["runtimeValidated"] is False,
            "G-Controller automatic candidate provenance mismatch")
    directory = work / "controller"
    directory.mkdir()
    (directory / filename).write_bytes(data)
    meta.update(sourcePath=root, dllSha256=digest, sdkCommit=proof["sdkCommit"],
                verifiedGeneratingFiles=count, runtimeValidated=False, idleMilliseconds=8000)
    return meta


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--pins", type=Path, required=True)
    parser.add_argument("--work", type=Path, required=True)
    parser.add_argument("--include-engine", action="store_true")
    args = parser.parse_args()
    p = json.loads(args.pins.read_text(encoding="utf-8-sig"))
    require(p["TargetGame"] == "2.5" and p["CetVersion"] == "1.38.1" and p["Red4extVersion"] == "1.31.0",
            "Wrong package target")
    work = args.work
    require(not work.exists(), "Use a fresh staging directory")
    work.mkdir(parents=True)
    cet, cproof, cmeta = stage_native(p, "CetNative",
        "cyber_engine_tweaks.PROFILER.dll", "GCET_CP25_GCO_NATIVE", work)
    require(cproof["targetCET"] == p["CetVersion"] and cproof["officialCetSha256"] == p["CetOfficialSha256"] and
            cmeta["dllSha256"] == p["CetNativeDllSha256"],
            "CET target provenance mismatch")
    grsp, gproof, gmeta = stage_native(p, "GrspNative",
        "G-REDscript-Profiler.dll", "GRSP_CP25_EXPERIMENTAL_NATIVE", work)
    require(gproof["targetGameFileVersion"] == p["GameFileVersion"] and
            gproof["targetExecutableSha256"] == p["GameExecutableSha256"] and
            gproof["targetRED4ext"] == p["Red4extVersion"] and
            gproof["targetAddressMapSha256"] == p["AddressMapSha256"] and
            gproof["optInRequired"] is True and gproof["privateBindLayoutStaticProof"] is True and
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
    require(cm["targetGame"] == p["TargetGame"] and cm["targetCET"]["version"] == p["CetVersion"] and
            cm["targetCET"]["officialSha256"] == p["CetOfficialSha256"], "CET source manifest mismatch")
    require(not cm["targetCET"]["profilerSha256"] or cm["targetCET"]["profilerSha256"] == cmeta["dllSha256"],
            "CET source manifest native mismatch")
    gt = gm["experimental_runtime_target"]
    require(gt["game"] == p["TargetGame"] and gt["game_file_version"] == p["GameFileVersion"] and
            gt["red4ext"] == p["Red4extVersion"] and gt["executable_sha256"] == p["GameExecutableSha256"] and
            gt["address_map_sha256"] == p["AddressMapSha256"] and gt["developer_opt_in_required"] is True,
            "GRSP source manifest target mismatch")
    require(not gm["gco_native_sha256"] or gm["gco_native_sha256"] == gmeta["dllSha256"],
            "GRSP source manifest native mismatch")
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
    proof = {"targetGame": "2.5", "stagingSourceCommit": subprocess.check_output(["git", "rev-parse", "HEAD"], cwd=ROOT, text=True).strip(),
             "runtimeValidated": False, "cet": cmeta, "grsp": gmeta,
             "officialCetSha256": sha(official), "schedulerSha256": sha(scheduler.read_bytes())}
    if args.include_engine:
        proof["engine"] = stage_engine_candidate(p, work)
        proof["controller"] = stage_controller_candidate(p, work)
    (work / "verified-inputs.json").write_text(json.dumps(proof, indent=2) + "\n", encoding="utf-8")
    print(json.dumps(proof))
    print("PASS exact artifacts, native generating source, official CET and staged owner manifests")

if __name__ == "__main__":
    main()
