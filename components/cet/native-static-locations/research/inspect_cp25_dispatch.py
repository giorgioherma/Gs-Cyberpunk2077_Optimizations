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


def extent_evidence(pe, record, records):
    """Report exact unwind records, including chained parent identity.
    This is metadata inspection, not Windows unwinding/handler equivalence.
    """
    seen, out = set(), []
    while record:
        begin, end, unwind = record
        require(record not in seen and len(out) < 8, "Cyclic or excessive unwind chain")
        seen.add(record)
        require(record in records, "Unwind chain parent not in PE exception directory")
        version_flags, prologue, count, frame = pe.read_rva(unwind, 4)
        version, flags = version_flags & 7, version_flags >> 3
        require(version in (1, 2), "Unknown unwind version")
        tail = unwind + 4 + 2 * ((count + 1) & ~1)
        item = {"extent": [hex(begin), hex(end)], "unwind": hex(unwind),
                "version": version, "flags": flags, "prologue": prologue,
                "frameRegister": frame & 15, "frameOffset": (frame >> 4) * 16,
                "unwindCodes": pe.read_rva(unwind + 4, count * 2).hex()}
        out.append(item)
        if flags & 4:
            require(not flags & 3, "Chained unwind unexpectedly has own handler")
            record = unpack("<III", pe.read_rva(tail, 12), 0)
        else:
            if flags & 3:
                item["handler"] = hex(unpack("<I", pe.read_rva(tail, 4), 0)[0])
                item["handlerData"] = hex(tail + 4)
            record = None
    return out


def instruction_graph(pe, records):
    from capstone import Cs, CS_ARCH_X86, CS_MODE_64
    cs = Cs(CS_ARCH_X86, CS_MODE_64)
    cs.detail = True
    result = {}
    for start, end, unwind in sorted(records):
        require(0 < end-start <= 65536, "Runtime extent outside diagnostic bound")
        decoded = list(cs.disasm(pe.read_rva(start, end-start), start))
        require(decoded and decoded[-1].address+decoded[-1].size == end, "Incomplete runtime extent decode")
        for ins in decoded:
            require(ins.address not in result, "Overlapping runtime extents")
            result[ins.address] = ins
    return cs, result


def direct_successors(ins):
    from capstone import CS_GRP_JUMP, CS_GRP_RET
    from capstone.x86_const import X86_OP_IMM
    if ins.group(CS_GRP_RET):
        return []
    if ins.group(CS_GRP_JUMP):
        require(ins.operands and ins.operands[0].type == X86_OP_IMM,
                f"Indirect branch at {ins.address:#x}")
        target = ins.operands[0].imm
        return [target] if ins.mnemonic == "jmp" else [target, ins.address+ins.size]
    require(ins.mnemonic not in ("int3", "ud2"), f"Trap/padding at {ins.address:#x}")
    return [ins.address+ins.size]


def normal_register_dead(graph, entry, reg, no_rcx_input_calls=()):
    """Bounded normal-edge read-before-overwrite check.
    Calls use Win64 volatile conventions; an indirect operand still reads
    its real register. This does not cover exception-handler state.
    """
    from capstone import CS_GRP_CALL, CS_GRP_RET
    from capstone.x86_const import X86_OP_REG
    aliases = {"rax": {"rax", "eax", "ax", "al", "ah"},
               "rcx": {"rcx", "ecx", "cx", "cl", "ch"},
               "flags": {"rflags", "eflags"}}
    full = {"rax": {"rax", "eax"}, "rcx": {"rcx", "ecx"},
            "flags": {"rflags", "eflags"}}
    pending, seen, kills = [entry], set(), set()
    while pending:
        at = pending.pop()
        if at in seen:
            continue
        seen.add(at)
        require(len(seen) <= 8192 and at in graph, f"Unresolved edge {at:#x} for {reg}")
        ins = graph[at]
        reads, writes = ins.regs_access()
        read = set(ins.reg_name(x) for x in reads) & aliases[reg]
        write = set(ins.reg_name(x) for x in writes) & full[reg]
        # XOR reg,reg zero-idiom has no input dependency on that register.
        if (reg != "flags" and ins.mnemonic == "xor" and len(ins.operands)==2
                and all(o.type==X86_OP_REG for o in ins.operands)
                and ins.operands[0].reg==ins.operands[1].reg
                and ins.reg_name(ins.operands[0].reg) in full[reg]):
            read = set()
        require(not read, f"{reg} read before overwrite at {at:#x}: {ins.mnemonic} {ins.op_str}")
        if ins.group(CS_GRP_CALL):
            from capstone.x86_const import X86_OP_IMM
            no_rcx_input = (ins.operands and ins.operands[0].type==X86_OP_IMM
                            and ins.operands[0].imm in no_rcx_input_calls)
            require(reg != "rcx" or no_rcx_input, f"RCX argument used before overwrite at {at:#x}")
            kills.add(at)
            continue
        if ins.group(CS_GRP_RET):
            require(reg != "rax", f"RAX return used before overwrite at {at:#x}")
            kills.add(at)
            continue
        # A partial flag writer such as INC/DEC does not kill every flag.
        if write and (reg != "flags" or ins.mnemonic in ("cmp", "test", "add", "sub", "xor", "and", "or")):
            kills.add(at)
            continue
        pending.extend(direct_successors(ins))
    return {"visited": len(seen), "overwriteOrExit": [hex(x) for x in sorted(kills)]}


