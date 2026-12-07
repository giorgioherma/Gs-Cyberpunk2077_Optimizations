"""First-pass compatibility discovery using the existing CET generator.

Inputs are the pinned private user-supplied extracted package tree. The
synthetic callback fixture is admission evidence only, not a measured capture.
Missing rules are findings, not compatibility verdicts. Raw sources and
diagnostics remain inside the disposable CI workspace.
"""
import base64
import gzip
import hashlib
import json
import re
from pathlib import Path, PurePosixPath
import shutil
import subprocess
import sys
import zipfile

resolver, source, work, parser = (Path(p).resolve() for p in sys.argv[1:])
EXE = resolver / "G-CET-Resolver.exe"
PREFIX = ("bin", "x64", "plugins", "cyber_engine_tweaks", "mods")
OWNERS = {
    "AutoLoot": ("autoloot", "autoloot-world-pin-and-early-distance"),
    "GigCore": ("gigcore-blackboard-once",),
    "immersive_third_person": ("immersive-third-person", "immersive-third-person-action-routing",
                               "immersive-third-person-dedra-toggle-signal"),
}
def require(ok, code):
    if not ok:
        raise RuntimeError(code)

def snapshot(root):
    return {p.relative_to(root).as_posix(): hashlib.sha256(p.read_bytes()).hexdigest()
            for p in root.rglob("*") if p.is_file()}

def evidence(owner, mods, cap):
    init = mods / owner / "init.lua"
    lines = init.read_text(encoding="utf-8-sig").splitlines()
    callbacks = []
    # Real source-boundary fixture, not whole-file callback spans.
    for i, (kind, target, pattern) in enumerate([
        ("event", "onUpdate", r"""^([ \t]*)registerForEvent\s*\(\s*['"]onUpdate['"]\s*,\s*function\s*\("""),
    ] + ([] if owner == "GigCore" else [
        ("Observe", "PlayerPuppet::OnAction",
         r"""^([ \t]*)Observe\s*\(\s*['"]PlayerPuppet['"]\s*,\s*['"]OnAction['"]\s*,\s*function\s*\(""")]), 1):
        openings = [(j, m) for j, line in enumerate(lines) if (m := re.match(pattern, line))]
        require(len(openings) == 1, owner + ":FIXTURE_CALLBACK_AMBIGUOUS")
        start, match = openings[0]
        close = re.compile(r"^" + re.escape(match.group(1)) + r"end\s*\)\s*;?\s*(?:--.*)?$")
        end = next((j for j in range(start+1,len(lines)) if close.match(lines[j])), None)
        require(end is not None, owner + ":FIXTURE_CALLBACK_UNBOUNDED")
        callbacks.append({"registrationId":i,"owner":owner,"infrastructure":False,
            "kind":kind,"target":target,
            "source":{"file":"init.lua","lineStart":start+1,"lineEnd":end+1},
            "callsPerSecond":120,"exclusiveMsPerSecond":20,
            "globalWorkSharePct":10,"familyWorkSharePct":100,
            "avgExclusiveUs":166.6,"maxExclusiveMs":1,"spikeCount":0})
    cap.mkdir()
    (cap / "CET_Resolver_Input.json").write_text(json.dumps(
        {"schemaVersion": "2.0", "callbacks": callbacks, "optimizerEvidence": []}),
        encoding="utf-8")

def lua_failure(data):
    # CET 1.38.1 uses OpenResty 2.1-20230119, GC64, Lua 5.2 compatibility,
    # and 120 upvalues. Standard Lupa LuaJIT is NOT that parser dialect.
    # Load bytes without executing author chunks; no source in diagnostics.
    check = ('local data=io.read("*a"); local f,e=loadstring(data,"@source.lua"); '
             'if not f then io.stderr:write("SYNTAX:",e); os.exit(1) end')
    p = subprocess.run([str(parser), "-e", check],
                       input=data.removeprefix(b"\xef\xbb\xbf"),
                       capture_output=True, timeout=30)
    if p.returncode == 0:
        require(not p.stderr, "LUA_PARSER_UNEXPECTED_STDERR")
        return None
    require(p.returncode == 1 and p.stderr.startswith(b"SYNTAX:"),
            "CET_LUA_PARSER_EXECUTION_FAILED")
    msg = p.stderr.decode("utf-8", errors="replace")
    location = re.search(r"source\.lua:(\d+):", msg)
    line = int(location.group(1)) if location else 0
    categories = (
        ("local variables", "LOCAL_LIMIT"),
        ("upvalues", "UPVALUE_LIMIT"),
        ("too complex", "COMPLEXITY_LIMIT"),
        ("unfinished string", "UNFINISHED_STRING"),
        ("unfinished long", "UNFINISHED_LONG_LITERAL"),
        ("unexpected symbol", "UNEXPECTED_SYMBOL"),
        ("expected", "EXPECTED_TOKEN"),
        ("malformed", "MALFORMED_LITERAL"),
        ("ambiguous syntax", "AMBIGUOUS_SYNTAX"),
        ("cannot load", "CHUNK_LOAD_REFUSAL"),
    )
    category = next((code for phrase, code in categories if phrase in msg),
                    "OTHER_PARSE_FAILURE")
    return {"category": category, "line": line}

