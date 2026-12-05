"""Bulk stock compatibility only. No generator, mod execution or release admission."""
from collections import Counter
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path
import hashlib
import importlib.util
import json
import os
import re
import shutil
import subprocess
import tempfile

ROOT = Path(__file__).resolve().parents[2]
LUA = Path("bin/x64/plugins/cyber_engine_tweaks/mods")
RED = Path("r6/scripts")
EXT = Path("red4ext/plugins")

def require(ok, code):
    if not ok:
        raise RuntimeError(code)

def norm(s):
    return "".join(c for c in s.casefold() if c.isalnum())

def id_for(s):
    return hashlib.sha256(s.encode("utf-8")).hexdigest()[:16]

def inventory():
    spec = importlib.util.spec_from_file_location("release_audit", ROOT/"scripts/cp25/audit-mod-release-candidates.py")
    audit = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(audit)
    return audit.inventory()

# Existing generator owner aliases only. Association is not identity proof.
RED_ALIASES = {
    "dvcore-footsteps": ["DVCore"],
    "digitalvixen-ui-dormancy": ["DVCore"],
    "hologirl-material-event": ["HQ_HoloGirl"],
    "pass5-holotravel-material": ["HQ_HoloTravel"],
    "pass6-virtual-atelier-pacing": ["VirtualAtelierDelivery"],
    "apartment-choice-input-gate": ["gt_8ug_apt"],
    "pass8-chipware-throughput": ["zzy_bChipwareExpansion"],
    "pass8-chipware-combat-cache": ["zzy_bChipwareExpansion"],
    "chipware-perk-result-memo": ["zzy_bChipwareExpansion"],
    "disable-position-tracing": ["DisablePositionReveal"],
    "trigger-mode-literal-tags": ["TriggerModeControl"],
    "pass7-chase-frame-floor": ["NightCityRemembers","StealthRunner","RunningMan",
        "LizziesBDs","ReinforcementsSystem","zzy_bChipwareExpansion","ChipwareExpansion"],
}

def matches(rules, domain, names):
    keys = {norm(n) for n in names}
    return sorted({r["id"] for r in rules if r["domain"] == domain and
        keys.intersection(norm(h) for h in r["hints"] +
            (RED_ALIASES.get(r["id"], []) if domain == "REDscript" else []))})

def files(root, suffix):
    if not root.is_dir():
        return []
    found=sorted(p for p in root.rglob("*") if p.is_file() and p.suffix.casefold()==suffix)
    require(not any(p.is_symlink() for p in found),"STOCK_SOURCE_SYMLINK")
    return found

def groups(root, batch):
    # A flattened source collection cannot establish archive ownership.
    for domain, rel, suffix in (("REDscript",RED,".reds"),("CET",LUA,".lua")):
        parent=root/rel
        if not parent.is_dir():
            continue
        for child in sorted(parent.iterdir(),key=lambda p:p.name.casefold()):
            fs=files(child,suffix) if child.is_dir() else (
                [child] if child.is_file() and child.suffix.casefold()==suffix else [])
            if not fs:
                continue
            name=child.name if child.is_dir() else child.stem
            yield {"kind":"source_group","batch":batch,"name":name,"root":root,
                "red":fs if domain=="REDscript" else [],"lua":fs if domain=="CET" else [],
                "external":[],"native":[],"outside":[],
                "red_names":[name] if domain=="REDscript" else [],
                "lua_names":[name] if domain=="CET" else []}

def package(root):
    red=files(root/RED,".reds")
    lua=files(root/LUA,".lua")
    ext=files(root/EXT,".reds")
    outside=[p for p in files(root,".reds") if p not in set(red+ext)]
    outside += [p for p in files(root,".lua") if p not in set(lua)]
    def owners(fs,rel):
        return sorted({p.relative_to(root/rel).parts[0] for p in fs})
    return {"kind":"package","batch":"incoming","name":root.name,"root":root,
            "red":red,"lua":lua,"external":ext,"native":files(root,".dll")+files(root,".asi"),
            "outside":outside,"red_names":owners(red,RED),"lua_names":owners(lua,LUA)}