def individual_candidate_evidence(pe, matches):
    """Exact official 1.38.1 replay boundaries and normal scratch liveness.
    No descriptor is installed; skipped stack-object lifetime/EH remain
    separately required. Refuse rather than borrow coordinates for a profiler.
    """
    require(sha(pe.data) == ASI_HASH, "Individual official candidate image mismatch")
    require(len(matches["ExecuteChain"]) == 1, "ExecuteChain ambiguous")
    start = int(matches["ExecuteChain"][0]["rva"], 16)
    records = set(struct.iter_unpack("<III", pe.read_rva(*pe.exception_directory)))
    selected = [x for x in records if x[0] == start]
    require(len(selected) == 1, "ExecuteChain runtime extent ambiguous")
    _, graph = instruction_graph(pe, selected)
    result = {}
    for phase, guard, stock, next_edge in (
        ("Before", 0x11dd30, "4c896da84c8d45a8", 0x11de5f),
        ("After", 0x11e470, "488b442450", 0x11e596)):
        active = guard + len(bytes.fromhex(stock))
        require(pe.read_rva(guard, active-guard).hex() == stock, phase + " stock replay mismatch")
        require(guard in graph and active in graph and next_edge in graph, phase + " boundary missing")
        require(graph[next_edge].bytes.hex() == "4983c608", phase + " iterator advance changed")
        item = {"guard": hex(guard), "stock": stock, "active": hex(active), "next": hex(next_edge),
                "unwind": extent_evidence(pe, selected[0], records), "stages": {}}
        result[phase] = item
        # Only the existing instruction boundary and normal scratch proof;
        # flags on both edges, RCX on both, RAX restored by After replay.
        for edge, regs in ((active, ("rcx", "flags", "rax") if phase=="Before" else ("rcx", "flags")),
                           (next_edge, ("rax", "rcx", "flags"))):
            for reg in regs:
                stage(item, hex(edge)+"-"+reg, lambda edge=edge, reg=reg: normal_register_dead(graph, edge, reg))
        for ins in graph.values():
            if ins.address >= guard and ins.address < active:
                continue
            try:
                successors = direct_successors(ins)
            except ValueError:
                continue
            require(not any(guard < x < active for x in successors),
                    phase + " incoming branch into replay span")
    return result



