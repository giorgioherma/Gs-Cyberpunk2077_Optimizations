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
import stat
import zipfile
from pathlib import PurePosixPath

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


GAME_ROOTS = {"r6", "bin", "red4ext", "archive", "engine", "mods"}
SCRIPT_SUFFIXES = {".reds", ".lua"}

def archive_package(archive, work, index):
    # Read only scripts into an isolated workspace; never extract executable
    # payloads or install anything. Preserve the package boundary, including
    # mixed r6/bin content and any single enclosing directory.
    root=work/"stock-archives"/str(index)
    root.mkdir(parents=True)
    label=archive.name
    try:
        with zipfile.ZipFile(archive) as z:
            entries=[]
            roots=set()
            for item in z.infolist():
                if item.is_dir(): continue
                raw=item.filename.replace("\\","/")
                parts=raw.split("/")
                require(len(parts)<=64 and all(
                    p and p not in (".","..") and not p.endswith((" ",".")) and
                    not any(c in p for c in ':<>|?*"') and
                    not any(ord(c)<32 for c in p) and
                    p.split(".")[0].casefold() not in
                    {"con","prn","aux","nul",*[f"com{i}" for i in range(1,10)],*[f"lpt{i}" for i in range(1,10)]}
                    for p in parts), "ZIP_UNSAFE_PATH")
                require(not stat.S_ISLNK(item.external_attr>>16),"ZIP_SYMLINK")
                anchors=[i for i,p in enumerate(parts[:-1]) if p.casefold() in GAME_ROOTS]
                if anchors:
                    start=anchors[0]
                    roots.add(tuple(p.casefold() for p in parts[:start]))
                    entries.append((item,parts[start:]))
                elif PurePosixPath(raw).suffix.casefold() in SCRIPT_SUFFIXES|{".dll",".asi"}:
                    raise RuntimeError("ZIP_UNRECOGNIZED_SCRIPT_OR_NATIVE_LAYOUT")
            require(len(roots)==1,"ZIP_NO_OR_MULTIPLE_GAME_ROOTS")
            seen=set()
            total=0
            natives=0
            other=0
            for item,parts in entries:
                key="/".join(parts).casefold()
                require(key not in seen,"ZIP_CASE_COLLISION")
                seen.add(key)
                suffix=PurePosixPath(parts[-1]).suffix.casefold()
                if suffix in (".dll",".asi"):
                    natives+=1
                elif suffix in SCRIPT_SUFFIXES:
                    total+=item.file_size
                    require(item.file_size<=16*1024*1024 and total<=128*1024*1024,
                            "ZIP_SCRIPT_SIZE_LIMIT")
                    # Canonicalize only game-root directory casing, not source names.
                    for prefix in (LUA,RED,EXT):
                        expected=prefix.parts
                        if tuple(p.casefold() for p in parts[:len(expected)])==expected:
                            parts=list(expected)+parts[len(expected):]
                            break
                    dst=root.joinpath(*parts)
                    dst.parent.mkdir(parents=True,exist_ok=True)
                    with dst.open("xb") as stream:
                        stream.write(z.read(item))
                else:
                    other+=1
        unit=package(root)
        unit.update(name=label, archiveSha256=sha_file(archive), nativeCount=natives,
                    unvalidatedPayloadFiles=other)
        return unit
    except (RuntimeError,zipfile.BadZipFile,NotImplementedError,OSError) as exc:
        # Keep raw private paths/messages out of public CI reports.
        code=str(exc)
        if not re.fullmatch(r"ZIP_[A-Z_]+",code): code="ZIP_UNREADABLE_OR_UNSUPPORTED"
        shutil.rmtree(root,ignore_errors=True)
        return {"kind":"package","batch":"incoming","name":label,"root":root,
                "red":[],"lua":[],"external":[],"native":[],"outside":[],
                "red_names":[],"lua_names":[],"archiveError":code}

def sha_file(path):
    digest=hashlib.sha256()
    with path.open("rb") as stream:
        while chunk:=stream.read(1024*1024):
            digest.update(chunk)
    return digest.hexdigest()