def verify_parser():
    require(parser.is_file(), "CET_LUA_PARSER_MISSING")
    values = ["v"+str(i) for i in range(80)]
    text = "local "+",".join(values)+"\nlocal function f(); return "+ "+".join(values)+" end\nreturn f"
    require(lua_failure(text.encode()) is None,"CET_LUA52_OR_OPENRESTY_UPVALUES_MISMATCH")
    too_many = "local "+",".join("v"+str(i) for i in range(201))
    error = lua_failure(too_many.encode())
    require(error and error["category"]=="LOCAL_LIMIT","CET_LUA_LOCAL_LIMIT_MISMATCH")

def safe_file(path, owner):
    # Recognized public owner entrypoints and fixed runtime names only.
    names = {owner + "/init.lua", owner + "/api.lua", owner + "/modules/logic.lua",
             owner + "/core/marker.lua", owner + "/core/npc.lua", "0-Engine/init.lua"}
    return path if path in names else ("file-" + hashlib.sha256(path.encode()).hexdigest()[:12])

def safe_reason(message):
    # Exact fixed messages / controlled injector anchor labels only. Unknown
    # errors are not silently accepted and are never dumped with private data.
    prefixes = {
        "The resolver produced no applicable generic or source-proven semantic transforms. No ZIP was generated.": "NO_APPLICABLE_TRANSFORMS",
        "Final Lua validation refused ": "FINAL_LUA_LOCAL_LIMIT",
        "Resolver output unexpectedly targets fixed runtime file: ": "FIXED_RUNTIME_COLLISION",
        "CET mods folder was not found:": "MODS_ROOT_MISSING",
        "This pass needs the G-CET RED4ext native location/player": "NATIVE_RUNTIME_REQUIRED",
        "The effective 0-Engine runtime cannot be safely composed:": "FRAMEWORK_COMPOSITION_FAILED",
        "An item with the same key has already been added.": "DUPLICATE_KEY",
        "Sequence contains more than one matching element": "DUPLICATE_MATCH",
        "Collection was modified": "COLLECTION_MUTATED",
        "Index was outside the bounds": "INDEX_OUT_OF_RANGE",
        "Could not uniquely find": "SOURCE_SCOPE_UNPROVEN",
        "The given key": "MISSING_KEY",
    }
    category = next((v for k,v in prefixes.items() if message.startswith(k)), "OTHER_RESOLVER_ERROR")
    # These are labels authored by our generators, not user source snippets.
    anchors = re.findall(r"(?:Current source no longer matches semantic anchor|Semantic anchor is ambiguous in current source|Current source no longer proves semantic OnAction structure): ([A-Za-z0-9 _/().-]{1,100})\.", message)
    refusals = []
    for rule in sorted({rule for rules in OWNERS.values() for rule in rules}):
        if "/" + rule + ":" in message:
            refusals.append(rule)
    # Frequently used fixed reasons in these reviewed source injectors.
    fixed = [phrase for phrase in (
        "GigCore original/shared-provider UI and PhotoMode getters are not uniquely proven.",
        "GigCore MapTags bridge stage missing author source.",
        "GigCore MapTags authoring state or call ownership drift.",
        "AutoLoot world-pin selection is ambiguous or partly rewritten; refusing to guess.",
        "AutoLoot radius-first ordering is missing or ambiguous; refusing to change inventories.",
        "AutoLoot known native action route/fallback changed.",
        "AutoLoot onInit not uniquely source-proven.",
        "AutoLoot onUpdate independent author setting wake changed.",
        "AutoLoot subscriber/source wake postconditions failed.",
    ) if phrase in message]
    return {"category":category,"anchors":anchors,"rules":refusals,"fixedReasons":fixed}