def compiled_cold_frame_evidence(pe, obj, profiled):
    """Actual linked code evidence: first argument save, stable direct
    stack slot, iterator and protected-call return sites. No guessed
    PDB type, no EH cleanup or arbitrary callee alias claim.
    """
    from capstone import CS_AC_WRITE, CS_GRP_CALL, CS_GRP_JUMP
    from capstone.x86_const import X86_OP_MEM, X86_OP_REG, X86_OP_IMM, X86_REG_RSP, X86_REG_RBP
    start, end = [int(x, 16) for x in obj["extent"]]
    record = (start, end, int(obj["unwind"],16))
    _, graph = instruction_graph(pe,[record])
    ordered = list(graph.values())
    iterator = "r12" if profiled else "r14"
    phases = (("Before",0x123518,0x1237e9,0x18),("After",0x123e91,0x124163,0x38)) if profiled else (
              ("Before",0x11dd30,0x11de5f,0x18),("After",0x11e470,0x11e596,0x38))
    expected_base, expected_disp = ("rsp",0x68) if profiled else ("rbp",-0x68)
    out={"frame":[hex(start),hex(end)],"unwind":obj["unwind"],"stages":{}}
    # Derive the frame alias from the actual prologue rather than
    # assuming the frame-register nibble in UNWIND_INFO identifies RBP.
    sp,bp=0,None
    aliases={"rcx"}
    saved=[]
    prefix=[]
    def parent(name):
        for r, group in {
            "rax":("rax","eax","ax","al","ah"),"rbx":("rbx","ebx","bx","bl","bh"),
            "rcx":("rcx","ecx","cx","cl","ch"),"rdx":("rdx","edx","dx","dl","dh"),
            "rsi":("rsi","esi","si","sil"),"rdi":("rdi","edi","di","dil"),
            "rbp":("rbp","ebp","bp","bpl"),"rsp":("rsp","esp","sp","spl")}.items():
            if name in group:return r
        for i in range(8,16):
            if name in (f"r{i}",f"r{i}d",f"r{i}w",f"r{i}b"):return f"r{i}"
        return name
    def absolute_slot(ins, op, sp, bp):
        if op.type!=X86_OP_MEM or op.mem.index:return None
        name=ins.reg_name(op.mem.base)
        if name=="rsp":return sp+op.mem.disp
        if name=="rbp" and bp is not None:return bp+op.mem.disp
        return None
    def prefix_proof():
        nonlocal sp,bp,aliases
        for ins in ordered[:100]:
            if ins.group(CS_GRP_JUMP):break
            prefix.append({"rva":hex(ins.address),"instruction":ins.mnemonic+" "+ins.op_str})
            ops=ins.operands
            old=set(aliases)
            writes={parent(ins.reg_name(x)) for x in ins.regs_access()[1]}
            aliases-=writes
            if ins.mnemonic=="push":
                sp-=8
            elif ins.mnemonic=="sub" and len(ops)==2 and ops[0].type==X86_OP_REG and ins.reg_name(ops[0].reg)=="rsp":
                require(ops[1].type==X86_OP_IMM,"unresolved dynamic ExecuteChain frame")
                sp-=ops[1].imm
            elif ins.mnemonic=="lea" and len(ops)==2 and ops[0].type==X86_OP_REG and ins.reg_name(ops[0].reg)=="rbp":
                bp=absolute_slot(ins,ops[1],sp,bp)
                require(bp is not None,"unresolved RBP frame origin")
            else:
                require("rsp" not in writes or ins.group(CS_GRP_CALL),"unexpected stack change in prologue")
                require("rbp" not in writes,"unexpected RBP change in prologue")
            if ins.group(CS_GRP_CALL):
                aliases-={"rax","rcx","rdx","r8","r9","r10","r11"}
            if ins.mnemonic=="mov" and len(ops)==2 and ops[1].type==X86_OP_REG and ins.reg_name(ops[1].reg) in old:
                dst=ops[0]
                if dst.type==X86_OP_REG and dst.size==8:
                    aliases.add(ins.reg_name(dst.reg))
                elif dst.type==X86_OP_MEM and dst.size==8:
                    slot=absolute_slot(ins,dst,sp,bp)
                    if slot is not None:saved.append((ins.address,slot,ins.op_str))
        require(bp is not None,"RBP frame alias unavailable")
        target=sp+expected_disp if expected_base=="rsp" else bp+expected_disp
        out["frameBaseDelta"]=bp-sp
        out["firstArgumentSaves"]=[{"rva":hex(at),"rspOffset":hex(slot-sp),"instruction":op} for at,slot,op in saved]
        witnesses=[x for x in saved if x[1]==target]
        require(len(witnesses)==1,"candidate slot is not uniquely the original RCX chain argument")
        return {"save":hex(witnesses[0][0]),"rspOffset":hex(target-sp),"slot":expected_base+":"+hex(expected_disp)}
    origin=stage(out,"chainArgumentOrigin",prefix_proof)
    out["entry"]=prefix
    out["phases"]={}
    for phase,guard,advance,member in phases:
        item={"guard":hex(guard),"advance":hex(advance),"stages":{}}
        out["phases"][phase]=item
        require(guard in graph and advance in graph,"phase instruction boundary missing")
        body=[x for x in ordered if guard<=x.address<advance]
        prior=[x for x in ordered if x.address<guard][-45:]
        item["iteratorCandidates"]=[{"rva":hex(x.address),"instruction":x.mnemonic+" "+x.op_str}
            for x in prior if iterator in {parent(x.reg_name(v)) for v in x.regs_access()[1]} or
            any(o.type==X86_OP_MEM and o.mem.disp in (member,member+8) for o in x.operands)]
        calls=[x for x in obj["calls"] if guard<=int(x["rva"],16)<advance and
               any("protected_function" in n for n in x.get("symbols",[]))]
        item["protectedCalls"]=calls
        def phase_proof():
            require(calls and len(calls)==(2 if profiled else 1),"protected callback count changed")
            returns=[]
            for call in calls:
                addr=int(call["rva"],16)
                ins=graph[addr]
                require(ins.group(CS_GRP_CALL) and ins.operands[0].type==X86_OP_IMM,"unproven protected call boundary")
                # Find the nearest RCX assignment, not a stale earlier
                # Context from an unrelated callback path.
                before=[x for x in body if x.address<addr]
                source=next((x for x in reversed(before) if "rcx" in {parent(x.reg_name(v)) for v in x.regs_access()[1]} or x.group(CS_GRP_CALL)),None)
                require(source is not None and source.bytes.hex()==("498b0c24" if profiled else "498b0e"),
                        "protected callback RCX not proven from R14 iterator")
                returns.append(hex(ins.address+ins.size))
            require(graph[advance].bytes.hex()==("4983c408" if profiled else "4983c608"),"iterator stride changed")
            for x in body:
                writes={parent(x.reg_name(v)) for v in x.regs_access()[1]}
                if x.group(CS_GRP_CALL):writes.discard("rsp")
                require(not writes & {iterator,"rsp","rbp"},f"phase frame/iterator clobber at {x.address:#x}")
            return {"returns":returns,"iterator":iterator,"stride":8,
                    "scope":"compiled direct invocation boundaries and stable nonvolatile loop registers"}
        stage(item,"protectedInvocation",phase_proof)
        def slot_proof():
            require(origin is not None,"chain argument origin unproven")
            target=sp+int(origin["rspOffset"],16)
            save=int(origin["save"],16)
            # Inspect every decoded direct stack write from original
            # first-argument save through this loop, including earlier
            # branches. This intentionally refuses ambiguous aliases.
            conflicts=[]
            for x in ordered:
                if not save<x.address<advance:continue
                for op in x.operands:
                    slot=absolute_slot(x,op,sp,bp)
                    if slot is None:continue
                    if op.access & CS_AC_WRITE and slot<target+8 and target<slot+op.size:
                        conflicts.append({"rva":hex(x.address),"instruction":x.mnemonic+" "+x.op_str})
                    elif x.mnemonic=="lea" and target<=slot<target+8:
                        conflicts.append({"rva":hex(x.address),"instruction":x.mnemonic+" "+x.op_str,"addressTaken":True})
            item["slotConflicts"]=conflicts
            require(not conflicts,"original chain slot may be overwritten or exposed")
            return "NO_DIRECT_STACK_ALIAS_WRITE_OR_ADDRESS_TAKEN"
        stage(item,"chainSlotStability",slot_proof)
    if profiled:
        getter=0xaeaa0
        records=set(struct.iter_unpack("<III",pe.read_rva(*pe.exception_directory)))
        selected=[x for x in records if x[0]==getter]
        def getter_proof():
            require(len(selected)==1,"getter runtime extent unresolved")
            _, getter_graph=instruction_graph(pe,selected)
            return {"extent":extent_evidence(pe,selected[0],records),
                    "registerInputs":{reg:normal_register_dead(getter_graph,getter,reg) for reg in ("rax","rcx","flags")}}
        getter_inputs=stage(out,"getterScratchInputs",getter_proof)
        for phase,guard,advance,member in phases:
            item=out["phases"][phase]
            def edges(guard=guard,advance=advance):
                require(graph[guard].group(CS_GRP_CALL) and graph[guard].operands[0].imm==getter,"getter target changed")
                require(getter_inputs is not None,"getter scratch inputs not independently proven")
                return {"activeFlags":normal_register_dead(graph,guard+5,"flags"),
                        "skip":{reg:normal_register_dead(graph,advance,reg,(getter,)) for reg in ("rax","rcx","flags")}}
            stage(item,"getterNormalEdges",edges)
    return out