def result_group(unit,state,red,legacy):
    # Source-level groups, never game/runtime or semantic admission.
    if state=="STOCK_RED_SOURCE_COMPATIBLE":
        return "YES_SOURCE"
    if state=="STOCK_LUA_SYNTAX_REJECTED":
        return "NO_SOURCE"
    if state in ("STOCK_SCC_REJECTED_DEPENDENCY_OR_API","STOCK_SCC_REJECTED"):
        codes=red.get("nativeDiagnosticCodeCounts",{})
        if legacy.get("state")=="COMPILED":
            return "MIGRATION_INCOMPATIBILITY_CANDIDATE"
        if codes.get("UNRESOLVED_IMPORT",0):
            return "DEPENDENCY_OR_CHANGED_IMPORT"
        return "UNRESOLVED"
    return "UNRESOLVED"

def check_archive_contract(work):
    # Actual ZIP intake, mixed-owner preservation and narrow invalid archive refusal.
    fixture=work/"archive-contract.zip"
    with zipfile.ZipFile(fixture,"w") as z:
        z.writestr("wrapper/r6/scripts/Example/Test.reds","module Example")
        z.writestr("wrapper/bin/x64/plugins/cyber_engine_tweaks/mods/Example/init.lua","return {}")
        z.writestr("wrapper/red4ext/plugins/Example/Example.dll",b"never extract")
    unit=archive_package(fixture,work,"contract")
    require(len(unit["red"])==len(unit["lua"])==unit["nativeCount"]==1 and
            not files(unit["root"],".dll"),"ZIP_MIXED_CONTRACT")
    with zipfile.ZipFile(fixture,"w") as z:
        z.writestr("../r6/scripts/escape.reds","")
    require(archive_package(fixture,work,"bad-contract").get("archiveError")=="ZIP_UNSAFE_PATH",
            "ZIP_TRAVERSAL_CONTRACT")
    with zipfile.ZipFile(fixture,"w") as z:
        z.writestr("a/r6/scripts/x.reds","")
        z.writestr("b/bin/x64/plugins/cyber_engine_tweaks/mods/x/init.lua","")
    require(archive_package(fixture,work,"ambiguous-contract").get("archiveError")=="ZIP_NO_OR_MULTIPLE_GAME_ROOTS",
            "ZIP_ROOT_CONTRACT")
    fixture.unlink()
    shutil.rmtree(unit["root"])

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

def framework_bundle_inputs(private,work):
    # The owner may upload one flat ZIP containing original framework ZIPs.
    # Only archive_package reads scripts; no native binary is ever extracted.
    intake=private/"CP25-mod-check"
    bundles=[intake/n for n in ("frameworks.zip","CP25-frameworks.zip") if (intake/n).is_file()]
    require(len(bundles)<=1,"FRAMEWORK_BUNDLE_AMBIGUOUS")
    if not bundles:
        return [],None
    bundle=bundles[0]
    staging=work/"framework-bundle"
    staging.mkdir()
    with zipfile.ZipFile(bundle) as z:
        members=[i for i in z.infolist() if not i.is_dir()]
        require(0<len(members)<=128,"FRAMEWORK_BUNDLE_COUNT")
        require(sum(i.file_size for i in members)<=512*1024*1024,"FRAMEWORK_BUNDLE_SIZE")
        seen=set()
        inputs=[]
        for i in members:
            n=i.filename
            require(PurePosixPath(n).name==n and "/" not in n and "\\" not in n and
                    n.casefold().endswith(".zip") and not stat.S_ISLNK(i.external_attr>>16) and
                    ":" not in n and n.casefold() not in seen and
                    not any(ord(c)<32 for c in n),"FRAMEWORK_BUNDLE_MEMBER")
            seen.add(n.casefold())
            folder=staging/str(len(inputs))
            folder.mkdir()
            # Preserve the label for stable IDs; use a fixed safe disk filename.
            path=folder/"package.zip"
            with z.open(i) as src,path.open("xb") as dst:
                shutil.copyfileobj(src,dst)
            unit=archive_package(path,work,"framework-"+str(len(inputs)))
            unit["name"]=n
            inputs.append(unit)
    return inputs,sha_file(bundle)

