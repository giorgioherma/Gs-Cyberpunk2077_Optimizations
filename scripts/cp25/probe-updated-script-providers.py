"""Compile exact author-published 2.5 script providers and historical corpus.

Only extract script sources. Never install native binaries, mutate originals,
publish private sources, or infer gameplay support from SCC.
"""
from collections import Counter
import hashlib
import io
import json
import os
from pathlib import Path,PurePosixPath
import re
import shutil
import subprocess
import sys
import urllib.request
import zipfile

ROOT=Path(__file__).resolve().parents[2]
private,work,dll=(Path(p).resolve() for p in sys.argv[1:4])
uploaded = sys.argv[4:] == ["--uploaded-batch"]
stock_check = len(sys.argv) == 6 and sys.argv[4] == "--stock-compatibility"
replacement_compile = len(sys.argv) == 6 and sys.argv[4] == "--replacement-compile"
if len(sys.argv) != (6 if stock_check or replacement_compile else 5 if uploaded else 4):
    raise SystemExit("INVALID_PROVIDER_PROOF_ARGUMENTS")
pins=json.loads((ROOT/"integrations/cp25/ScriptProviderReleasePins.json").read_text())["providers"]
base=work/"installed/r6/cache/final.redscripts"
native=work/"compiler/scc_lib.dll"
def sha(p): return hashlib.sha256(p.read_bytes()).hexdigest()
def require(ok,reason):
    if not ok: raise RuntimeError(reason)
def get(url,api=False):
    headers={"User-Agent":"GCO-CP25-development-audit/1"}
    if api:
        headers["Accept"]="application/vnd.github+json"
        token=os.getenv("GH_TOKEN")
        if token: headers["Authorization"]="Bearer "+token
    with urllib.request.urlopen(urllib.request.Request(url,headers=headers),timeout=60) as response:
        return response.read()
def safe_parts(name):
    parts=PurePosixPath(name.replace("\\","/")).parts
    require(all(p not in ("",".","..","/") and ":" not in p for p in parts),"UNSAFE_PROVIDER_ARCHIVE_PATH")
    return parts
def write(dst,data):
    if dst.exists():
        require(dst.is_file() and dst.read_bytes()==data,"PROVIDER_SOURCE_COLLISION")
        return
    dst.parent.mkdir(parents=True,exist_ok=True)
    dst.write_bytes(data)
def copy_tree(src,dst):
    if not src.is_dir(): return
    for f in src.rglob("*.reds"):
        require(f.is_file() and not f.is_symlink(),"SOURCE_NOT_REGULAR")
        write(dst/f.relative_to(src),f.read_bytes())
def digest_tree(src):
    h=hashlib.sha256()
    for f in sorted(src.rglob("*.reds"),key=lambda x:x.relative_to(src).as_posix().lower()):
        h.update(f.relative_to(src).as_posix().encode());h.update(b"\0");h.update(bytes.fromhex(sha(f)))
    return h.hexdigest()
