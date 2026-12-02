"""CI-only historical corpus comparison; reuse SCC owner API, never modify originals.

Top-level source groups are discovery units, not necessarily independently
installable mods. Compilation failure is not a finding of mod incompatibility.
All raw compiler diagnostics and source paths stay in the disposable workspace.
"""
from collections import Counter
from concurrent.futures import ThreadPoolExecutor
import hashlib
import json
from pathlib import Path, PurePosixPath
import re
import shutil
import subprocess
import sys
import zipfile

private, work, dll = (Path(p).resolve() for p in sys.argv[1:])
def require(ok, reason):
    if not ok:
        raise RuntimeError(reason)

def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()

def members(archive):
    with zipfile.ZipFile(archive) as z:
        return [i.filename.replace("\\", "/") for i in z.infolist() if not i.is_dir()]

def extract_named(archive, name, dest):
    with zipfile.ZipFile(archive) as z:
        hits = [i for i in z.infolist() if not i.is_dir() and
                PurePosixPath(i.filename.replace("\\", "/")).name == name]
        require(len(hits) == 1, "LEGACY_FIXTURE_MEMBER_AMBIGUOUS_" + name)
        dest.parent.mkdir(parents=True, exist_ok=True)
        dest.write_bytes(z.read(hits[0]))
    return dest

def safe_path(parts):
    return all(p not in ("", ".", "..") and ":" not in p for p in parts)

def copy_reds(src, dst):
    for p in src.rglob("*.reds"):
        require(p.is_file() and not p.is_symlink(), "LEGACY_SOURCE_NOT_REGULAR")
        rel = p.relative_to(src)
        target = dst / rel
        target.parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(p, target)

def digest_tree(root):
    h = hashlib.sha256()
    for f in sorted(root.rglob("*.reds"), key=lambda p:p.relative_to(root).as_posix().lower()):
        h.update(f.relative_to(root).as_posix().encode())
        h.update(b"\0")
        h.update(bytes.fromhex(sha(f)))
    return h.hexdigest()

legacy = private / "Compiler"
compiler31 = extract_named(legacy / "ssc.zip", "scc_lib.dll", work / "compiler31/scc_lib.dll")
require(sha(compiler31) == "49eb60a3613c990cd13b6136e827a74f9f64ad68e2f911d8c93e4e3d3f53c100", "LEGACY_SCC_HASH_MISMATCH")
exe31 = extract_named(legacy / "ssc.zip", "scc.exe", work / "compiler31/scc.exe")
require(sha(exe31) == "da2c0de580173010c907a05fdd2f3cd2430d6e62bf748339d65060118ae32edd", "LEGACY_SCC_EXE_HASH_MISMATCH")
cache31 = extract_named(legacy / "finalCLEANbaseline.zip", "final.redscripts", work / "cache31/final.redscripts")
# The old full-stack CI uses an effective REDmod cache, not necessarily vanilla.
# This is a separate historical control; never substitute it for CP2.5.
cache31_effective = extract_named(legacy / "final.redscripts.zip", "final.redscripts", work / "cache31-effective/final.redscripts")
cache32 = work / "installed/r6/cache/final.redscripts"
compiler32 = work / "compiler/scc_lib.dll"
require(sha(cache32) == "b78043064ae90fb80861b0d885d1c8dbcd22070f1db71f20664d19f2d83c4aac", "CP25_CACHE_HASH_MISMATCH")
require(sha(compiler32) == "114851d192ec815119bbfa2272da572bf026fea8e5c0a910a4c8ad84b877dc09", "CP25_COMPILER_HASH_MISMATCH")
original = private / "r6/scripts"
postgeneric = private / "base_after_generic/r6/scripts"
require(original.is_dir() and postgeneric.is_dir(), "LEGACY_SOURCE_CORPUS_MISSING")
orig_identity, generic_identity = digest_tree(original), digest_tree(postgeneric)
groups = sorted([p for p in original.iterdir() if (p.is_dir() and any(p.rglob("*.reds"))) or (p.is_file() and p.suffix.lower()==".reds")], key=lambda p:p.name.lower())
require(len(groups) > 100, "LEGACY_CORPUS_INCOMPLETE")
# Locate the actual historical plugin archive root using the existing Codeware
# layout contract, then copy only .reds members from every provider.
provider_root = work / "historical-providers"
archive = legacy / "plugins.zip"
with zipfile.ZipFile(archive) as z:
    entries = [(i, PurePosixPath(i.filename.replace("\\", "/")).parts)
               for i in z.infolist() if not i.is_dir() and i.filename.lower().endswith(".reds")]
    anchors = {parts[:k] for _,parts in entries for k in range(len(parts)-2)
               if parts[k:k+2] == ("Codeware","Scripts")}
    require(len(anchors) == 1, "LEGACY_PROVIDER_ROOT_UNPROVEN")
    prefix = next(iter(anchors))
    seen = set()
    for member,parts in entries:
        require(safe_path(parts), "LEGACY_PROVIDER_PATH_UNSAFE")
        if parts[:len(prefix)] != prefix or len(parts) < len(prefix)+2:
            continue
        rel = parts[len(prefix):]
        key = "/".join(rel).lower()
        require(key not in seen, "LEGACY_PROVIDER_PATH_COLLISION")
        seen.add(key)
        target = provider_root.joinpath(*rel)
        target.parent.mkdir(parents=True, exist_ok=True)
        target.write_bytes(z.read(member))