def dependency_inputs(private,work,parser,baseline,compile_case):
    root=private/"CP25-mod-check/dependencies"
    units=[package(p) for p in sorted(root.iterdir()) if p.is_dir()] if root.is_dir() else []
    bundled,bundle_hash=framework_bundle_inputs(private,work)
    units+=bundled
    evidence=[]
    candidates=[]
    for unit in units:
        lua=parse_lua(parser,unit["lua"],work)
        row={"id":id_for("framework:"+unit["name"]),
             "archiveSha256":unit.get("archiveSha256"),
             "archiveError":unit.get("archiveError"),"cet":lua,
             "nativeFiles":unit.get("nativeCount",len(unit["native"])),
             "redFiles":len(unit["red"])+len(unit["external"]),
             "state":"NO_REDSCRIPT_PROVIDER"}
        evidence.append(row)
        if unit.get("archiveError") or unit["outside"]:
            row["state"]="LAYOUT_UNRESOLVED"
        elif row["redFiles"]:
            row["state"]="PENDING"
            candidates.append((unit,row))
    accepted=[]
    extra=work/"stock-dependencies"
    def attempt(items,sequence):
        target=work/("framework-attempt-"+str(sequence))
        target.mkdir()
        try:
            for unit,_ in items:
                for rel,fs in ((RED,unit["red"]),(EXT,unit["external"])):
                    for f in fs:
                        copy_exact(f,target/rel/f.relative_to(unit["root"]/rel))
            result=compile_case("framework-"+str(sequence),extra=target)
            require(result["state"]!="PROOF_FAILED","FRAMEWORK_SCC_INFRASTRUCTURE_FAILED")
            if result["state"]=="COMPILED":
                if extra.exists(): shutil.rmtree(extra)
                target.rename(extra)
            return result
        except RuntimeError as ex:
            if str(ex)=="STOCK_DEPENDENCY_COLLISION":
                return {"state":"SOURCE_COLLISION"}
            raise
        finally:
            if target.exists(): shutil.rmtree(target)
    aggregate={"state":"NOT_NEEDED"}
    if candidates and baseline["state"]=="COMPILED":
        aggregate=attempt(candidates,0)
        if aggregate["state"]=="COMPILED":
            accepted=list(candidates)
            baseline=aggregate
        else:
            # One bad provider must not poison unrelated mod checks.
            # Try with already verified providers and retry unresolved items
            # after progress, retaining the last successful combined baseline.
            remaining=list(candidates)
            sequence=1
            while remaining:
                progress=False
                for item in list(remaining):
                    result=attempt(accepted+[item],sequence)
                    sequence+=1
                    item[1]["lastCompile"]=result
                    if result["state"]=="COMPILED":
                        accepted.append(item)
                        remaining.remove(item)
                        baseline=result
                        progress=True
                if not progress: break
    for _,row in candidates:
        row["state"]="REDSCRIPT_PROVIDER_COMPILED" if any(row is r for _,r in accepted) else "PROVIDER_UNRESOLVED"
    return evidence,extra if accepted else None,baseline,{"bundleSha256":bundle_hash,
            "aggregate":aggregate,"acceptedRedscriptProviders":len(accepted),
            "candidateRedscriptProviders":len(candidates),"runtimeVerified":False}


def check_framework_contract(work,parser):
    fixture=work/"framework-contract"
    folder=fixture/"CP25-mod-check"
    folder.mkdir(parents=True)
    import io
    with zipfile.ZipFile(folder/"CP25-frameworks.zip","w") as outer:
        for name in ("Good","Bad"):
            data=io.BytesIO()
            with zipfile.ZipFile(data,"w") as inner:
                inner.writestr("r6/scripts/"+name+"/test.reds","module "+name)
            outer.writestr(name+".zip",data.getvalue())
    tmp=work/"framework-contract-work"
    tmp.mkdir()
    def compile_stub(name,sources=None,external=None,extra=None):
        return {"state":"COMPILER_REJECTED" if (extra/RED/"Bad").exists() else "COMPILED"}
    rows,extra,baseline,summary=dependency_inputs(fixture,tmp,parser,{"state":"COMPILED"},compile_stub)
    require(summary["acceptedRedscriptProviders"]==1 and
            [r["state"] for r in rows]==["REDSCRIPT_PROVIDER_COMPILED","PROVIDER_UNRESOLVED"] and
            (extra/RED/"Good/test.reds").is_file() and not (extra/RED/"Bad").exists(),
            "FRAMEWORK_ISOLATION_CONTRACT")
    shutil.rmtree(fixture)
    shutil.rmtree(tmp)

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
    if unit.get("nativeCount",len(unit["native"])):
        return "NATIVE_COMPATIBILITY_UNKNOWN"
    if lua["files"]:
        return "CET_GAME_API_UNKNOWN"
    if red["state"]=="COMPILED":
        return "STOCK_RED_SOURCE_COMPATIBLE"
    return "NO_SUPPORTED_SOURCE"