require(sha(base)=="b78043064ae90fb80861b0d885d1c8dbcd22070f1db71f20664d19f2d83c4aac","CACHE_HASH_MISMATCH")
require(sha(native)=="114851d192ec815119bbfa2272da572bf026fea8e5c0a910a4c8ad84b877dc09","COMPILER_HASH_MISMATCH")
providers=work/"provider-sources"
providers.mkdir()
evidence=[]
for pin in pins:
    release=json.loads(get("https://api.github.com/repos/"+pin["repo"]+"/releases/tags/"+pin["tag"],True))
    require(release["tag_name"]==pin["tag"] and not release["draft"] and not release["prerelease"],"PROVIDER_RELEASE_NOT_EXACT")
    assets=[a for a in release["assets"] if a["name"]==pin["asset"] and a["id"]==pin["assetId"]]
    require(len(assets)==1 and assets[0]["digest"]=="sha256:"+pin["sha256"],"PROVIDER_ASSET_IDENTITY_MISMATCH")
    expected_url="https://github.com/"+pin["repo"]+"/releases/download/"+pin["tag"]+"/"+pin["asset"]
    require(assets[0]["browser_download_url"].lower()==expected_url.lower(),"PROVIDER_ASSET_URL_MISMATCH")
    raw=get(expected_url)
    require(hashlib.sha256(raw).hexdigest()==pin["sha256"] and len(raw)==assets[0]["size"],"PROVIDER_ASSET_BYTES_MISMATCH")
    count=0; plugin_names=set()
    with zipfile.ZipFile(io.BytesIO(raw)) as z:
        seen=set()
        for member in z.infolist():
            if member.is_dir() or not member.filename.lower().endswith(".reds"):continue
            parts=safe_parts(member.filename)
            root_at=[i for i in range(len(parts)-2) if tuple(x.lower() for x in parts[i:i+2]) in {("r6","scripts"),("red4ext","plugins")}]
            require(len(root_at)==1,"PROVIDER_SOURCE_ROOT_AMBIGUOUS")
            rel=parts[root_at[0]:]
            key="/".join(rel).lower()
            require(key not in seen,"PROVIDER_DUPLICATE_SOURCE")
            seen.add(key)
            if rel[0].lower()=="red4ext": plugin_names.add(rel[2])
            write(providers.joinpath(*rel),z.read(member))
            count+=1
    evidence.append({"owner":pin["owner"],"tag":pin["tag"],"assetSha256":pin["sha256"],"archiveName":pin["asset"],"sourceFiles":count,
                     "scriptProviderFolders":sorted(plugin_names),"authorClaim":pin["claim"],"evidence":pin["evidence"]})
    print(json.dumps(evidence[-1]),flush=True)
require(any(providers.rglob("*.reds")),"NO_PROVIDER_SOURCES")
original=private/("1_batch_of_mods_for_2.5/r6/scripts" if uploaded else "r6/scripts")
post=private/"base_after_generic/r6/scripts"
require(replacement_compile or (original.is_dir() and (stock_check or uploaded or post.is_dir())),"CORPUS_MISSING")
identity_roots=(providers,) if replacement_compile else (original,providers) if uploaded or stock_check else (original,post,providers)
identities=[digest_tree(x) for x in identity_roots]
def compile_case(name,sources=None,external=None,extra=None,legacy_inputs=None):
    selected_base,selected_native,selected_version,selected_providers = (base,native,"0.5.32",providers) if legacy_inputs is None else legacy_inputs
    root=work/("case-"+name); sandbox=root/"isolated"; scripts=sandbox/"r6/scripts"
    scripts.mkdir(parents=True)
    (sandbox/".grsp-r6-workspace").write_text("GRSP_R6_ISOLATED_WORKSPACE",encoding="ascii")
    cache=sandbox/"r6/cache/final.redscripts";cache.parent.mkdir(parents=True)
    shutil.copyfile(selected_base,cache)
    if sources: copy_tree(sources,scripts)
    # Exact overlapping paths must be identical; no silent old-provider overwrite.
    try:
        copy_tree(selected_providers/"r6/scripts",scripts)
        ext=sandbox/"red4ext/plugins"
        copy_tree(selected_providers/"red4ext/plugins",ext)
        if external is not None: copy_tree(external,ext)
        if extra is not None:
            copy_tree(extra/"r6/scripts",scripts)
            copy_tree(extra/"red4ext/plugins",ext)
    except RuntimeError as ex:
        if str(ex)=="PROVIDER_SOURCE_COLLISION":
            shutil.rmtree(root)
            return {"state":"SOURCE_COLLISION","actualScc":False}
        raise
    report=root/"result.json"
    args=["dotnet",str(dll),"scc-headless","--workspace",str(sandbox),"--r6",str(sandbox/"r6"),
          "--cache",str(cache),"--compiled",str(cache)+".modded","--scc-native",str(selected_native),"--scc-version",selected_version,
          "--out",str(report),"--log",str(root/"errors.txt")]
    if ext.is_dir() and any(ext.rglob("*.reds")):args+=["--external-scripts",str(ext)]
    try:
        with (root/"console.raw").open("wb") as stream:
            status=subprocess.run(args,stdout=stream,stderr=subprocess.STDOUT,timeout=120).returncode
        e=json.loads(report.read_text(encoding="utf-8-sig")) if report.is_file() else {}
        require(sha(cache)==sha(selected_base),"CACHE_MUTATED")
        actual=e.get("compilerVersion")==selected_version
        ok=status==0 and actual and e.get("success") is True and e.get("generatedOutputPresent") is True and e.get("originalCacheUnchanged") is True and e.get("generatedOutputBytes",0)>=1048576
        codes=Counter()
        for log in (sandbox/"r6/logs").glob("*.log"):
            codes.update(c for c in re.findall(r"\[([A-Z][A-Z0-9_]+)\]",log.read_text(encoding="utf-8",errors="replace")) if c not in {"INFO","WARN","DEBUG","ERROR","TRACE"})
        return {"state":"COMPILED" if ok else "COMPILER_REJECTED" if actual and e.get("success") is False else "PROOF_FAILED",
                "actualScc":actual,"outputBytes":e.get("generatedOutputBytes",0),"cacheUnchanged":True,
                "nativeDiagnosticCodeCounts":dict(codes),"elapsedSeconds":e.get("elapsedSeconds")}
    finally:
        shutil.rmtree(root)