require((provider_root / "Codeware/Scripts").is_dir(), "LEGACY_CODEWARE_MISSING")
provider_files = len(list(provider_root.rglob("*.reds")))
provider_identity = digest_tree(provider_root)

def compile_case(case_id, sources, version, base, compiler, providers=False, single=None):
    """Run actual SCC in an independent isolated root, return sanitized evidence."""
    root = work / "cases" / case_id
    sandbox = root / "source"
    scripts = sandbox / "r6/scripts"
    scripts.mkdir(parents=True)
    (sandbox / ".grsp-r6-workspace").write_text("GRSP_R6_ISOLATED_WORKSPACE", encoding="ascii")
    cache = sandbox / "r6/cache/final.redscripts"
    cache.parent.mkdir(parents=True)
    shutil.copyfile(base, cache)
    expected_cache = sha(base)
    if sources is not None:
        copy_reds(sources, scripts)
    if single is not None:
        if single.is_dir():
            copy_reds(single, scripts / single.name)
        else:
            shutil.copyfile(single, scripts / single.name)
    external = sandbox / "red4ext/plugins"
    if providers:
        copy_reds(provider_root, external)
    report = root / "result.json"
    args = ["dotnet", str(dll), "scc-headless", "--workspace", str(sandbox),
            "--r6", str(sandbox / "r6"), "--cache", str(cache),
            "--compiled", str(cache)+".modded", "--scc-native", str(compiler),
            "--scc-version", version, "--out", str(report), "--log", str(root/"errors.txt")]
    if providers:
        args += ["--external-scripts", str(external)]
    try:
        with (root/"console.raw").open("wb") as stream:
            try:
                status = subprocess.run(args, stdout=stream, stderr=subprocess.STDOUT, timeout=90).returncode
            except subprocess.TimeoutExpired:
                return {"state":"TIMEOUT","version":version,"actualScc":False}
        e = json.loads(report.read_text(encoding="utf-8-sig")) if report.is_file() else {}
        unchanged = sha(cache) == expected_cache
        require(unchanged, "LEGACY_PROBE_CACHE_MUTATED")
        actual = e.get("compilerVersion") == version
        ok = status == 0 and actual and e.get("success") is True and e.get("generatedOutputPresent") is True and e.get("originalCacheUnchanged") is True and e.get("generatedOutputBytes",0) >= 1048576
        state = "COMPILED" if ok else ("COMPILER_REJECTED" if actual and e.get("success") is False else "PROOF_FAILED")
        codes = {k:v for k,v in e.get("errorCodeCounts",{}).items() if re.fullmatch(r"\[[A-Z0-9_]+\]",k) and isinstance(v,int)}
        # Native log content can contain proprietary paths and source text.
        # Only count standardized diagnostic categories; never print symbols.
        native_codes = Counter()
        for log in (sandbox/"r6/logs").glob("*.log"):
            for code in re.findall(r"\[([A-Z][A-Z0-9_]+)\]",log.read_text(encoding="utf-8",errors="replace")):
                if code not in {"INFO","WARN","DEBUG","ERROR","TRACE"}:
                    native_codes[code] += 1
        return {"state":state,"version":version,"actualScc":actual,"originalCacheUnchanged":unchanged,
                "outputBytes":e.get("generatedOutputBytes",0),"errorCodeCounts":codes,
                "nativeDiagnosticCodeCounts":dict(native_codes),"elapsedSeconds":e.get("elapsedSeconds")}
    finally:
        shutil.rmtree(root)

