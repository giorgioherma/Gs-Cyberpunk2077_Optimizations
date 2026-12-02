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
if len(sys.argv) != (5 if uploaded else 4):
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
    evidence.append({"owner":pin["owner"],"tag":pin["tag"],"assetSha256":pin["sha256"],"sourceFiles":count,
                     "scriptProviderFolders":sorted(plugin_names),"authorClaim":pin["claim"],"evidence":pin["evidence"]})
    print(json.dumps(evidence[-1]),flush=True)
require(any(providers.rglob("*.reds")),"NO_PROVIDER_SOURCES")
original=private/("1_batch_of_mods_for_2.5/r6/scripts" if uploaded else "r6/scripts")
post=private/"base_after_generic/r6/scripts"
require(original.is_dir() and (uploaded or post.is_dir()),"CORPUS_MISSING")
identity_roots=(original,providers) if uploaded else (original,post,providers)
identities=[digest_tree(x) for x in identity_roots]
def compile_case(name,sources=None):
    root=work/("case-"+name); sandbox=root/"isolated"; scripts=sandbox/"r6/scripts"
    scripts.mkdir(parents=True)
    (sandbox/".grsp-r6-workspace").write_text("GRSP_R6_ISOLATED_WORKSPACE",encoding="ascii")
    cache=sandbox/"r6/cache/final.redscripts";cache.parent.mkdir(parents=True)
    shutil.copyfile(base,cache)
    if sources: copy_tree(sources,scripts)
    # Exact overlapping paths must be identical; no silent old-provider overwrite.
    try:
        copy_tree(providers/"r6/scripts",scripts)
        ext=sandbox/"red4ext/plugins"
        copy_tree(providers/"red4ext/plugins",ext)
    except RuntimeError as ex:
        if str(ex)=="PROVIDER_SOURCE_COLLISION":
            shutil.rmtree(root)
            return {"state":"SOURCE_COLLISION","actualScc":False}
        raise
    report=root/"result.json"
    args=["dotnet",str(dll),"scc-headless","--workspace",str(sandbox),"--r6",str(sandbox/"r6"),
          "--cache",str(cache),"--compiled",str(cache)+".modded","--scc-native",str(native),"--scc-version","0.5.32",
          "--out",str(report),"--log",str(root/"errors.txt")]
    if ext.is_dir() and any(ext.rglob("*.reds")):args+=["--external-scripts",str(ext)]
    try:
        with (root/"console.raw").open("wb") as stream:
            status=subprocess.run(args,stdout=stream,stderr=subprocess.STDOUT,timeout=120).returncode
        e=json.loads(report.read_text(encoding="utf-8-sig")) if report.is_file() else {}
        require(sha(cache)==sha(base),"CACHE_MUTATED")
        actual=e.get("compilerVersion")=="0.5.32"
        ok=status==0 and actual and e.get("success") is True and e.get("generatedOutputPresent") is True and e.get("originalCacheUnchanged") is True and e.get("generatedOutputBytes",0)>=1048576
        codes=Counter()
        for log in (sandbox/"r6/logs").glob("*.log"):
            codes.update(c for c in re.findall(r"\[([A-Z][A-Z0-9_]+)\]",log.read_text(encoding="utf-8",errors="replace")) if c not in {"INFO","WARN","DEBUG","ERROR","TRACE"})
        return {"state":"COMPILED" if ok else "COMPILER_REJECTED" if actual and e.get("success") is False else "PROOF_FAILED",
                "actualScc":actual,"outputBytes":e.get("generatedOutputBytes",0),"cacheUnchanged":True,
                "nativeDiagnosticCodeCounts":dict(codes),"elapsedSeconds":e.get("elapsedSeconds")}
    finally:
        shutil.rmtree(root)
results={"providersOnly":compile_case("providers")}
if uploaded:
    require(any(original.rglob("*.reds")), "UPLOADED_SCRIPT_BATCH_EMPTY")
    results["uploadedStockWithUpdatedProviders"] = (
        compile_case("uploaded-stock", original)
        if results["providersOnly"]["state"] == "COMPILED"
        else {"state": "BLOCKED_BY_PROVIDER_BASELINE"})
    require(identities==[digest_tree(x) for x in identity_roots], "SOURCE_DRIFT")
    print(json.dumps({"schema":"gco.cp25.uploaded-stock-proof.v1",
                      "sourceFiles":len(list(original.rglob("*.reds"))),
                      "results":results,"originalSourcesUnchanged":True,
                      "generatedOutputValidated":False,"gameplayValidated":False}),flush=True)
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