# One VM per package, load source bytes without executing author chunks.
# Binary framing avoids Windows stdin text translation and Unicode filenames.
LUA_CHECK = r"""
local f=assert(io.open(os.getenv("GCO_STOCK_LUA_INPUT"),"rb"))
local n,bad,binary=0,0,0
while true do
    local h=f:read("*l"); if not h then break end
    local size=assert(tonumber(h))
    local s=size==0 and "" or assert(f:read(size))
    assert(#s==size)
    if s:sub(1,3)=="\239\187\191" then s=s:sub(4) end
    n=n+1
    if s:sub(1,1)=="\27" then binary=binary+1
    elseif not loadstring(s,"@stock.lua") then bad=bad+1 end
end
f:close()
io.write(n,",",bad,",",binary,"\n")
"""

def parse_lua(parser,fs,work):
    if not fs:
        return {"state":"NOT_PRESENT","files":0}
    with tempfile.TemporaryDirectory(dir=work) as temp:
        path=Path(temp)/"chunks.bin"
        with path.open("wb") as stream:
            for file in fs:
                data=file.read_bytes()
                stream.write(str(len(data)).encode("ascii")+b"\n"+data)
        env=dict(os.environ,GCO_STOCK_LUA_INPUT=str(path))
        p=subprocess.run([str(parser),"-e",LUA_CHECK],env=env,
                         capture_output=True,timeout=120)
    m=re.fullmatch(rb"(\d+),(\d+),(\d+)\r?\n",p.stdout)
    require(p.returncode==0 and not p.stderr and m is not None,"STOCK_LUA_PARSER_FAILED")
    count,bad,binary=map(int,m.groups())
    require(count==len(fs),"STOCK_LUA_COVERAGE_MISMATCH")
    return {"state":"SYNTAX_REJECTED" if bad else "BYTECODE_UNCHECKED" if binary else "SYNTAX_OK_API_UNKNOWN",
            "files":count,"rejectedFiles":bad,"uncheckedBytecode":binary}

def copy_exact(src,dst):
    data=src.read_bytes()
    if dst.exists():
        require(dst.is_file() and dst.read_bytes()==data,"STOCK_DEPENDENCY_COLLISION")
        return
    dst.parent.mkdir(parents=True,exist_ok=True)
    dst.write_bytes(data)

def dependency_inputs(private,work):
    # Only explicitly supplied current providers, never silent historical
    # substitutions or overwrite of exact pinned framework sources.
    root=private/"CP25-mod-check/dependencies"
    deps=[p for p in sorted(root.iterdir()) if p.is_dir()] if root.is_dir() else []
    extra=work/"stock-dependencies"
    for dep in deps:
        for rel in (RED,EXT):
            for f in files(dep/rel,".reds"):
                copy_exact(f,extra/rel/f.relative_to(dep/rel))
    return deps,extra

def result_state(unit,red,lua):
    if lua["state"]=="SYNTAX_REJECTED":
        return "STOCK_LUA_SYNTAX_REJECTED"
    if red["state"]=="COMPILER_REJECTED":
        codes=red.get("nativeDiagnosticCodeCounts",{})
        if any(codes.get(k,0) for k in ("UNRESOLVED_IMPORT","UNRESOLVED_TYPE","UNRESOLVED_REF")):
            return "STOCK_SCC_REJECTED_DEPENDENCY_OR_API"
        return "STOCK_SCC_REJECTED"
    if red["state"] not in ("COMPILED","NOT_PRESENT"):
        return "STOCK_CHECK_BLOCKED"
    if unit["outside"]:
        return "UNRECOGNIZED_SCRIPT_LAYOUT"
    if unit["native"]:
        return "NATIVE_COMPATIBILITY_UNKNOWN"
    if lua["files"]:
        return "CET_GAME_API_UNKNOWN"
    if red["state"]=="COMPILED":
        return "STOCK_RED_SOURCE_COMPATIBLE"
    return "NO_SUPPORTED_SOURCE"