def core_frameworks():
    # Use the same exact release identities already approved by GCO.
    # This proves framework inputs, not game execution or RTTI compatibility.
    pins_text=(ROOT/"integrations/three-profiler-test/Cet-PackagePins.psd1").read_text()
    cp25=pins_text.split("Cp25 = @{",1)[1]
    def pin(name):
        m=re.search(r"(?m)^\s*"+re.escape(name)+r"\s*=\s*'([^']+)'",cp25)
        require(m is not None,"CORE_FRAMEWORK_PIN_MISSING")
        return m.group(1)
    def inspect(owner,version,url,digest,member,member_digest=None):
        data=get(url)
        require(hashlib.sha256(data).hexdigest()==digest,"CORE_FRAMEWORK_ARCHIVE_MISMATCH")
        with zipfile.ZipFile(io.BytesIO(data)) as z:
            hits=[i for i in z.infolist() if not i.is_dir() and
                  PurePosixPath(i.filename.replace("\\","/")).name.casefold()==member.casefold()]
            require(len(hits)==1,"CORE_FRAMEWORK_MEMBER_AMBIGUOUS")
            actual=hashlib.sha256(z.read(hits[0])).hexdigest()
        require(member_digest is None or actual==member_digest,"CORE_FRAMEWORK_MEMBER_MISMATCH")
        return {"owner":owner,"version":version,"archiveSha256":digest,"archiveName":url.rsplit("/",1)[1],"memberSha256":actual,
                "state":"VERIFIED_RELEASE_BYTES_NOT_EXECUTED"}
    result=[
        inspect("CET",pin("CetVersion"),pin("CetOfficialArchiveUrl"),pin("CetOfficialArchiveSha256"),
                "cyber_engine_tweaks.asi",pin("CetOfficialSha256")),
        inspect("RED4ext","1.31.1","https://github.com/wopss/RED4ext/releases/download/v1.31.1/red4ext-1.31.1.zip",
                "ce10bda503fd48c8674ef3e517d635636a262c089055f189caabeb300eef7932","red4ext.dll"),
        {"owner":"redscript","version":"0.5.32","archiveName":"redscript-0.5.32.zip","memberSha256":sha(native),
         "state":"EXACT_COMPILER_LIBRARY_USED_FOR_SCC"}
    ]
    print(json.dumps({"coreFrameworks":result}),flush=True)
    return result