# The same exact import and normal-path lock proof is used for both
# dispatcher and Clear sites. No additional runtime lock is introduced.
NORETURN_IMPORTS = {
    "MSVCP140.dll!?_Throw_Cpp_error@std@@YAXH@Z",
    "MSVCP140.dll!?_Xbad_function_call@std@@YAXXZ",
    # Exact import reached by both compiled vector::_Xlength helper bodies
    # (47253319966: official 0x196a0, profiler 0xe3b0).
    # microsoft/STL stl/src/xthrow.cpp defines it as [[noreturn]].
    "MSVCP140.dll!?_Xlength_error@std@@YAXPEBD@Z",
}

def imported_call(pe, cs, imports, ins):
    from capstone import CS_GRP_CALL
    from capstone.x86_const import X86_OP_MEM, X86_OP_IMM, X86_REG_RIP
    if not ins.group(CS_GRP_CALL) or not ins.operands:
        return None
    op=ins.operands[0]
    if op.type==X86_OP_IMM:
        try:
            thunk=next(cs.disasm(pe.read_rva(op.imm,15),op.imm),None)
        except ValueError:
            return None
        if not thunk or thunk.mnemonic!="jmp" or not thunk.operands:
            return None
        ins=thunk
        op=ins.operands[0]
    if op.type==X86_OP_MEM and op.mem.base==X86_REG_RIP:
        return imports.get(ins.address+ins.size+op.mem.disp)
    return None

def exact_lock_argument(ordered, acquire, slot, field):
    from capstone import CS_GRP_CALL, CS_GRP_JUMP
    from capstone.x86_const import X86_OP_REG, X86_OP_MEM, X86_OP_IMM, X86_REG_RIP
    reg,offset="rcx",0
    witness=[]
    null_exits=[]
    index=ordered.index(acquire)
    expected_next=acquire.address
    for ins in reversed(ordered[max(0,index-48):index]):
        require(ins.address+ins.size==expected_next,"Lock origin crosses extent gap")
        expected_next=ins.address
        require(not ins.group(CS_GRP_CALL),f"Lock origin crosses call at {ins.address:#x}")
        if ins.group(CS_GRP_JUMP):
            # Real dispatcher singleton-null check. Permit ONLY the
            # forward exit from the acquisition slice, with exact preceding
            # TEST of the tracked register. No branch into the interior.
            pos=ordered.index(ins)
            prior=ordered[pos-1] if pos else None
            require(ins.mnemonic=="je" and ins.operands and ins.operands[0].type==X86_OP_IMM
                    and ins.operands[0].imm>acquire.address and prior is not None
                    and prior.address+prior.size==ins.address and prior.mnemonic=="test"
                    and len(prior.operands)==2 and all(o.type==X86_OP_REG and ins.reg_name(o.reg)==reg
                                                       for o in prior.operands),
                    f"Lock origin crosses unproven control flow at {ins.address:#x}")
            null_exits.append({"branch":hex(ins.address),"target":hex(ins.operands[0].imm)})
            continue
        if reg not in {ins.reg_name(x) for x in ins.regs_access()[1]}:
            continue
        require(len(ins.operands)==2 and ins.operands[0].type==X86_OP_REG
                and ins.reg_name(ins.operands[0].reg)==reg,"Unknown lock argument write")
        src=ins.operands[1]
        witness.append(hex(ins.address))
        if ins.mnemonic=="mov" and src.type==X86_OP_REG:
            reg=ins.reg_name(src.reg)
        elif ins.mnemonic=="lea" and src.type==X86_OP_MEM and not src.mem.index:
            offset+=src.mem.disp
            reg=ins.reg_name(src.mem.base)
        elif ins.mnemonic=="add" and src.type==X86_OP_IMM:
            offset+=src.imm
        elif ins.mnemonic=="mov" and src.type==X86_OP_MEM and src.mem.base==X86_REG_RIP and not src.mem.index:
            require(ins.address+ins.size+src.mem.disp==slot and offset==field,
                    "Lock is not exact override singleton member")
            first=ins.address
            require(not any(x.group(CS_GRP_JUMP) and x.operands and x.operands[0].type==X86_OP_IMM
                            and first<x.operands[0].imm<=acquire.address for x in ordered),
                    "Control flow can bypass lock origin")
            if null_exits:
                require(not any(x.group(CS_GRP_JUMP) and
                                (not x.operands or x.operands[0].type!=X86_OP_IMM) for x in ordered),
                        "Indirect branch prevents proving singleton-null exit cannot reenter acquisition interior")
                require(all(int(x["target"],16)>acquire.address for x in null_exits),
                        "Null exit enters acquisition interior")
            return {"singleton":hex(slot),"memberOffset":field,"witness":witness,
                    "forwardNullExits":null_exits}
        else:
            raise ValueError(f"Unproven lock argument write at {ins.address:#x}")
    raise ValueError("Lock origin not resolved in bounded straight-line slice")

