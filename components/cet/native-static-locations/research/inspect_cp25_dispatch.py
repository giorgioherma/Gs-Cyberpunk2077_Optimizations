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
    global_data_records, unpack, take,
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

def cv_string(data, offset):
    require(0 <= offset < len(data), "CodeView string outside record")
    value, sep, _ = data[offset:].partition(b"\0")
    require(sep, "Unterminated CodeView string")
    return value.decode("utf-8", errors="replace")

def module_records(pdb):
    """DBI ModuleInfoHeader (64 bytes), then two aligned NUL names.
    Use linked symbol streams; never treat an object-file offset as an RVA.
    """
    dbi = pdb.stream(3)
    size, = unpack("<i", dbi, 24)
    require(size >= 0, "Invalid DBI module size")
    info = take(dbi, 64, size)
    pos = 0
    while pos < len(info):
        header = take(info, pos, 64)
        stream, = unpack("<H", header, 34)
        symbol_bytes, = unpack("<I", header, 36)
        end = info.find(b"\0", pos+64)
        require(end >= 0, "Missing module name terminator")
        obj_end = info.find(b"\0", end+1)
        require(obj_end >= 0, "Missing object name terminator")
        pos = (obj_end+4) & ~3
        require(pos <= len(info), "DBI module alignment outside stream")
        if stream == 0xffff or not symbol_bytes:
            continue
        data = take(pdb.stream(stream), 0, symbol_bytes)
        require(unpack("<I", data, 0)[0] == 4, "Unexpected module CodeView signature")
        offset = 4
        while offset < len(data):
            length, kind = unpack("<HH", data, offset)
            require(length >= 2, "Invalid module symbol length")
            payload = take(data, offset+4, length-2)
            yield stream, offset, kind, payload
            offset += length+2
        require(offset == len(data), "Module symbol stream extent mismatch")

def inlinee_names(pdb, types):
    """Resolve actual LF_FUNC_ID/LF_MFUNC_ID in the IPI stream."""
    ipi = pdb.stream(4)
    header, first, last, size = unpack("<IIII", ipi, 4)
    data = take(ipi, header, size)
    result = {}
    pos = 0
    for index in range(first, last):
        length, kind = unpack("<HH", data, pos)
        require(length >= 2, "Invalid IPI record")
        payload = take(data, pos+4, length-2)
        if kind in (0x1601, 0x1602):
            owner, _ = unpack("<II", payload, 0)
            name = cv_string(payload, 8)
            if kind == 0x1602 and owner in types.classes:
                name = types.classes[owner][0] + "::" + name
            result[index] = name
        pos += length+2
    require(pos == len(data), "IPI record range mismatch")
    return result

QUALIFIED = {
    "HookRunPureScriptFunction": "FunctionOverride::HookRunPureScriptFunction",
    "HandleOverridenFunction": "FunctionOverride::HandleOverridenFunction",
    "ExecuteChain": "FunctionOverride::ExecuteChain",
    "Override": "FunctionOverride::Override",
    "Clear": "FunctionOverride::Clear",
    "ToLua": "Scripting::ToLua",
    "ApplyOverride": "FunctionOverride::ApplyOverride",
    "ApplyPendingOverrides": "FunctionOverride::ApplyPendingOverrides",
    "TriggerOnUpdate": "Scripting::TriggerOnUpdate",
}
def debug_procedures(pe, pdb, pdb_path, pdbutil, targets):
    """Recover standalone/private procedures and actual inline-site owners.
    Inline sites are NOT promoted to standalone entry points.
    """
    types = TypeLayouts(pdb, pdb_path, pdbutil)
    names = inlinee_names(pdb, types)
    procedures, inline = {k: [] for k in targets}, {k: [] for k in targets}
    current = None
    def keys(name):
        return [key for key, prefix in targets.items()
                if name.startswith(prefix) or name == QUALIFIED[key]]
    for stream, offset, kind, payload in module_records(pdb):
        if current and (current["stream"] != stream or offset >= current["symbolEnd"]):
            current = None
        if kind in (0x110f, 0x1110, 0x1146, 0x1147):
            parent, end, _, size, _, _, _, address, segment = unpack("<IIIIIIIIH", payload, 0)
            name = cv_string(payload, 35)
            current = None
            if not (size and end > offset and 1 <= segment <= len(pe.sections)):
                continue
            sec = pe.sections[segment-1]
            if not sec[5] & 0x20000000 or address >= min(sec[1] or sec[3], sec[3]) or size > sec[3]-address:
                continue
            rva = sec[2]+address
            current = {"name": name, "rva": hex(rva), "size": size,
                       "stream": stream, "symbolOffset": offset, "symbolEnd": end}
            for key in keys(name):
                item = pe.function(segment,address)
                item.update(symbol=name, debugSize=size, evidence="linked_private_procedure")
                if item not in procedures[key]:
                    procedures[key].append(item)
        elif kind in (0x114d, 0x115d) and current:
            _, _, inlinee = unpack("<III", payload, 0)
            name = names.get(inlinee, "")
            for key in keys(name):
                item = {"inlinee": name, "inlineeId": hex(inlinee),
                        "containingProcedure": current.copy(),
                        "inlineSiteRecordOffset": offset,
                        "annotationBytes": len(payload)-(16 if kind == 0x115d else 12)}
                if item not in inline[key]:
                    inline[key].append(item)
    return procedures, inline