def stage_uploaded_batch(sources):
    # Test-only capture admission, identical to the existing generation-plan
    # contracts. Never authorize a production ZIP or assert measured benefit.
    root=work/"uploaded-generation"
    runtime=ROOT/"components/redruntime/r6/scripts/G-RedRuntime"
    require(runtime.is_dir(),"BATCH_RUNTIME_MISSING")
    game=root/"game"
    scripts=game/"r6/scripts"
    copy_tree(sources,scripts)
    copy_tree(runtime,scripts/runtime.name)
    before=digest_tree(scripts)
    def cli(label,*args):
        p=subprocess.run(["dotnet",str(dll),*map(str,args)],
                         capture_output=True,timeout=420)
        if p.returncode:
            # No private paths, source excerpts, or arbitrary CLI messages.
            codes=sorted(set(re.findall(rb"\b(?:REDSCRIPT|GRSP|GCO|NCR|CHIPWARE|SOURCE)_[A-Z0-9_]{5,100}\b",p.stdout+p.stderr)))
            print(json.dumps({"batchStage":label,"exit":p.returncode,
                "codes":[c.decode("ascii") for c in codes[:20]]}),flush=True)
            raise RuntimeError("UPLOADED_CANONICAL_GENERATION_FAILED_"+label)
    def run(label,game):
        plan=root/(label+"-plan.json")
        analysis=root/(label+"-analysis.json")
        out=root/(label+"-out")
        cli(label+"_PLAN","plan-redscript","--game",game,"--out",plan)
        doc=json.loads(plan.read_text(encoding="utf-8-sig"))
        require(doc["productionZipAuthorized"] is False,"BATCH_PLAN_AUTHORIZATION")
        analysis.write_text(json.dumps({"schemaVersion":"grsp.resolver.input.v1",
            "generationAuthorized":False,
            "capture":{"collectionProvenance":"GCO_INDEXED_COLLECTED_BYTES_VERIFIED"},
            "source":{"sourceStackSha256":doc["sourceStackSha256"]}}),encoding="utf-8")
        cli(label+"_STAGE","stage-redscript-plan","--game",game,"--plan",plan,
            "--analysis",analysis,"--out",out)
        manifest=json.loads((out/"stage-result.json").read_text(encoding="utf-8-sig"))
        require(manifest["productionZipAuthorized"] is False and not list(out.rglob("*.zip")),
                "BATCH_GENERATION_AUTHORIZATION")
        return out/"effective-preview/r6/scripts",manifest
    preview,manifest=run("first",game)
    require(before==digest_tree(scripts),"BATCH_STOCK_MUTATED")
    composed=root/"composed/r6/scripts"
    copy_tree(scripts,composed)
    owners={p.name.casefold() for p in scripts.iterdir() if p.is_dir()}
    generated=list(preview.rglob("*.reds"))
    for file in generated:
        rel=file.relative_to(preview)
        require(len(rel.parts)>1 and rel.parts[0].casefold() in owners,
                "BATCH_UNOWNED_GENERATED_SOURCE")
        target=composed/rel
        target.parent.mkdir(parents=True,exist_ok=True)
        target.write_bytes(file.read_bytes())
    # Summaries are restricted to repository-owned operation IDs and counts.
    def summary(m):
        return {"appliedEdits":m["appliedEdits"],"generatedFiles":m["generatedFiles"],
                "completed":[{"id":x["id"],"order":x["order"]} for x in m["completed"]],
                "skipped":[{"id":x["id"],"order":x["order"],
                    "eligibleCandidates":x.get("eligibleCandidates",0),
                    "reasonCodes":re.findall(r"\b[A-Z][A-Z0-9_]{7,100}\b",x.get("reason",""))[:8]}
                    for x in m.get("skipped",[])]}
    print(json.dumps({"canonicalFirst":summary(manifest)}),flush=True)
    require(manifest["appliedEdits"]>0 and generated,"BATCH_GENERATION_EMPTY")
    stock_compile=compile_case("uploaded-runtime-stock",scripts)
    results={"runtimeStock":stock_compile}
    if stock_compile["state"]=="COMPILED":
        results["generatedCombined"]=compile_case("uploaded-runtime-generated",composed)
    else:
        results["generatedCombined"]={"state":"BLOCKED_BY_STOCK_BASELINE"}

    # Independently compile each actual owner with its supplied import closure.
    # Unresolved implicit dependencies remain explicit SCC refusals; do not
    # guess missing packages or substitute a 2.31 dependency.
    target_owners={"darkfuture","cyberwareex","customquickslots","shatteredchrome",
        "quickhackfixes","redwindows","chipwareexpansion","stealthrunner",
        "dvcore","digitalvixencore","nightcityremembers","minimapwidgets","dronecompanions","gigcore"}
    def key(name): return re.sub(r"[^a-z0-9]","",name.lower())
    module_owners={}
    owner_imports={}
    # Known public provider namespaces; never print arbitrary private
    # identifiers or raw compiler/source excerpts.
    public_modules = {"RedscriptConfigFramework","RedLogger","AudioXL",
        "RedFunctions","BrowserExtension","Calendar","StreetLogger",
        "ImmersiveCyberware","Exposure","CyberEnemies","Codeware",
        "ArchiveXL","TweakXL","ModSettings","RedWindows","DigitalVixenCore",
        "InWorldNavigation","PhotoModeEx","GigCore","GRedRuntime"}
    provider_modules=set()
    for file in providers.rglob("*.reds"):
        value=file.read_text(encoding="utf-8-sig",errors="replace")
        provider_modules.update(re.findall(r"(?m)^\s*module\s+([A-Za-z_][\w.]*)",value))
    def missing_imports(selected):
        known=provider_modules|{mod for mod,owners in module_owners.items()
            if owners & selected}
        counts=Counter()
        for owner in selected:
            for imp in owner_imports.get(owner,set()):
                if any(imp==mod or imp.startswith(mod+".") for mod in known):
                    continue
                root=imp.split(".")[0]
                label=root if root in public_modules else "unknown-"+hashlib.sha256(root.encode()).hexdigest()[:12]
                counts[label]+=1
        return dict(sorted(counts.items()))

    for owner in scripts.iterdir():
        if not owner.is_dir(): continue
        imports=set()
        for file in owner.rglob("*.reds"):
            value=file.read_text(encoding="utf-8-sig",errors="replace")
            for name in re.findall(r"(?m)^\s*module\s+([A-Za-z_][\w.]*)",value):
                module_owners.setdefault(name,set()).add(owner.name)
            imports.update(re.findall(r"(?m)^\s*import\s+([A-Za-z_][\w.]*)",value))
        owner_imports[owner.name]=imports
    for owner in sorted(owner_imports):
        if key(owner) not in target_owners: continue
        selected={owner,runtime.name}
        while True:
            expanded=set(selected)
            for name in selected:
                for imp in owner_imports.get(name,set()):
                    for mod,modowners in module_owners.items():
                        if imp==mod or imp.startswith(mod+"."):
                            expanded.update(modowners)
            if expanded==selected: break
            selected=expanded
        stock_group=root/"groups"/key(owner)/"stock"
        changed_group=root/"groups"/key(owner)/"generated"
        for name in selected:
            copy_tree(scripts/name,stock_group/name)
            copy_tree(composed/name,changed_group/name)
        result={"dependencies":len(selected)-1,
                "unresolvedImportFamiliesHeuristic":missing_imports(selected),
                "stock":compile_case(key(owner)+"-stock",stock_group)}
        if result["stock"]["state"]=="COMPILED":
            result["generated"]=compile_case(key(owner)+"-generated",changed_group)
        else:
            result["generated"]={"state":"BLOCKED_BY_STOCK_BASELINE"}
        results[key(owner)]=result
        print(json.dumps({"ownerCompile":key(owner),"result":result}),flush=True)
    require(any(key(owner) in {"digitalvixencore","dvcore"} for owner in owner_imports)
            and any(name in results for name in ("digitalvixencore","dvcore")),
            "BATCH_DIGITALVIXEN_OWNER_COVERAGE_MISSING")
    print(json.dumps({"combinedUnresolvedImportFamiliesHeuristic":
        missing_imports(set(owner_imports))}),flush=True)
    repeat_before=digest_tree(composed)
    _,repeat=run("repeat",composed.parent.parent)
    require(repeat_before==digest_tree(composed),"BATCH_REPEAT_MUTATED_SOURCE")
    print(json.dumps({"canonicalRepeat":summary(repeat),"compilerResults":results,
                      "gameplayValidated":False}),flush=True)
    require(repeat["appliedEdits"]==0,"BATCH_REPEAT_NOT_IDEMPOTENT")
    require(all(v.get("generated",{}).get("state") not in {"PROOF_FAILED","COMPILER_REJECTED","SOURCE_COLLISION"}
                for v in results.values()),"BATCH_GENERATED_OWNER_COMPILER_FAILED")
    require(results["generatedCombined"]["state"] in {"COMPILED","BLOCKED_BY_STOCK_BASELINE"},
            "BATCH_COMBINED_COMPILER_FAILED")
    return {"first":summary(manifest),"repeat":summary(repeat),"compilerResults":results}