def terminal_trap_predecessors(pe,cs,imports,records,graph):
    """Prove only actual non-returning predecessor calls. Unknown trap,
    unknown import, return, indirect jump or unbounded body refuses.
    Windows INT 29h is the documented noncontinuable fast-fail mechanism;
    a generic INT3/UD2 is not treated as an ordinary terminal edge.
    """
    from capstone import CS_GRP_CALL, CS_GRP_JUMP, CS_GRP_RET
    from capstone.x86_const import X86_OP_IMM
    noreturn=NORETURN_IMPORTS | {
        "VCRUNTIME140.dll!_CxxThrowException",
        "api-ms-win-crt-runtime-l1-1-0.dll!_invalid_parameter_noinfo_noreturn",
        "api-ms-win-crt-runtime-l1-1-0.dll!_invoke_watson",
        "api-ms-win-crt-runtime-l1-1-0.dll!abort",
        "api-ms-win-crt-runtime-l1-1-0.dll!terminate",
    }
    by_start={x[0]:x for x in records}
    cache={}
    refusals={}
    visiting=set()
    def direct_target(ins):
        return ins.operands[0].imm if ins.operands and ins.operands[0].type==X86_OP_IMM else None
    def call_certificate(ins,body,depth):
        imported=imported_call(pe,cs,imports,ins)
        if imported in noreturn:
            return {"import":imported}
        target=direct_target(ins)
        if target is not None:
            return function_certificate(target,depth+1)
        return None
    def function_certificate(target,depth):
        if target in cache:return cache[target]
        if depth>4 or target in visiting:
            refusals[target]="recursion/analysis bound"
            return None
        if target not in by_start:
            refusals[target]="no exact runtime-function start"
            return None
        record=by_start[target]
        if record[1]-record[0]>8192:
            refusals[target]="runtime extent exceeds diagnostic bound"
            return None
        visiting.add(target)
        try:
            _,body=instruction_graph(pe,[record])
            todo,seen,terminal=[target],set(),[]
            while todo:
                at=todo.pop()
                if at in seen:continue
                seen.add(at)
                if len(seen)>1024 or at not in body:
                    refusals[target]=f"missing/unbounded edge at {at:#x}"
                    return None
                ins=body[at]
                if ins.group(CS_GRP_RET) or ins.mnemonic in ("int3","ud2"):
                    refusals[target]=f"unproven terminal instruction {ins.mnemonic} at {at:#x}"
                    return None
                if ins.mnemonic=="int" and ins.operands and ins.operands[0].type==X86_OP_IMM and ins.operands[0].imm==0x29:
                    terminal.append({"rva":hex(at),"fastFail":"INT 29h"});continue
                if ins.group(CS_GRP_CALL):
                    imported=imported_call(pe,cs,imports,ins)
                    following=body.get(at+ins.size)
                    proof={"import":imported} if imported in noreturn else None
                    if proof is None and (following is None or following.mnemonic in ("int3","ud2")):
                        proof=call_certificate(ins,body,depth)
                    if proof is not None:
                        terminal.append({"rva":hex(at),"proof":proof});continue
                if ins.mnemonic=="jmp" and direct_target(ins) not in body:
                    dest=direct_target(ins)
                    proof=function_certificate(dest,depth+1) if dest is not None else None
                    if proof is None:
                        refusals[target]=f"unproven tail at {at:#x}: {ins.op_str}"
                        return None
                    terminal.append({"rva":hex(at),"tail":proof});continue
                todo.extend(direct_successors(ins))
            if terminal:
                value={"function":hex(target),"visited":len(seen),"terminal":terminal}
                cache[target]=value
                return value
            refusals[target]="no proven terminal path"
            return None
        except (ValueError,KeyError,IndexError,struct.error) as exc:
            refusals[target]=str(exc)
            return None
        finally:
            visiting.remove(target)
    def describe_target(target,depth=0,seen=None):
        # Discovery only: exact bytes/decoded helper entry, known runtime
        # extent, actual imported calls and proof refusal. No authorization.
        if target is None or depth>2:return None
        seen=set() if seen is None else seen
        if target in seen:return {"rva":hex(target),"repeated":True}
        seen.add(target)
        record=by_start.get(target)
        try:
            length=min(record[1]-target,512) if record else 64
            decoded=list(cs.disasm(pe.read_rva(target,length),target))[:32]
            entry=[]
            children=[]
            for ins in decoded:
                desc={"rva":hex(ins.address),"bytes":ins.bytes.hex(),"instruction":ins.mnemonic+" "+ins.op_str}
                if ins.group(CS_GRP_CALL):
                    desc["import"]=imported_call(pe,cs,imports,ins)
                    dest=direct_target(ins)
                    if dest in refusals and depth<2:
                        children.append(describe_target(dest,depth+1,seen))
                if ins.mnemonic=="jmp" and direct_target(ins) is not None and depth<2:
                    children.append(describe_target(direct_target(ins),depth+1,seen))
                entry.append(desc)
                if ins.group(CS_GRP_RET) or ins.mnemonic in ("int3","ud2"):break
            return {"rva":hex(target),"runtime":list(map(hex,record)) if record else None,
                    "refusal":refusals.get(target),"entry":entry,"children":children}
        except (ValueError,KeyError,IndexError,struct.error) as exc:
            return {"rva":hex(target),"refusal":str(exc)}
    result,diagnostics={},[]
    ordered=list(graph.values())
    for i,ins in enumerate(ordered):
        if ins.mnemonic not in ("int3","ud2"):continue
        prior=ordered[i-1] if i else None
        if prior is None or prior.address+prior.size!=ins.address or not prior.group(CS_GRP_CALL):continue
        imported=imported_call(pe,cs,imports,prior)
        proof=call_certificate(prior,graph,0)
        item={"trap":hex(ins.address),"precedingCall":hex(prior.address),"instruction":prior.mnemonic+" "+prior.op_str,
              "import":imported,"proof":proof}
        if proof is not None:result[prior.address]=proof
        else:item["unresolvedHelper"]=describe_target(direct_target(prior))
        diagnostics.append(item)
    return result,diagnostics

