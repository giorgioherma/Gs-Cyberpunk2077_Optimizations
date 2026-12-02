"""CP2.5 official CET ABI evidence. No hook admission or live game execution."""
import argparse
import json
from pathlib import Path, PurePosixPath
import struct
import subprocess
import urllib.request
import uuid
import zipfile

from inspect_cet_dispatch import (
    PE, PDB, TARGETS, TypeLayouts, require, sha, check_pair, class_layouts,
    branch_proof, lock_proof, owner_layout_proof, personality_proof,
    global_data_records,
)

REPO = "maximegmd/CyberEngineTweaks"
SOURCE = "213151fa22c79182922a08a44e4a44d44739d1cd"
RUN = 40250502105
PDB_ARTIFACT = 12620735508
ZIP_HASH = "2e52be4ed431fad787e64ecbf75db346b4224577d2b89894912bc3f159020e73"
ASI_HASH = "f0acdad154bd0033583e0f6e675ea18b4bdb60cda28133d792a4674e6d7f228a"
PDB_ZIP_HASH = "1968bb46bcc5ef21e98bfdb1cb568da7d660b9b26d07fa944a772e29eee81db9"
EXTRA = {
    "ApplyOverride": "?ApplyOverride@FunctionOverride@@",
    "ApplyPendingOverrides": "?ApplyPendingOverrides@FunctionOverride@@",
    "TriggerOnUpdate": "?TriggerOnUpdate@Scripting@@",
}

def gh(path):
    return json.loads(subprocess.check_output(["gh", "api", path]))

def stage(report, name, fn):
    try:
        result = fn()
        report["stages"][name] = {"status": "EVIDENCE", "result": result}
        return result
    except (ValueError, KeyError, IndexError, struct.error, subprocess.CalledProcessError) as exc:
        report["stages"][name] = {"status": "NOT_PROVEN", "reason": str(exc)}
        return None