def run_case(owner, name, mods, cap, overlay=False):
    case = work / owner / name
    case.mkdir()
    before = snapshot(mods)
    with (case / "stderr.raw").open("wb") as err:
        proc = subprocess.run([str(EXE), "--capture", str(cap), "--mods", str(mods),
                               "--generate-pass", "--pass-output", str(case / "pass.zip"),
                               "--json"], stdout=subprocess.PIPE, stderr=err, timeout=180)
    (case / "stdout.raw").write_bytes(proc.stdout)
    require(before == snapshot(mods), owner + ":LIVE_SOURCE_MUTATED")
    if proc.returncode != 0:
        error = {}
        for line in (case/"stderr.raw").read_bytes().decode("utf-8-sig",errors="replace").splitlines():
            try:
                row=json.loads(line)
                if isinstance(row,dict) and row.get("ok") is False:
                    error=row
            except ValueError:
                continue
        message = error.get("error","")
        diagnostic = safe_reason(message)
        et = error.get("errorType","")
        if isinstance(et,str) and re.fullmatch(r"[A-Za-z0-9_.+]{1,160}",et):
            diagnostic["errorType"]=et
        diagnostic["ownerFrames"]=[v for v in error.get("ownerFrames",[])
            if isinstance(v,str) and re.fullmatch(r"GCETRuntimeProfiler\.[A-Za-z0-9_.+<>|-]{1,200}",v)][:6]
        diagnostic["messagePresent"]=bool(message)
        print(json.dumps({"owner":owner,"case":name,"resolverExit":proc.returncode,
                          "diagnostic":diagnostic}),flush=True)
        # The production CLI deliberately returns 1 and emits no zip when
        # fully optimized. Accept ONLY that explicit outcome on repeat,
        # without an injector refusal or any generated files. A stock no-op
        # or a refused repeat still requires investigation and remains red.
        if (name == "repeat" and message ==
                "The resolver produced no applicable generic or source-proven semantic transforms. No ZIP was generated."
                and not (case / "pass.zip").exists() and not (case / "pass.json").exists()):
            return {"applied":[],"notEmitted":sorted(OWNERS[owner]),
                    "explicitlySkipped":[],"luaSyntaxFiles":0,"noNewTransforms":True}
        raise RuntimeError(owner + ":" + name + ":" + diagnostic["category"])
    try:
        result = json.loads(proc.stdout.decode("utf-8-sig"))
    except (ValueError, UnicodeError):
        raise RuntimeError(owner + ":" + name + ":RESOLVER_JSON_MISSING") from None
    require(result.get("ok") is True, owner + ":" + name + ":RESOLVER_FAILED")
    info = result.get("pass") or {}
    manifest_path = info.get("ManifestPath")
    manifest = json.loads(Path(manifest_path).read_text(encoding="utf-8-sig")) if manifest_path else {}
    expected = set(OWNERS[owner])
    applied = sorted({t["RuleId"] for t in manifest.get("transforms", [])
                      if t.get("type") == "SEMANTIC_RULE" and t.get("RuleId") in expected})
    skipped = sorted({t["RuleId"] for t in manifest.get("skipped", [])
                      if t.get("RuleId") in expected})
    report = {"applied": applied, "notEmitted": sorted(expected-set(applied)),
              "explicitlySkipped": skipped, "luaSyntaxFiles": 0, "nonModOutputFiles": 0,
              "changedModFiles": 0}
    report["skipDiagnostics"]=[{"rule":t["RuleId"],"diagnostic":safe_reason(str(t.get("reason","")))}
        for t in manifest.get("skipped",[]) if t.get("RuleId") in expected]
    archive = info.get("ZipPath")
    require(not applied or archive, owner + ":SEMANTIC_OUTPUT_MISSING")
    # This workflow intentionally publishes only the managed resolver. Do not
    # fabricate a DLL or admit native-only rewrites into its Lua-only output.
    require(not any(t.get("type") in (
        "NATIVE_PLAYER_VECTOR_LIVE", "NATIVE_PLAYER_POSITION_FRAME_DISPLAY",
        "NATIVE_EXACT_POSITION_EULER") for t in manifest.get("transforms", [])),
        owner + ":NATIVE_REWRITE_WITHOUT_PACKAGED_BACKEND")
    if manifest:
        require(manifest.get("nativeRuntime", {}).get("included") is False,
                owner + ":UNEXPECTED_NATIVE_PAYLOAD")
        require(manifest.get("nativeRuntime", {}).get("requiredByGeneratedSource") is False,
                owner + ":UNSATISFIED_NATIVE_DEPENDENCY")
    if archive:
        seen = set()
        syntax_failures = []
        with zipfile.ZipFile(archive) as z:
            for member in z.infolist():
                if member.is_dir():
                    continue
                raw = member.filename.replace("\\", "/")
                parts = PurePosixPath(raw).parts
                require(parts and not raw.startswith("/") and
                        all(x not in (".", "..") and ":" not in x for x in parts),
                        owner + ":UNSAFE_OUTPUT_PATH")
                key = "/".join(parts).casefold()
                require(key not in seen, owner + ":DUPLICATE_OUTPUT_PATH")
                seen.add(key)
                if tuple(x.lower() for x in parts[:len(PREFIX)]) != PREFIX:
                    report["nonModOutputFiles"] += 1
                    continue
                data = z.read(member)
                target = mods.joinpath(*parts[len(PREFIX):])
                require(target.resolve().is_relative_to(mods), owner + ":OVERLAY_ESCAPE")
                if len(parts)>len(PREFIX) and parts[len(PREFIX)].lower()!="0-engine" and (
                        not target.is_file() or target.read_bytes()!=data):
                    report["changedModFiles"] += 1
                if raw.lower().endswith(".lua"):
                    issue = lua_failure(data)
                    if issue:
                        relative = "/".join(parts[len(PREFIX):])
                        original_path = mods.joinpath(*parts[len(PREFIX):])
                        issue.update({"file":safe_file(relative,owner),
                                      "stock":lua_failure(original_path.read_bytes()) if original_path.is_file() else None})
                        syntax_failures.append(issue)
                    else:
                        report["luaSyntaxFiles"] += 1
        if syntax_failures:
            print(json.dumps({"owner":owner,"case":name,"applied":applied,
                              "syntaxFailures":syntax_failures}),flush=True)
            raise RuntimeError(owner + ":" + name + ":EMITTED_LUAJIT_SYNTAX_FAILURE")
        # Validate the ENTIRE overlay before modifying the disposable source tree.
        if overlay:
            with zipfile.ZipFile(archive) as z:
                for member in z.infolist():
                    if member.is_dir(): continue
                    parts=PurePosixPath(member.filename.replace("\\","/")).parts
                    if tuple(x.lower() for x in parts[:len(PREFIX)])!=PREFIX: continue
                    target=mods.joinpath(*parts[len(PREFIX):])
                    target.parent.mkdir(parents=True,exist_ok=True)
                    target.write_bytes(z.read(member))
    if applied:
        require(report["luaSyntaxFiles"] > 0, owner + ":NO_EMITTED_LUA")
    return report