def normal_locked_paths(graph,calls,start,patch,mode,verified_acquire=None,terminal_calls=()):
    todo,seen,arrivals=[(start,False)],set(),set()
    acquire="KERNEL32.dll!AcquireSRWLock"+mode
    release="KERNEL32.dll!ReleaseSRWLock"+mode
    while todo:
        address,held=todo.pop()
        if (address,held) in seen:continue
        seen.add((address,held))
        require(len(seen)<=16384 and address in graph,f"Unresolved normal lock edge {address:#x}")
        if address==patch:
            arrivals.add(held)
            continue
        ins=graph[address]
        if calls.get(address) in NORETURN_IMPORTS or address in terminal_calls:
            continue
        if calls.get(address)==acquire:
            # Only the independently traced acquisition can authorize
            # the specific owner lease. Other locks cannot grant it.
            held=held or verified_acquire is None or address==verified_acquire
        elif calls.get(address)==release:
            held=False
        todo.extend((x,held) for x in direct_successors(ins))
    require(arrivals=={True},f"Site {patch:#x} not dominated by {mode} lock: {arrivals}")
    return {"normalArrivalsHeld":True,"visited":len(seen)}

def aggregate_dispatch_candidates(pe,code,layouts,owner_data,profiled):
    from capstone import CS_GRP_CALL, CS_GRP_JUMP
    from capstone.x86_const import X86_OP_IMM
    require(layouts and owner_data,"Matched compiled owner layout unavailable")
    fields=layouts["FunctionOverride::CallChain"]["fields"]
    require(fields["IsEmpty"]["offset"]==112 and fields["CollectGarbage"]["offset"]==113,
            "CallChain flag layout differs")
    member=layouts["CallbackVectorMembership"]
    require(member["element_stride"]==8 and member["context_pointer_offset"]==0 and
            member["chain_relative"]["Before"]=={"_Myfirst":24,"_Mylast":32,"_Myend":40} and
            member["chain_relative"]["After"]=={"_Myfirst":56,"_Mylast":64,"_Myend":72} and
            member["chain_relative"]["Overrides"]=={"_Myfirst":88,"_Mylast":96,"_Myend":104},
            "Compiled callback membership differs")
    field=layouts["FunctionOverride"]["fields"]["m_lock"]["offset"]
    slot=int(owner_data["singleton_slot"],16)
    records=set(struct.iter_unpack("<III",pe.read_rva(*pe.exception_directory)))
    imports=pe.imports()
    execute=int(code["ExecuteChain"][0]["rva"],16)
    specs=(("HookRunPureScriptFunction",0x122037,"488945e8"),("HandleOverridenFunction",0x122916,"48894500")) if profiled else (
           ("HookRunPureScriptFunction",0x11c97d,"488945d8"),("HandleOverridenFunction",0x11d238,"48894500"))
    result={}
    for name,guard,saved_bytes in specs:
        item={"stages":{}}
        result[name]=item
        def proof():
            require(len(code[name])==1,"Dispatch extent ambiguous")
            obj=code[name][0]
            start,end=map(lambda x:int(x,16),obj["extent"])
            rec=(start,end,int(obj["unwind"],16))
            require(rec in records,"Dispatch runtime extent absent")
            cs,graph=instruction_graph(pe,[rec])
            ordered=list(graph.values())
            require(guard in graph and graph[guard].bytes.hex()=="807b7800","Node-relative empty compare differs")
            require(pe.read_rva(guard-8,8).hex()=="488d4308"+saved_bytes,"Canonical saved chain witness differs")
            branch=graph[guard+4]
            require(branch.mnemonic=="jne" and branch.size==6 and branch.operands[0].type==X86_OP_IMM,"Stock empty edge differs")
            active=guard+10
            empty=branch.operands[0].imm
            require(active in graph and empty in graph,"Dispatch successor absent")
            require(not any(x.group(CS_GRP_JUMP) and x.operands and x.operands[0].type==X86_OP_IMM
                            and guard<x.operands[0].imm<active for x in ordered if not guard<=x.address<active),
                    "Incoming branch into aggregate span")
            calls={x.address:imported_call(pe,cs,imports,x) for x in ordered if x.group(CS_GRP_CALL)}
            invokes=[x for x in ordered if x.group(CS_GRP_CALL) and x.operands and
                     x.operands[0].type==X86_OP_IMM and x.operands[0].imm==execute]
            require(len(invokes)==1 and invokes[0].size==5,"ExecuteChain callsite not unique")
            call=invokes[0]
            item.update(guard=hex(guard),active=hex(active),empty=hex(empty),stock=pe.read_rva(guard,10).hex(),
                        executeCall=hex(call.address),callStock=call.bytes.hex(),unwind=extent_evidence(pe,rec,records),
                        activeHead=[{"rva":hex(x.address),"instruction":x.mnemonic+" "+x.op_str}
                                    for x in ordered if active<=x.address<active+60],
                        emptyHead=[{"rva":hex(x.address),"instruction":x.mnemonic+" "+x.op_str}
                                    for x in ordered if empty<=x.address<empty+80])
            acquires=[x for x in ordered if calls.get(x.address)=="KERNEL32.dll!AcquireSRWLockShared" and x.address<guard]
            require(len(acquires)==1,"Shared dispatcher acquire not unique")
            acquire=acquires[0]
            item["acquire"]=hex(acquire.address)
            item["acquireContext"]=[{"rva":hex(x.address),"instruction":x.mnemonic+" "+x.op_str}
                                    for x in ordered[max(0,ordered.index(acquire)-18):ordered.index(acquire)+2]]
            terminal,diagnostics=terminal_trap_predecessors(pe,cs,imports,records,graph)
            # Enrich unresolved callee evidence with the actual retained
            # linked symbol, if available. A symbol alone does not prove
            # a non-returning body.
            linked={x["rva"]:x for x in obj.get("calls",[])}
            for diagnostic in diagnostics:
                diagnostic["linkedCall"]=linked.get(diagnostic["precedingCall"])
            item["trapPredecessors"]=diagnostics
            stage(item,"lockArgument",lambda:exact_lock_argument(ordered,acquire,slot,field))
            stage(item,"guardLockedPaths",lambda:normal_locked_paths(graph,calls,start,guard,"Shared",acquire.address,terminal))
            stage(item,"executeLockedPaths",lambda:normal_locked_paths(graph,calls,start,call.address,"Shared",acquire.address,terminal))
            return "CANDIDATE_EVIDENCE_ONLY"
        stage(item,"compiledCandidate",proof)
    return result