def merge_procedures(matches, private):
    """Deduplicate by linked address, retain conflicts rather than guess."""
    for key, items in private.items():
        by_address = {x["rva"]: x for x in matches[key]}
        for item in items:
            if item["rva"] not in by_address:
                by_address[item["rva"]] = item
        matches[key] = sorted(by_address.values(), key=lambda x:int(x["rva"],16))

def compiled_code_evidence(pe, pdb, matches, inline, layouts):
    from capstone import Cs, CS_ARCH_X86, CS_MODE_64, CS_GRP_CALL, CS_GRP_JUMP
    from capstone.x86_const import X86_OP_MEM, X86_OP_IMM, X86_REG_RIP
    cs = Cs(CS_ARCH_X86, CS_MODE_64)
    cs.detail = True
    imports = pe.imports()
    symbols = {}
    for name, section, offset in pdb.public_records(pe):
        if 1 <= section <= len(pe.sections):
            symbols.setdefault(pe.sections[section-1][2]+offset, []).append(name)
    for name, items in matches.items():
        for item in items:
            symbols.setdefault(int(item["rva"],16), []).append(name)
    runtime = {begin:(end,unwind) for begin,end,unwind in struct.iter_unpack("<III", pe.read_rva(*pe.exception_directory))}
    def describe(ins):
        reads,writes = ins.regs_access()
        item = {"rva":hex(ins.address),"bytes":ins.bytes.hex(),
                "instruction":f"{ins.mnemonic} {ins.op_str}",
                "reads":[ins.reg_name(x) for x in reads],"writes":[ins.reg_name(x) for x in writes]}
        if ins.group(CS_GRP_CALL) and ins.operands:
            op = ins.operands[0]
            if op.type == X86_OP_IMM:
                item["targetRva"] = hex(op.imm)
                item["symbols"] = symbols.get(op.imm,[])[:5]
                try:
                    thunk = next(cs.disasm(pe.read_rva(op.imm,15),op.imm),None)
                    if thunk and thunk.mnemonic == "jmp" and thunk.operands and thunk.operands[0].type == X86_OP_MEM and thunk.operands[0].mem.base == X86_REG_RIP:
                        item["import"] = imports.get(thunk.address+thunk.size+thunk.operands[0].mem.disp)
                except ValueError:
                    pass
            elif op.type == X86_OP_MEM and op.mem.base == X86_REG_RIP:
                item["import"] = imports.get(ins.address+ins.size+op.mem.disp)
        return item
    result = {}
    for key in ("HookRunPureScriptFunction","HandleOverridenFunction","ExecuteChain","Override","ApplyOverride","ApplyPendingOverrides","TriggerOnUpdate","Clear"):
        candidates = [(int(x["rva"],16),x["symbol"]) for x in matches[key]]
        candidates += [(int(x["containingProcedure"]["rva"],16),x["containingProcedure"]["name"]) for x in inline[key]]
        entries = {}
        for start,name in candidates:
            if start in entries: continue
            item = {"symbol":name,"rva":hex(start)}
            entries[start]=item
            if start not in runtime:
                item["status"]="NO_EXACT_RUNTIME_EXTENT"
                continue
            end,unwind = runtime[start]
            if end-start > 65536:
                item["status"]="EXTENT_EXCEEDS_DIAGNOSTIC_BOUND"
                continue
            ins = list(cs.disasm(pe.read_rva(start,end-start),start))
            if not ins or ins[-1].address+ins[-1].size != end:
                item["status"]="PARTIAL_DECODE"
                continue
            item.update(status="DECODED_CANDIDATE",extent=[hex(start),hex(end)],unwind=hex(unwind),
                        entry=[describe(x) for x in ins[:45]],
                        calls=[describe(x) for x in ins if x.group(CS_GRP_CALL)])
            # Retain exact instruction evidence of field tests, nearby
            # branch targets, and all actual callback loops. A candidate
            # does not authorize an island or prove scratch register liveness.
            if layouts and key in ("HookRunPureScriptFunction","HandleOverridenFunction"):
                offset = layouts["FunctionOverride::CallChain"]["fields"]["IsEmpty"]["offset"]
                field_hits = []
                for i,x in enumerate(ins):
                    if any(op.type==X86_OP_MEM and op.mem.disp==offset and op.size==1 for op in x.operands):
                        field_hits.append([describe(y) for y in ins[max(0,i-3):i+8]])
                item["isEmptyFieldCandidates"] = field_hits
            if key=="ExecuteChain":
                loops = []
                for i in ins:
                    if i.group(CS_GRP_JUMP) and i.mnemonic!="jmp" and i.operands and i.operands[0].type==X86_OP_IMM and start<=i.operands[0].imm<i.address:
                        body=[x for x in ins if i.operands[0].imm<=x.address<=i.address]
                        if any(x.group(CS_GRP_CALL) for x in body):
                            loops.append({"entry":hex(body[0].address),"backedge":hex(i.address),
                                          "head":[describe(x) for x in body[:20]],
                                          "tail":[describe(x) for x in body[-12:]],
                                          "calls":[describe(x) for x in body if x.group(CS_GRP_CALL)]})
                item["loops"]=loops
            # Complete disassembly is derived evidence, not distributed
            # binaries; retain only bounded targeted code in CI artifact.
            item["instructions"]=[describe(x) for x in ins]
        result[key]=list(entries.values())
    return result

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
    found = stage(report, "privateProceduresAndInlineSites", lambda: debug_procedures(
        pe,pdb,pdb_path,args.pdbutil,targets))
    inline = {k:[] for k in targets}
    if found:
        private, inline = found
        merge_procedures(matches,private)
        report["symbols"]=matches
        report["inlineSites"]=inline
        report["missingOrAmbiguous"]=[k for k,v in matches.items() if len(v)!=1]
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
    code = stage(report,"compiledCodeCandidates",lambda:compiled_code_evidence(pe,pdb,matches,inline,layouts))
    # Resolve exact singleton data and owner embedding even if the old
    # marshalling-branch matcher refuses. This is data layout, not lock proof.
    def independent_owner():
        types=TypeLayouts(pdb,pdb_path,args.pdbutil)
        override=types.named("FunctionOverride")
        lock=types.layout(types.member_index(override["fields"]["m_lock"]))
        slots=set()
        for name,ti,rva,flags in global_data_records(pdb,pe):
            if (name=="s_pOverride" or name.startswith("?s_pOverride@@")) and ti in types.types and types.types[ti][0]==0x1002:
                if types.full_index(types.pointer_target(ti))==int(override["type_index"],16):
                    slots.add(rva)
        require(len(slots)==1,"Exact override singleton data symbol unresolved")
        return owner_layout_proof(pe,pdb,pdb_path,args.pdbutil,layouts,
                {"mutex":lock,"singleton_slot":hex(next(iter(slots)))},verify_stock_constants=False)
    if layouts:
        stage(report,"embeddedOwnerDataOnly",independent_owner)
    branches = stage(report, "preMarshallingEdges", lambda: branch_proof(pe, matches, layouts)) if layouts else None
    if branches:
        locks = stage(report, "sharedDispatchAndClearLock", lambda: lock_proof(
            pe, matches, layouts, branches, pdb, pdb_path, args.pdbutil, clear_site=None,
            functions=("HookRunPureScriptFunction", "HandleOverridenFunction", "Clear")))
        if locks:
            stage(report, "embeddedOwner", lambda: owner_layout_proof(
                pe, pdb, pdb_path, args.pdbutil, layouts, locks, verify_stock_constants=False))
    if all(len(matches[k])==1 for k in ("HookRunPureScriptFunction","HandleOverridenFunction","ExecuteChain","Clear")):
        stage(report, "exceptionPersonalities", lambda: personality_proof(pe, matches, pdb))
    else:
        report["stages"]["exceptionPersonalities"]={"status":"NOT_PROVEN","reason":"Standalone Clear/dispatch symbols missing or ambiguous; inspect inline containing procedures"}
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
    if found:
        for key in targets:
            print("SYMBOL",key,"standalone",json.dumps(matches[key]),"inline owners",
                  json.dumps([x["containingProcedure"] for x in inline[key]][:10]),flush=True)
    if code:
        for key,items in code.items():
            for item in items:
                print("CODE",key,item["rva"],item["status"],item.get("extent"),"unwind",item.get("unwind"),flush=True)
                if key in ("HookRunPureScriptFunction","HandleOverridenFunction"):
                    print("FIELD TESTS",key,json.dumps(item.get("isEmptyFieldCandidates",[])),flush=True)
                if key in ("Override","ApplyPendingOverrides","TriggerOnUpdate","Clear","ApplyOverride"):
                    calls=[x for x in item.get("calls",[]) if x.get("import") or any(y in targets for y in x.get("symbols",[]))]
                    print("REGISTRATION CALLS",key,json.dumps(calls),flush=True)
                if key=="ExecuteChain":
                    for loop in item.get("loops",[]):
                        print("LOOP",loop["entry"],loop["backedge"],json.dumps(loop["head"][:5]),json.dumps(loop["tail"][-5:]),flush=True)
    owner=report["stages"].get("embeddedOwnerDataOnly",{}).get("result")
    if owner:
        print("OWNER DATA",json.dumps({k:v for k,v in owner.items() if k!="lifetime_symbol_evidence"}),flush=True)
    print("READ-ONLY official image evidence; no attachment or profiler ABI authorization", flush=True)

if __name__ == "__main__":
    main()