results={"providersOnly":compile_case("providers")}
if replacement_compile:
    inputs=Path(sys.argv[5]).resolve()
    require(results["providersOnly"]["state"]=="COMPILED","REPLAY_PROVIDER_BASELINE_FAILED")
    generated=inputs/"generated"
    require(generated.is_dir(),"REPLAY_GENERATED_INPUT_MISSING")
    cases={}
    for owner in sorted(generated.iterdir()):
        require(owner.is_dir() and re.fullmatch(r"[a-z0-9-]+",owner.name),"REPLAY_COMPILER_OWNER_INVALID")
        before=inputs/"stock"/owner.name
        require(before.is_dir(),"REPLAY_COMPILER_STOCK_INPUT_MISSING")
        stock_result=compile_case("replacement-"+owner.name+"-stock",extra=before)
        after_result=compile_case("replacement-"+owner.name+"-generated",extra=owner)
        cases[owner.name]={"stock":stock_result,"generated":after_result}
    require(bool(cases),"REPLAY_COMPILER_NO_CASES")
    summary={"syntheticCapture":True,"gameplayValidated":False,"providerBaseline":results["providersOnly"],"cases":cases}
    (work/"replacement-compiler-summary.json").write_text(json.dumps(summary,indent=2),encoding="utf-8")
    print(json.dumps(summary),flush=True)
    require(identities==[digest_tree(x) for x in identity_roots],"SOURCE_DRIFT")
    # Distinguish an existing author/dependency failure from a generated regression.
    require(all(v["generated"]["state"]=="COMPILED" for v in cases.values() if v["stock"]["state"]=="COMPILED"),"REPLAY_GENERATED_COMPILER_REGRESSION")
    require(all(v["stock"]["state"]=="COMPILED" and v["generated"]["state"]=="COMPILED" for v in cases.values()),"REPLAY_COMPILER_PROOF_INCOMPLETE")
    sys.exit(0)
