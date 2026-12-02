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
from lupa.luajit21 import LuaRuntime

resolver, source, work = (Path(p).resolve() for p in sys.argv[1:])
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
    lines = len(init.read_text(encoding="utf-8-sig").splitlines())
    callbacks = [
        {"registrationId": i, "owner": owner, "infrastructure": False,
         "kind": kind, "target": target,
         "source": {"file": "init.lua", "lineStart": 1, "lineEnd": lines},
         "callsPerSecond": 120, "exclusiveMsPerSecond": 20,
         "globalWorkSharePct": 10, "familyWorkSharePct": 100,
         "avgExclusiveUs": 166.6, "maxExclusiveMs": 1, "spikeCount": 0}
        for i, (kind, target) in enumerate(
            [("event", "onUpdate")] + ([] if owner == "GigCore" else
            [("Observe", "PlayerPuppet::OnAction")]), 1)]
    cap.mkdir()
    (cap / "CET_Resolver_Input.json").write_text(json.dumps(
        {"schemaVersion": "2.0", "callbacks": callbacks, "optimizerEvidence": []}),
        encoding="utf-8")

def lua_failure(data):
    # Parse bytes just as LuaJIT does; avoid imposing UTF-8 on author string
    # literals. Strip only the optional UTF-8 BOM, as CET's text loader does.
    lua = LuaRuntime(encoding=None)
    check = lua.eval(b"function(s) local f,e=loadstring(s); return f~=nil,e end")
    ok, err = check(data.removeprefix(b"\xef\xbb\xbf"))
    if ok:
        return None
    msg = (err or b"").decode("utf-8", errors="replace")
    # Never publish LuaJIT's default chunk name (contains source) or its
    # offending token. Preserve only the parser location and error class.
    location = re.search(r"\]:(\d+):|:(\d+):", msg)
    line = int(next(x for x in location.groups() if x)) if location else 0
    categories = (
        ("too many local variables", "LOCAL_LIMIT"),
        ("more than 200 local variables", "LOCAL_LIMIT"),
        ("too many upvalues", "UPVALUE_LIMIT"),
        ("function or expression too complex", "COMPLEXITY_LIMIT"),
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
        try:
            error = json.loads((case / "stderr.raw").read_bytes().decode("utf-8-sig"))
            message = error.get("error", "") if error.get("ok") is False else ""
        except (ValueError, UnicodeError, AttributeError):
            message = ""
        diagnostic = safe_reason(message)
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
              "explicitlySkipped": skipped, "luaSyntaxFiles": 0, "nonModOutputFiles": 0}
    archive = info.get("ZipPath")
    require(not applied or archive, owner + ":SEMANTIC_OUTPUT_MISSING")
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
                if overlay and not syntax_failures:
                    target = mods.joinpath(*parts[len(PREFIX):])
                    require(target.resolve().is_relative_to(mods), owner + ":OVERLAY_ESCAPE")
                    target.parent.mkdir(parents=True, exist_ok=True)
                    target.write_bytes(data)
        if syntax_failures:
            print(json.dumps({"owner":owner,"case":name,"applied":applied,
                              "syntaxFailures":syntax_failures}),flush=True)
            raise RuntimeError(owner + ":" + name + ":EMITTED_LUAJIT_SYNTAX_FAILURE")
    if applied:
        require(report["luaSyntaxFiles"] > 0, owner + ":NO_EMITTED_LUA")
    return report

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
        repeat = run_case(owner, "repeat", mods, cap)
        summary[owner]["repeat"] = repeat
        require(not repeat["applied"], owner + ":REPEATED_SEMANTIC_GENERATION")
    except (RuntimeError, subprocess.TimeoutExpired) as exc:
        # Only our fixed error categories are suitable for public logs.
        errors.append(str(exc) if isinstance(exc, RuntimeError) else owner + ":TIMEOUT")
require(snapshot(source) == original, "PRIVATE_BATCH_SOURCE_MUTATED")
print(json.dumps({"syntheticAdmission": True, "gameplayValidated": False,
                  "fullAcceptance": False, "owners": summary, "errors": errors}))
require(not errors, "BATCH_GENERATION_OR_REPEAT_FAILED")