targets = {"231-vanilla":("0.5.31",cache31,compiler31),
           "231-effective":("0.5.31",cache31_effective,compiler31),
           "25-vanilla":("0.5.32",cache32,compiler32)}
results = {}
for key,target in targets.items():
    results[key] = {}
    for scope,src,providers in [("empty",None,False),("providers-only",None,True),
                               ("original-with-providers",original,True),
                               ("postgeneric-with-providers",postgeneric,True)]:
        results[key][scope]=compile_case(key+"-"+scope,src,*target,providers=providers)
    print(json.dumps({"target":key,"baseline":results[key]}),flush=True)
require(results["231-vanilla"]["empty"]["state"]=="COMPILED" and results["25-vanilla"]["empty"]["state"]=="COMPILED",
        "LEGACY_BASELINE_COMPILER_CONTROL_FAILED")
# Compare individual discovered groups under *identical* provider sets.
# If legacy providers fail either vanilla control, do not poison every group
# with the same global error: probe dependency-free only, and label that scope.
provider_pair = all(results[k]["providers-only"]["state"]=="COMPILED" for k in ("231-vanilla","25-vanilla"))
def probe(item):
    index,group=item
    states = []
    for key in ("231-vanilla","25-vanilla"):
        states.append(compile_case("group-%04d-%s"%(index,key),None,*targets[key],providers=provider_pair,single=group)["state"])
    return {"index":index,"group":group.name,"files":len(list(group.rglob("*.reds"))) if group.is_dir() else 1,
            "231":states[0],"25":states[1]}
# Bounded workers, same input profile and actual separate SCC process.
with ThreadPoolExecutor(max_workers=2) as pool:
    details=list(pool.map(probe,enumerate(groups)))
counts=Counter((x["231"],x["25"]) for x in details)
# Private detail intentionally remains on runner only; no uploaded raw inventory.
(work/"private-group-results.json").write_text(json.dumps(details,indent=2),encoding="utf-8")
require(digest_tree(original)==orig_identity and digest_tree(postgeneric)==generic_identity and digest_tree(provider_root)==provider_identity,
        "LEGACY_PROBE_SOURCE_DRIFT")
summary={"schema":"gco.cp25.legacy-corpus.v1","originalFiles":len(list(original.rglob("*.reds"))),
         "postGenericFiles":len(list(postgeneric.rglob("*.reds"))),"sourceGroups":len(groups),
         "providerFiles":provider_files,"groupProbeScope":"historical-providers" if provider_pair else "no-external-providers",
         "pairedGroupResults":[{"231":a,"25":b,"groups":n} for (a,b),n in sorted(counts.items())],
         "originalSourcesUnchanged":True,"modCompatibilityProven":False,"gameplayProven":False,
         "generated25OutputProven":False,"fullStackBaselines":results}
(work/"legacy-summary.json").write_text(json.dumps(summary,indent=2),encoding="utf-8")
print(json.dumps(summary),flush=True)
require(not any(s in {"TIMEOUT","PROOF_FAILED"} for pair in counts for s in pair),
        "LEGACY_GROUP_PROBE_INFRASTRUCTURE_FAILURE")
print("PASS paired historical source compatibility experiment; compiler rejections are findings, not gameplay verdicts")