def require_aggregate_lock_contract(report):
    """The established exact-image normal-edge contract must not silently
    regress into diagnostic-only GREEN. Other admission gates stay separate.
    """
    proof=report["stages"].get("aggregateDispatchCandidates",{})
    require(proof.get("status")=="EVIDENCE",
            "Aggregate shared-lock evidence missing: "+str(proof.get("reason")))
    result=proof["result"]
    require(set(result)=={"HookRunPureScriptFunction","HandleOverridenFunction"},
            "Aggregate dispatcher coverage differs")
    for name,item in result.items():
        for key in ("compiledCandidate","lockArgument","guardLockedPaths","executeLockedPaths"):
            state=item["stages"].get(key,{})
            require(state.get("status")=="EVIDENCE",
                    f"{name} {key}: {state.get('reason','missing evidence')}")
    print("MANDATORY aggregate shared-lock origin and normal arrival contracts PASS",flush=True)

def clear_inline_candidates(pe, pdb, inline, layouts, owner_data):
    """Derive both inlined Clear candidates independently from linked PDB
    owners. A split runtime extent is never replaced with a guessed range.
    """
    from capstone import CS_GRP_CALL, CS_GRP_JUMP
    from capstone.x86_const import X86_OP_REG, X86_OP_MEM, X86_OP_IMM, X86_REG_RIP
    require(layouts and owner_data, "Clear owner layout unavailable")
    field = layouts["FunctionOverride"]["fields"]["m_lock"]["offset"]
    slot = int(owner_data["singleton_slot"], 16)
    records = set(struct.iter_unpack("<III", pe.read_rva(*pe.exception_directory)))
    imports = pe.imports()
    owners = {x["containingProcedure"]["rva"]: x["containingProcedure"] for x in inline["Clear"]}
    require(len(owners) == 2, "Expected two actual linked Clear inline owners")
    result = {}
    for key, proc in owners.items():
        item = {"owner": proc["name"], "stages": {}}
        result[key] = item

        def proof():
            start, end = int(key, 16), int(key, 16)+proc["size"]
            selected = sorted(x for x in records if start <= x[0] < end and x[1] <= end)
            require(selected and selected[0][0] == start, "No linked primary runtime extent")
            cs, graph = instruction_graph(pe, selected)
            ordered = list(graph.values())
            item["runtimeExtents"] = [extent_evidence(pe, x, records) for x in selected]

            calls={x.address:imported_call(pe,cs,imports,x) for x in ordered if x.group(CS_GRP_CALL)}
            acquires = [x for x in ordered if calls.get(x.address) == "KERNEL32.dll!AcquireSRWLockExclusive"]
            require(len(acquires)==1, "Clear exclusive acquisition not unique")
            acquire = acquires[0]
            patch = acquire.address + acquire.size
            item["acquire"], item["patchCandidate"] = hex(acquire.address), hex(patch)
            item["acquireContext"] = [
                {"rva": hex(x.address), "instruction": x.mnemonic+" "+x.op_str}
                for x in ordered[max(0, ordered.index(acquire)-24):ordered.index(acquire)+8]]
            # Candidate replay bytes are whole non-relative ordinary moves
            # or address calculations. No control transfer or frame change.
            span, at = [], patch
            while at-patch < 5:
                require(at in graph, "Clear candidate crosses missing extent")
                ins = graph[at]
                span.append(ins)
                at += ins.size
            item["stockCandidate"] = pe.read_rva(patch, at-patch).hex()
            item["resumeCandidate"] = hex(at)
            containing = [x for x in selected if x[0]<=patch and at<=x[1]]
            require(len(containing)==1, "Clear span crosses runtime extents")
            item["candidateUnwind"] = extent_evidence(pe, containing[0], records)

            def span_proof():
                require(at-patch<=11, "Clear span exceeds existing transaction capacity")
                for ins in span:
                    require(ins.mnemonic in ("mov","lea","nop","movaps","movups","movdqa","movdqu"),
                            f"Unsupported Clear replay instruction {ins.mnemonic} at {ins.address:#x}")
                    require(not any(o.type==X86_OP_MEM and o.mem.base==X86_REG_RIP for o in ins.operands),
                            "RIP-relative Clear replay")
                    writes = {ins.reg_name(x) for x in ins.regs_access()[1]}
                    require(not writes & {"rsp","esp","rbp","ebp","rflags","eflags"}, "Clear replay changes frame/flags")
                for ins in ordered:
                    if patch<=ins.address<at:
                        continue
                    if ins.group(CS_GRP_JUMP) and ins.operands and ins.operands[0].type==X86_OP_IMM:
                        require(not patch<ins.operands[0].imm<at, "Incoming branch into Clear span")
                return "WHOLE_POSITION_INDEPENDENT_INSTRUCTIONS"
            stage(item, "stockReplay", span_proof)

            stage(item,"lockArgument",lambda:exact_lock_argument(ordered,acquire,slot,field))
            stage(item,"normalLockedPaths",lambda:normal_locked_paths(graph,calls,start,patch,"Exclusive",acquire.address))
            return "CANDIDATE_EVIDENCE_ONLY"
        stage(item, "compiledCandidate", proof)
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
    if code and layouts:
        stage(report,"aggregateDispatchCandidates",lambda:aggregate_dispatch_candidates(
            pe,code,layouts,report["stages"].get("embeddedOwnerDataOnly",{}).get("result"),False))
    if code and len(code["ExecuteChain"])==1:
        stage(report,"compiledColdInvocation",lambda:compiled_cold_frame_evidence(pe,code["ExecuteChain"][0],False))
    stage(report, "individualNormalEdgeCandidates", lambda: individual_candidate_evidence(pe, matches))
    stage(report, "inlineClearCandidates", lambda: clear_inline_candidates(
        pe, pdb, inline, layouts, report["stages"].get("embeddedOwnerDataOnly", {}).get("result")))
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
    for name in ("individualNormalEdgeCandidates", "inlineClearCandidates", "compiledColdInvocation", "aggregateDispatchCandidates"):
        candidate = report["stages"].get(name, {}).get("result")
        if candidate:
            print("CANDIDATE", name, json.dumps(candidate), flush=True)
    require_aggregate_lock_contract(report)
    print("READ-ONLY official image evidence; no attachment or profiler ABI authorization", flush=True)

if __name__ == "__main__":
    main()