def run(private,work,parser,baseline,compile_case,provider_evidence):
    require(parser.is_file(),"STOCK_LUA_PARSER_MISSING")
    probe=work/"parser-probe.lua"
    values=["v"+str(i) for i in range(80)]
    probe.write_text("local "+",".join(values)+"\nlocal function f(); return "+
        "+".join(values)+" end\nreturn f",encoding="ascii")
    require(parse_lua(parser,[probe],work)["state"]=="SYNTAX_OK_API_UNKNOWN","STOCK_LUA_DIALECT_MISMATCH")
    probe.write_text("local "+",".join("v"+str(i) for i in range(201)),encoding="ascii")
    require(parse_lua(parser,[probe],work)["state"]=="SYNTAX_REJECTED","STOCK_LUA_LOCAL_LIMIT_MISMATCH")
    probe.unlink()
    rules=inventory()
    deps,extra=dependency_inputs(private,work)
    if deps:
        baseline=compile_case("stock-extra-providers",extra=extra)
    incoming=private/"CP25-mod-check/mods"
    packages=[p for p in sorted(incoming.iterdir()) if p.is_dir()] if incoming.is_dir() else []
    # Future batches run only their new packages, not the entire old corpus.
    units=[package(p) for p in packages] if packages else (
        list(groups(private,"historical"))+
        list(groups(private/"1_batch_of_mods_for_2.5","supplied-25")))
    require(bool(units),"STOCK_INPUT_EMPTY")
    def check(i_unit):
        i,unit=i_unit
        red_rules=matches(rules,"REDscript",unit["red_names"])
        lua_rules=matches(rules,"CET",unit["lua_names"])
        ident=id_for(unit["batch"]+":"+unit["kind"]+":"+unit["name"]+":"+str(bool(unit["lua"])))
        case=work/("stock-input-"+str(i))
        red={"state":"NOT_PRESENT","files":0}
        lua=parse_lua(parser,unit["lua"],work)
        try:
            if unit["red"] or unit["external"]:
                count=len(unit["red"])+len(unit["external"])
                if baseline["state"]!="COMPILED":
                    red={"state":"BLOCKED_BY_PROVIDER_BASELINE","files":count}
                else:
                    for rel,fs in ((RED,unit["red"]),(EXT,unit["external"])):
                        for f in fs:
                            copy_exact(f,case/rel/f.relative_to(unit["root"]/rel))
                    red=compile_case("stock-"+str(i),case/RED,case/EXT,extra if deps else None)
                    red["files"]=count
        finally:
            if case.exists(): shutil.rmtree(case)
        state=result_state(unit,red,lua)
        return {"id":ident,"input":unit["batch"],"scope":unit["kind"],
                "redscript":red,"cet":lua,"nativeFiles":len(unit["native"]),
                "unrecognizedScriptFiles":len(unit["outside"]),"state":state,
                "candidateRules":red_rules+lua_rules,
                # Owner-scoped candidates, NOT a global enable of a multi-owner rule.
                "sourceCompatibleRules":red_rules if state=="STOCK_RED_SOURCE_COMPATIBLE" else [],
                "wholeModRuntimeVerified":False}
    with ThreadPoolExecutor(max_workers=2) as pool:
        rows=list(pool.map(check,enumerate(units)))
    counts=Counter(r["state"] for r in rows)
    summary={"schema":"gco.cp25.stock-compatibility.v1","target":"2.5",
             "scope":"STOCK_SOURCE_ONLY","providerBaseline":baseline,
             "providerPins":[{"owner":p["owner"],"assetSha256":p["assetSha256"]} for p in provider_evidence],
             "additionalDependencyPackages":len(deps),"sourceUnits":len(rows),
             "counts":dict(sorted(counts.items())),"results":rows,
             "knownRuleIds":len(rules),"generationPerformed":False,
             "gameplayValidated":False,"productionLibraryModified":False,
             "unprocessedArchiveInputs":sum(1 for p in incoming.iterdir() if p.is_file()) if incoming.is_dir() else 0}
    (work/"stock-compatibility.json").write_text(json.dumps(summary,indent=2),encoding="utf-8")
    print(json.dumps({"stockCompatibility":summary["counts"],"sourceUnits":len(rows),
        "providerBaseline":baseline["state"],"knownRuleIds":len(rules),
        "generationPerformed":False}),flush=True)
    require(baseline["state"]!="PROOF_FAILED" and not any(
        r["redscript"]["state"]=="PROOF_FAILED" for r in rows),"STOCK_SCC_INFRASTRUCTURE_FAILED")