if stock_check:
    from stock_mod_compatibility import run
    from legacy_stock_inputs import prepare_legacy_inputs
    compiler31,_,cache31,old_providers=prepare_legacy_inputs(private,work/"legacy-stock")
    # Keep old and new providers isolated. Never transplant CP2.31 providers
    # into the CP2.5 target or interpret failed baseline as mod incompatibility.
    legacy_stage=work/"legacy-stock-provider-layout"
    legacy_stage.mkdir()
    shutil.copytree(old_providers,legacy_stage/"red4ext/plugins")
    old_inputs=(cache31,compiler31,"0.5.31",legacy_stage)
    def compile_legacy(name,sources=None,external=None):
        return compile_case(name,sources,external,legacy_inputs=old_inputs)
    legacy_baseline=compile_legacy("legacy-stock-provider-control")
    run(private, work, Path(sys.argv[5]).resolve(), results["providersOnly"],
        compile_case, evidence, core_frameworks(), compile_legacy, legacy_baseline, providers)
    require(identities==[digest_tree(x) for x in identity_roots],"SOURCE_DRIFT")
    sys.exit(0)
if uploaded:
    require(any(original.rglob("*.reds")), "UPLOADED_SCRIPT_BATCH_EMPTY")
    results["uploadedStockWithUpdatedProviders"] = (
        compile_case("uploaded-stock", original)
        if results["providersOnly"]["state"] == "COMPILED"
        else {"state": "BLOCKED_BY_PROVIDER_BASELINE"})
    generation=stage_uploaded_batch(original) if results["providersOnly"]["state"]=="COMPILED" else None
    require(identities==[digest_tree(x) for x in identity_roots], "SOURCE_DRIFT")
    print(json.dumps({"schema":"gco.cp25.uploaded-stock-proof.v1",
                      "sourceFiles":len(list(original.rglob("*.reds"))),
                      "results":results,"originalSourcesUnchanged":True,
                      "canonicalGeneration":generation,
                      "generatedOutputValidated":bool(generation and generation["compilerResults"]["generatedCombined"]["state"]=="COMPILED"),
                      "gameplayValidated":False}),flush=True)
    require(not any(x["state"]=="PROOF_FAILED" for x in results.values()),
            "UPLOADED_STOCK_PROOF_INFRASTRUCTURE_FAILED")
    sys.exit(0)
