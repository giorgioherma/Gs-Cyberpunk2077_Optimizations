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
    try:
        result = json.loads(proc.stdout.decode("utf-8-sig"))
    except (ValueError, UnicodeError):
        raise RuntimeError(owner + ":RESOLVER_JSON_MISSING") from None
    require(result.get("ok") is True and proc.returncode == 0, owner + ":RESOLVER_FAILED")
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
        lua = LuaRuntime()
        compile_lua = lua.eval("function(s) local f,e=loadstring(s); assert(f,e) end")
        seen = set()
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
                    try:
                        compile_lua(data.decode("utf-8-sig"))
                    except Exception:
                        raise RuntimeError(owner + ":EMITTED_LUAJIT_SYNTAX_FAILURE") from None
                    report["luaSyntaxFiles"] += 1
                if overlay:
                    target = mods.joinpath(*parts[len(PREFIX):])
                    require(target.resolve().is_relative_to(mods), owner + ":OVERLAY_ESCAPE")
                    target.parent.mkdir(parents=True, exist_ok=True)
                    target.write_bytes(data)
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
        repeat = run_case(owner, "repeat", mods, cap)
        summary[owner] = {"stock": stock, "repeat": repeat}
        require(not repeat["applied"], owner + ":REPEATED_SEMANTIC_GENERATION")
    except (RuntimeError, subprocess.TimeoutExpired) as exc:
        # Only our fixed error categories are suitable for public logs.
        errors.append(str(exc) if isinstance(exc, RuntimeError) else owner + ":TIMEOUT")
require(snapshot(source) == original, "PRIVATE_BATCH_SOURCE_MUTATED")
print(json.dumps({"syntheticAdmission": True, "gameplayValidated": False,
                  "fullAcceptance": False, "owners": summary, "errors": errors}))
require(not errors, "BATCH_GENERATION_OR_REPEAT_FAILED")