verify_parser()
work.mkdir(parents=True, exist_ok=False)
original = snapshot(source)
summary = {}
errors = []
for owner in OWNERS:
    try:
        owner_work = work / owner
        mods = owner_work / "mods"
        shutil.copytree(source / owner, mods / owner)
        engine = mods / "0-Engine"
        engine.mkdir()
        (engine / "init.lua").write_bytes(gzip.decompress(base64.b64decode(
            (resolver / "runtime/0-Engine/fixed-init.lua.gz.b64").read_text().strip())))
        cap = owner_work / "capture"
        evidence(owner, mods, cap)
        stock = run_case(owner, "stock", mods, cap, overlay=True)
        summary[owner] = {"stock":stock}
        require(set(stock["applied"])==set(OWNERS[owner]), owner + ":EXPECTED_SEMANTIC_RULE_NOT_EMITTED")
        if owner == "AutoLoot":
            router = engine / "modules/G-CET/ActionRouter.lua"
            require(router.is_file(), "AUTOLOOT_ROUTER_MISSING")
            generated = (mods / owner / "init.lua").read_text(encoding="utf-8-sig")
            require(generated.count("decodeName = false") == 2, "AUTOLOOT_RAW_ROUTE_NOT_EMITTED")
            test = Path(__file__).with_name("ActionRouterRawWildcardContract.lua")
            # Exercise the actual emitted router using the same CET LuaJIT
            # interpreter as the source parser, not a second model.
            require("__gcetTypeSubscribers" in router.read_text(encoding="utf-8-sig"), "AUTOLOOT_ADAPTIVE_ROUTER_NOT_EMITTED")
            subprocess.run([str(parser), str(test), str(router), "adaptive"], check=True, timeout=30)
            require("__gcetBucketActive" in router.read_text(encoding="utf-8-sig"), "AUTOLOOT_ACTIVE_BUCKET_ROUTER_NOT_EMITTED")
            active_test = Path(__file__).with_name("ActionRouterAdaptiveDemandContract.lua")
            subprocess.run([str(parser), str(active_test), str(router)], check=True, timeout=30)
        repeat = run_case(owner, "repeat", mods, cap)
        summary[owner]["repeat"] = repeat
        require(not repeat["applied"] and repeat.get("changedModFiles",0)==0,
                owner + ":REPEATED_GENERATION")
    except (RuntimeError, subprocess.TimeoutExpired) as exc:
        # Only our fixed error categories are suitable for public logs.
        errors.append(str(exc) if isinstance(exc, RuntimeError) else owner + ":TIMEOUT")
require(snapshot(source) == original, "PRIVATE_BATCH_SOURCE_MUTATED")
print(json.dumps({"syntheticAdmission": True, "gameplayValidated": False,
                  "fullAcceptance": False, "owners": summary, "errors": errors}))
require(not errors, "BATCH_GENERATION_OR_REPEAT_FAILED")