# A failed dependency baseline makes a full stack test uninterpretable.
if results["providersOnly"]["state"]=="COMPILED":
    results["originalWithUpdatedProviders"]=compile_case("original",original)
    results["postGenericWithUpdatedProviders"]=compile_case("postgeneric",post)
else:
    results["originalWithUpdatedProviders"]={"state":"BLOCKED_BY_PROVIDER_BASELINE"}
    results["postGenericWithUpdatedProviders"]={"state":"BLOCKED_BY_PROVIDER_BASELINE"}
require(identities==[digest_tree(x) for x in (original,post,providers)],"SOURCE_DRIFT")
# Compare historical provider roots to updated ones, never reuse missing old DLLs or scripts.
with zipfile.ZipFile(private/"Compiler/plugins.zip") as z:
    oldpaths=[safe_parts(i.filename) for i in z.infolist() if not i.is_dir() and i.filename.lower().endswith(".reds")]
anchors={parts[:k] for parts in oldpaths for k in range(len(parts)-2) if parts[k:k+2]==("Codeware","Scripts")}
require(len(anchors)==1,"LEGACY_PROVIDER_ROOT_UNPROVEN")
prefix=next(iter(anchors))
oldowners={p[len(prefix)].casefold() for p in oldpaths if p[:len(prefix)]==prefix and len(p)>len(prefix)+1}
newowners={n.casefold() for e in evidence for n in e["scriptProviderFolders"]}
summary={"schema":"gco.cp25.updated-provider-proof.v1","providers":evidence,"results":results,
         "historicalProviderCount":len(oldowners),"historicalProviderFoldersCovered":len(oldowners&newowners),
         "historicalProviderFoldersMissing":len(oldowners-newowners),
         "originalSourcesUnchanged":True,"nativeRuntimeValidated":False,"gameplayValidated":False,"generatedOutputValidated":False}
(work/"provider-summary.json").write_text(json.dumps(summary,indent=2),encoding="utf-8")
print(json.dumps(summary),flush=True)
require(not any(x["state"]=="PROOF_FAILED" for x in results.values()),"PROVIDER_PROOF_INFRASTRUCTURE_FAILED")