def run(private,work,parser,baseline,compile_case,provider_evidence,core_evidence,compile_legacy,legacy_baseline,base_provider_root=None):
    check_archive_contract(work)
    require(result_group({}, "STOCK_RED_SOURCE_COMPATIBLE",{}, {})=="YES_SOURCE" and
            result_group({}, "STOCK_SCC_REJECTED",{}, {"state":"COMPILED"})=="MIGRATION_INCOMPATIBILITY_CANDIDATE" and
            result_group({}, "STOCK_SCC_REJECTED_DEPENDENCY_OR_API",{"nativeDiagnosticCodeCounts":{"UNRESOLVED_IMPORT":1}},{"state":"COMPILER_REJECTED"})=="DEPENDENCY_OR_CHANGED_IMPORT" and
            result_group({}, "STOCK_SCC_REJECTED_DEPENDENCY_OR_API",{"nativeDiagnosticCodeCounts":{"UNRESOLVED_TYPE":1}},{"state":"COMPILER_REJECTED"})=="UNRESOLVED" and
            result_group({}, "CET_GAME_API_UNKNOWN",{}, {})=="UNRESOLVED",
            "STOCK_CLASSIFICATION_CONTRACT")
    require(parser.is_file(),"STOCK_LUA_PARSER_MISSING")
    check_framework_contract(work,parser)
    probe=work/"parser-probe.lua"
    values=["v"+str(i) for i in range(80)]
    probe.write_text("local "+",".join(values)+"\nlocal function f(); return "+
        "+".join(values)+" end\nreturn f",encoding="ascii")
    require(parse_lua(parser,[probe],work)["state"]=="SYNTAX_OK_API_UNKNOWN","STOCK_LUA_DIALECT_MISMATCH")
    probe.write_text("local "+",".join("v"+str(i) for i in range(201)),encoding="ascii")
    require(parse_lua(parser,[probe],work)["state"]=="SYNTAX_REJECTED","STOCK_LUA_LOCAL_LIMIT_MISMATCH")
    probe.unlink()
    rules=inventory()
    from cet_rtti_compatibility import Pair, Declarations
    rtti=Pair(private) if (private/"RTTI RESULTS").is_dir() else None
    rtti_evidence=rtti.summary() if rtti else {"state":"NOT_SUPPLIED"}
    # Index only providers whose source actually passed the target SCC.
    base_decl = Declarations.from_files(files(base_provider_root/RED,".reds") +
        files(base_provider_root/EXT,".reds")) if rtti and base_provider_root and baseline["state"]=="COMPILED" else Declarations()
    deps,extra,baseline,dependency_summary=dependency_inputs(private,work,parser,baseline,compile_case)
    extra_decl = Declarations.from_files(files(extra/RED,".reds") + files(extra/EXT,".reds")) if rtti and extra else Declarations()
    incoming=private/"CP25-mod-check/mods"
    inputs=sorted(incoming.iterdir()) if incoming.is_dir() else []
    packages=[p for p in inputs if p.is_dir() or p.suffix.casefold()==".zip"]
    # Future batches run only their new packages, not the entire old corpus.
    units=[package(p) if p.is_dir() else archive_package(p,work,i)
           for i,p in enumerate(packages)] if packages else (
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
        legacy={"state":"NOT_NEEDED"}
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
                    red=compile_case("stock-"+str(i),case/RED,case/EXT,extra)
                    red["files"]=count
                    if red["state"]=="COMPILER_REJECTED":
                        legacy=(compile_legacy("legacy-stock-"+str(i),case/RED,case/EXT)
                                if legacy_baseline["state"]=="COMPILED" else
                                {"state":"BLOCKED_BY_LEGACY_PROVIDER_BASELINE"})
        finally:
            if case.exists(): shutil.rmtree(case)
        state="ARCHIVE_UNSUPPORTED" if unit.get("archiveError") else result_state(unit,red,lua)
        own_decl = Declarations.from_files(unit["red"]+unit["external"]) if rtti and unit["lua"] and red["state"]=="COMPILED" else Declarations()
        cet_rtti=rtti.scan(unit["lua"],(base_decl,extra_decl,own_decl)) if rtti and unit["lua"] and lua["state"]!="SYNTAX_REJECTED" else {"state":"NOT_CHECKED"}
        group=result_group(unit,state,red,legacy)
        if group=="UNRESOLVED" and cet_rtti["state"]=="RTTI_MIGRATION_REVIEW":
            group="CET_RTTI_MIGRATION_REVIEW"
        elif state=="CET_GAME_API_UNKNOWN" and cet_rtti["state"]=="RTTI_CHECKED_LITERALS_COMPATIBLE":
            # A bounded source pass means no detected migration issue among
            # checked references, not proof of all dynamic or runtime behavior.
            group="YES_SOURCE"
        return {"id":ident,"input":unit["batch"],"scope":unit["kind"],
                "group":group,"cetRtti":cet_rtti,
                "legacy231":legacy,
                "archiveError":unit.get("archiveError"),
                "archiveSha256":unit.get("archiveSha256"),
                "unvalidatedPayloadFiles":unit.get("unvalidatedPayloadFiles"),
                "redscript":red,"cet":lua,"nativeFiles":unit.get("nativeCount",len(unit["native"])),
                "unrecognizedScriptFiles":len(unit["outside"]),"state":state,
                "candidateRules":red_rules+lua_rules,
                # Owner-scoped candidates, NOT a global enable of a multi-owner rule.
                "sourceCompatibleRules":red_rules if state=="STOCK_RED_SOURCE_COMPATIBLE" else [],
                "wholeModRuntimeVerified":False}
    with ThreadPoolExecutor(max_workers=2) as pool:
        rows=list(pool.map(check,enumerate(units)))
    counts=Counter(r["state"] for r in rows)
    grouped=Counter(r["group"] for r in rows)
    cet_rtti_counts=Counter(r["cetRtti"]["state"] for r in rows if r["cet"]["files"])
    reference_counts=Counter()
    by_kind={}
    for row in rows:
        result=row["cetRtti"]
        reference_counts.update(result.get("counts",{}))
        for kind,counts_for_kind in result.get("byKind",{}).items():
            by_kind.setdefault(kind,Counter()).update(counts_for_kind)
    rtti_totals={"references":sum(reference_counts.values()),"counts":dict(reference_counts),
        "byKind":{k:dict(v) for k,v in by_kind.items()},
        "dynamicTargets":sum(r["cetRtti"].get("dynamicTargets",0) for r in rows),
        "groupsWithDynamicTargets":sum(bool(r["cetRtti"].get("dynamicTargets",0)) for r in rows)}
    summary={"schema":"gco.cp25.stock-compatibility.v3","target":"2.5",
             "scope":"STOCK_SOURCE_ONLY","providerBaseline":baseline,
             "providerPins":[{"owner":p["owner"],"assetSha256":p["assetSha256"]} for p in provider_evidence],
             "coreFrameworks":core_evidence,
             "cetRttiInputs":rtti_evidence,"cetRttiGroups":dict(sorted(cet_rtti_counts.items())),
             "cetRttiTotals":rtti_totals,
             "legacyProviderBaseline":legacy_baseline,
             "additionalDependencyPackages":len(deps),"additionalFrameworks":deps,
             "additionalFrameworkBaseline":dependency_summary,"sourceUnits":len(rows),
             "groups":dict(sorted(grouped.items())),
             "counts":dict(sorted(counts.items())),"results":rows,
             "knownRuleIds":len(rules),"generationPerformed":False,
             "gameplayValidated":False,"productionLibraryModified":False,
             "unprocessedArchiveInputs":sum(1 for p in inputs if p not in packages)}
    (work/"stock-compatibility.json").write_text(json.dumps(summary,indent=2),encoding="utf-8")
    print(json.dumps({"stockCompatibility":summary["counts"],"sourceUnits":len(rows),
        "providerBaseline":baseline["state"],"additionalFrameworkBaseline":dependency_summary,
        "groups":dict(sorted(grouped.items())),
        "cetRttiInputs":rtti_evidence,"cetRttiGroups":dict(sorted(cet_rtti_counts.items())),
        "cetRttiTotals":rtti_totals,
        "knownRuleIds":len(rules),
        "generationPerformed":False}),flush=True)
    require(baseline["state"]!="PROOF_FAILED" and legacy_baseline["state"]!="PROOF_FAILED" and not any(
        r["redscript"]["state"]=="PROOF_FAILED" or r["legacy231"]["state"]=="PROOF_FAILED" for r in rows),"STOCK_SCC_INFRASTRUCTURE_FAILED")