def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--work", type=Path, required=True)
    parser.add_argument("--pdbutil", required=True)
    args = parser.parse_args()
    work = args.work
    work.mkdir(parents=True, exist_ok=False)
    base = "repos/" + REPO + "/actions/"
    meta = gh(base + "artifacts/" + str(PDB_ARTIFACT))
    run = gh(base + "runs/" + str(RUN))
    require(meta["id"] == PDB_ARTIFACT and not meta["expired"] and
            meta["name"] == "windows-latest-x64-release-pdb" and
            meta["digest"] == "sha256:" + PDB_ZIP_HASH and
            meta["workflow_run"]["id"] == RUN and meta["workflow_run"]["head_sha"] == SOURCE,
            "Official PDB artifact provenance mismatch")
    require(run["head_sha"] == SOURCE and run["status"] == "completed" and
            run["conclusion"] == "success", "Official CET producer run mismatch")
    release = work / "official.zip"
    urllib.request.urlretrieve("https://github.com/" + REPO + "/releases/download/v1.38.1/cet_1_38_1.zip", release)
    require(sha(release.read_bytes()) == ZIP_HASH, "Official CET ZIP hash mismatch")
    with zipfile.ZipFile(release) as z:
        names = [x for x in z.namelist() if PurePosixPath(x.replace("\\", "/")).name.lower() == "cyber_engine_tweaks.asi"]
        require(len(names) == 1, "Official ASI missing or ambiguous")
        image = z.read(names[0])
    require(sha(image) == ASI_HASH, "Official CET ASI hash mismatch")
    pe = PE(image)
    symbols = work / "symbols.zip"
    with symbols.open("wb") as stream:
        subprocess.run(["gh", "api", base + "artifacts/" + str(PDB_ARTIFACT) + "/zip"], stdout=stream, check=True)
    require(sha(symbols.read_bytes()) == PDB_ZIP_HASH, "Official PDB ZIP hash mismatch")
    with zipfile.ZipFile(symbols) as z:
        matched = []
        for name in z.namelist():
            if name.lower().endswith(".pdb"):
                pdb = PDB(z.read(name))
                if pdb.identity == pe.identity:
                    matched.append(pdb)
        require(len(matched) == 1, "No unique PDB matching official PE CodeView")
    pdb = matched[0]
    check_pair(pe, pdb)
    wrong = object.__new__(PDB)
    wrong.identity = (pdb.identity[0], pdb.identity[1] + 1)
    try:
        check_pair(pe, wrong)
    except ValueError:
        pass
    else:
        raise AssertionError("Mismatched PDB admitted")
    pdb_path = work / "verified.pdb"
    pdb_path.write_bytes(pdb.data)
    (work / "official.asi").write_bytes(image)

    targets = {**TARGETS, **EXTRA}
    matches = {key: [] for key in targets}
    for name, section, offset in pdb.public_records(pe):
        for key, prefix in targets.items():
            if name.startswith(prefix):
                item = pe.function(section, offset)
                item["symbol"] = name
                if item not in matches[key]:
                    matches[key].append(item)
    report = {
        "sourceCommit": SOURCE, "producerRun": RUN, "pdbArtifact": PDB_ARTIFACT,
        "asiSha256": ASI_HASH, "pdbSha256": sha(pdb.data),
        "codeviewGuid": str(uuid.UUID(bytes_le=pe.identity[0])),
        "codeviewAge": pe.identity[1], "imageSize": pe.image_size,
        "symbols": matches, "missingOrAmbiguous": [k for k, v in matches.items() if len(v) != 1],
        "negativeIdentityTest": "PASS", "nativeAdmission": "NOT_AUTHORIZED", "stages": {},
    }
    # Derive embedded layout and pending members independently of legacy
    # vector-layout assumptions. Record precise refusals if a proof changes.
    def raw_layout():
        types = TypeLayouts(pdb, pdb_path, args.pdbutil)
        layouts = {name: types.named(name) for name in (
            "CET", "LuaVM", "Scripting", "FunctionOverride",
            "FunctionOverride::CallChain", "FunctionOverride::Context",
            "FunctionOverride::PendingOverride")}
        owner = layouts["FunctionOverride"]
        require({"m_lock", "m_pendingLock", "m_pending"} <= owner["fields"].keys(),
                "Deferred registration fields missing")
        cet = layouts["CET"]
        paths = {
            "scripting": ("m_vm", "m_scripting"),
            "override": ("m_vm", "m_scripting", "m_override"),
            "mutex": ("m_vm", "m_scripting", "m_override", "m_lock"),
            "pendingMutex": ("m_vm", "m_scripting", "m_override", "m_pendingLock"),
            "pendingQueue": ("m_vm", "m_scripting", "m_override", "m_pending"),
            "startup": ("m_vm", "m_initialized"),
        }
        offsets = {name: types.field(int(cet["type_index"], 16), fields)[0] for name, fields in paths.items()}
        return {"types": layouts, "rootRelativeOffsets": offsets}
    stage(report, "compiledPendingAndOwnerLayout", raw_layout)
    layouts = stage(report, "compiledCallbackMembership", lambda: class_layouts(pdb, pdb_path, args.pdbutil))
    branches = stage(report, "preMarshallingEdges", lambda: branch_proof(pe, matches, layouts)) if layouts else None
    if branches:
        locks = stage(report, "sharedDispatchAndClearLock", lambda: lock_proof(
            pe, matches, layouts, branches, pdb, pdb_path, args.pdbutil, clear_site=None,
            functions=("HookRunPureScriptFunction", "HandleOverridenFunction", "Clear")))
        if locks:
            stage(report, "embeddedOwner", lambda: owner_layout_proof(
                pe, pdb, pdb_path, args.pdbutil, layouts, locks, verify_stock_constants=False))
    stage(report, "exceptionPersonalities", lambda: personality_proof(pe, matches, pdb))
    # Report actual extents and direct call evidence for the NEW registration
    # paths, not a blocking-Override proof copied from 2.31.
    def deferred_code():
        from capstone import Cs, CS_ARCH_X86, CS_MODE_64, CS_GRP_CALL
        from capstone.x86_const import X86_OP_MEM, X86_OP_IMM, X86_REG_RIP
        cs = Cs(CS_ARCH_X86, CS_MODE_64)
        cs.detail = True
        imports = pe.imports()
        addresses = {int(items[0]["rva"], 16): key for key, items in matches.items() if len(items) == 1}
        out = {}
        for key in ("Override", "ApplyOverride", "ApplyPendingOverrides", "TriggerOnUpdate", "Clear"):
            require(len(matches[key]) == 1, key + ": unresolved or ambiguous compiled symbol")
            start, end = pe.function_extent(int(matches[key][0]["rva"], 16))
            instructions = list(cs.disasm(pe.read_rva(start, end-start), start))
            require(instructions and instructions[-1].address+instructions[-1].size == end, key + ": incomplete decode")
            calls = []
            for ins in instructions:
                if not ins.group(CS_GRP_CALL) or not ins.operands:
                    continue
                op = ins.operands[0]
                target = None
                if op.type == X86_OP_IMM:
                    target = addresses.get(op.imm)
                    try:
                        thunk = next(cs.disasm(pe.read_rva(op.imm, 15), op.imm), None)
                        if thunk and thunk.mnemonic == "jmp" and thunk.operands and thunk.operands[0].type == X86_OP_MEM and thunk.operands[0].mem.base == X86_REG_RIP:
                            target = imports.get(thunk.address+thunk.size+thunk.operands[0].mem.disp, target)
                    except ValueError:
                        pass
                elif op.type == X86_OP_MEM and op.mem.base == X86_REG_RIP:
                    target = imports.get(ins.address+ins.size+op.mem.disp)
                if target:
                    calls.append({"rva": hex(ins.address), "target": target})
            out[key] = {"extent": [hex(start), hex(end)], "directCalls": calls}
        return out
    stage(report, "deferredRegistrationCode", deferred_code)
    (work / "dispatch-evidence.json").write_text(json.dumps(report, indent=2), encoding="utf-8")
    print(json.dumps({k: report[k] for k in ("sourceCommit","asiSha256","pdbSha256","codeviewGuid","codeviewAge","imageSize","missingOrAmbiguous","nativeAdmission")}), flush=True)
    for name, item in report["stages"].items():
        print(name, item["status"], item.get("reason", ""), flush=True)
    if report["stages"]["compiledPendingAndOwnerLayout"]["status"] == "EVIDENCE":
        print("Compiled CP2.5 owner offsets:", json.dumps(report["stages"]["compiledPendingAndOwnerLayout"]["result"]["rootRelativeOffsets"]), flush=True)
    print("READ-ONLY official image evidence; no attachment or profiler ABI authorization", flush=True)

if __name__ == "__main__":
    main()
