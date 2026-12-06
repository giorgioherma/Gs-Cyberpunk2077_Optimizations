"""CI-only simulated workload -> actual GCO Analyze -> Generate -> repeat.
No author chunks or game executable are executed. Fixture hashes identify test
inputs, not runtime rule admission. Raw output and source stay in runner temp.
"""
import argparse
from collections import Counter
import csv
import hashlib
import json
import os
from pathlib import Path, PurePosixPath
import re
import shutil
import subprocess
import sys
import tempfile
import zipfile

import stock_mod_compatibility as stock
import cet_rtti_compatibility as rtti
from audit_rtti_context import tokens

ROOT = Path(__file__).resolve().parents[2]
MANIFEST = ROOT / "tests/cp25/semantic-replacement-fixtures.json"
LUA = stock.LUA
RED = stock.RED
EXT = stock.EXT
TITLE = "CI_SYNTHETIC_SEMANTIC_REPLAY"
SESSION = "GCO-Capture-06122026_120000"
SID = "c025" * 8

def require(ok, reason):
    if not ok:
        raise RuntimeError(reason)

def sha(path):
    return stock.sha_file(path)

def write_json(path, obj):
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(obj, indent=2), encoding="utf-8")

def csv_rows(path, columns, rows):
    path.parent.mkdir(parents=True, exist_ok=True)
    with path.open("w", encoding="utf-8", newline="") as stream:
        writer = csv.DictWriter(stream, fieldnames=columns.split(","), extrasaction="raise")
        writer.writeheader()
        writer.writerows(rows)

def copy_exact(src, dst):
    if dst.exists():
        require(dst.is_file() and sha(dst) == sha(src), "REPLAY_SOURCE_COLLISION")
    else:
        dst.parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(src, dst)

def inventory(root):
    return {p.relative_to(root).as_posix(): sha(p) for p in root.rglob("*") if p.is_file()}

def intake(private, work, game):
    manifest = json.loads(MANIFEST.read_text())
    require(manifest["schema"] == "gco.cp25.semantic-replacement-fixtures.v1", "REPLAY_FIXTURE_SCHEMA")
    targets = {x["replacementSha256"]: x for x in manifest["rows"]}
    require(len(targets) == len(manifest["rows"]), "REPLAY_DUPLICATE_TARGET")
    found = {}
    owners = {}
    for i, batch in enumerate(manifest["transports"]):
        with tempfile.TemporaryDirectory(prefix="cp25-replay-intake-", dir=work) as tmp:
            stage = Path(tmp)
            archives = stock.stage_stock_batch(private / batch["path"], batch["sha256"],
                stage, retain=lambda h: h in targets and h not in found)
            for j, archive in enumerate(archives):
                digest = sha(archive)
                row = targets[digest]
                unit = stock.archive_package(archive, stage, j, digest)
                require(not unit.get("archiveError") and not unit["outside"],
                    "REPLAY_ARCHIVE_LAYOUT_" + row["key"])
                require(unit["lua"] or unit["red"] or unit["external"],
                    "REPLAY_NO_SOURCES_" + row["key"])
                paths = []
                for f in unit["lua"] + unit["red"] + unit["external"]:
                    rel = f.relative_to(unit["root"])
                    copy_exact(f, game / rel)
                    paths.append(rel.as_posix())
                found[digest] = row["key"]
                owners[row["key"]] = dict(rules=row["rules"], domain=row["domain"],
                    association=row["association"], lua=len(unit["lua"]), reds=len(unit["red"]),
                    external=len(unit["external"]), nativeFilesNotExecuted=unit["nativeCount"],
                    paths=paths)
    require(set(found) == set(targets), "REPLAY_MISSING_REPLACEMENT_ARCHIVE")
    return owners

def registrations(source):
    """Literal inline callback boundaries from the same lexical tokenizer as
    RTTI review. No guesses for dynamic target or unresolved named callbacks."""
    ts = tokens(source)
    def val(i):
        return ts[i][1] if 0 <= i < len(ts) else ""
    def lit(i):
        return rtti.literal(ts[i][:2]) if 0 <= i < len(ts) else None
    ends, stack = {}, []
    for i, (kind, v, line) in enumerate(ts):
        if kind != "other":
            continue
        if v in ("(", "[", "{"):
            stack.append((i, {"(":")", "[":"]", "{":"}"}[v]))
        elif v in (")", "]", "}"):
            if not stack or v != stack[-1][1]:
                return [], 1
            start, _ = stack.pop()
            ends[start] = i
    hits, unresolved = [], 0
    for i, (kind, v, _) in enumerate(ts):
        if kind != "id" or val(i-1) in (".", ":", "function") or val(i+1) != "(":
            continue
        if v == "registerForEvent":
            target, cb, hook = lit(i+2), i+4, "event"
            if val(i+3) != ",":
                target = None
        elif v in rtti.HOOKS:
            cls, method = lit(i+2), lit(i+4)
            target = cls + "::" + method if cls and method and val(i+3)=="," and val(i+5)=="," else None
            cb, hook = i+6, v
        else:
            continue
        end = ends.get(i+1)
        if not target or end is None or val(cb) != "function" or val(end-1) != "end" or cb >= end:
            unresolved += 1
            continue
        hits.append((hook, target, ts[cb][2], ts[end-1][2]))
    return hits, unresolved

def registration_contract():
    sample = """-- registerForEvent('bad', function() end)
local s = "Observe('X','Y', function() end)"
registerForEvent("onUpdate", function(dt)
  if dt then f(g()) end
end)
ObserveAfter('C','M', function(self) return end)
registerForEvent("onDraw", named)
"""
    hits, missing = registrations(sample)
    require(hits == [("event","onUpdate",3,5),("ObserveAfter","C::M",6,6)] and missing == 1,
        "REPLAY_CALLBACK_BOUNDARY_CONTRACT")

def synthesize_cet(game, cet):
    runtime = cet / "Data/Runtime"
    (cet / "CaptureTitle.txt").write_text(TITLE, encoding="utf-8")
    rows, unresolved = [], 0
    mods = game / LUA
    for path in sorted(mods.rglob("*.lua")):
        owner = path.relative_to(mods).parts[0]
        if owner.casefold() in {"0-engine", "g-gc"}:
            continue
        try:
            src = path.read_text(encoding="utf-8-sig")
        except UnicodeError:
            unresolved += 1
            continue
        hits, missing = registrations(src)
        unresolved += missing
        for kind, target, start, end in hits:
            lifecycle = kind == "event" and target in ("onInit", "onShutdown", "onOverlayOpen", "onOverlayClose")
            rate, ms = (1/60, 0.02) if lifecycle else (120, 20)
            rows.append(dict(RegistrationId=len(rows)+1, Mod=owner, Kind=kind,
                Target=target, SourceFile=path.relative_to(mods/owner).as_posix(),
                SourceLineStart=start, SourceLineEnd=end, Calls=round(rate*60),
                CallsPerSecond=rate, ExclusiveMsPerSecond=ms, AvgExclusiveUs=ms*1000/rate,
                MaxExclusiveMs=max(1, ms/rate), ElapsedSeconds=60))
    require(rows, "REPLAY_NO_LITERAL_CALLBACKS")
    csv_rows(runtime/"CET_Runtime_Profile_Detail.csv",
        "RegistrationId,Mod,Kind,Target,SourceFile,SourceLineStart,SourceLineEnd,Calls,CallsPerSecond,ExclusiveMsPerSecond,AvgExclusiveUs,MaxExclusiveMs,ElapsedSeconds", rows)
    by_owner = {}
    for row in rows:
        agg = by_owner.setdefault(row["Mod"], dict(Mod=row["Mod"], Calls=0, CallsPerSecond=0,
            ExclusiveMsPerSecond=0, ElapsedSeconds=60, MaxExclusiveMs=0))
        for k in ("Calls","CallsPerSecond","ExclusiveMsPerSecond"):
            agg[k] += row[k]
        agg["MaxExclusiveMs"] = max(agg["MaxExclusiveMs"],row["MaxExclusiveMs"])
    csv_rows(runtime/"CET_Runtime_Profile_ByMod.csv",
        "Mod,Calls,CallsPerSecond,ExclusiveMsPerSecond,ElapsedSeconds,MaxExclusiveMs", by_owner.values())
    return len(rows), unresolved

def synthesize_red(game, native):
    """Minimal owner-format synthetic tables. REDscript rules are source-first
    (CaptureGatedExistingRules == 0). Do not invent receiver/target proof."""
    meta, dev, runtime = native/"Data/Metadata", native/"Data/Developer", native/"Data/Runtime"
    meta.mkdir(parents=True)
    (meta/"GCO-F11-Complete.flag").write_text("F11_STOP\n", encoding="ascii")
    (meta/"GRSP_Status.txt").write_text("State: COMPLETE\n", encoding="ascii")
    write_json(native/"GRSP_Summary.json", {"capture":{"scenario":TITLE,"durationSeconds":60},
        "health":{"frameQuality":"GOOD","shardMergeOk":True,"droppedSpikes":0,"droppedHotPaths":0}})
    # Use an actual declaration from the fixture, but explicitly unresolved
    # outgoing work; it does not authorize rewriting that declaration.
    rows = []
    for file in sorted((game/RED).rglob("*.reds")):
        src = file.read_text(encoding="utf-8-sig",errors="replace")
        match = re.search(r"(?m)^\s*(?:(?:public|private|protected|static|final|native|cb)\s+)*func\s+([A-Za-z_]\w*)\s*\(",src)
        if match:
            rel = file.relative_to(game/RED).as_posix()
            line = src.count("\n",0,match.start(1))+1
            rows.append(dict(capture_id=TITLE,stable_callsite_id="SIM-"+str(len(rows)+1),
                stable_function_id="SIM-F-"+str(len(rows)+1),owner=rel.split("/")[0],
                source_path=rel,source_function=match.group(1),source_line=line,
                exclusive_instrumented_ms=0,calls_per_sec=0,calls=0,
                target_resolution="UNRESOLVED_STATIC",call_kind="static",target="CI_UNRESOLVED"))
    require(rows, "REPLAY_NO_REDSCRIPT_DECLARATIONS")
    csv_rows(dev/"RSP_CallSites.csv",
        "capture_id,stable_callsite_id,stable_function_id,owner,source_path,source_function,source_line,exclusive_instrumented_ms,calls_per_sec,calls,target_resolution,call_kind,target", rows)
    csv_rows(dev/"RSP_FunctionMap.csv","capture_id,stable_function_id,owner,source_path,source_function,source_line",
        [{k:v for k,v in x.items() if k in {"capture_id","stable_function_id","owner","source_path","source_function","source_line"}} for x in rows])
    csv_rows(dev/"RSP_Cadence.csv","capture_id,stable_function_id",[{"capture_id":TITLE,"stable_function_id":rows[0]["stable_function_id"]}])
    csv_rows(dev/"RSP_WorkMap.csv","capture_id,stable_function_id",[{"capture_id":TITLE,"stable_function_id":rows[0]["stable_function_id"]}])
    csv_rows(dev/"RSP_CallbackPressure.csv","capture_id,callback_family,outgoing_call_edges",
        [{"capture_id":TITLE,"callback_family":"CI_UNRESOLVED","outgoing_call_edges":0}])
    csv_rows(dev/"RSP_CallbackTargets.csv","capture_id,stable_callsite_id,stable_function_id,owner,source_function,source_path,source_line,callback_family,target,target_resolution,call_kind,outgoing_edges,outgoing_edges_per_sec,exclusive_instrumented_ms,active_frame_pct,max_outgoing_edges_per_frame,attribution_note",[])
    csv_rows(runtime/"GRSP_ByFunction.csv","capture_id,stable_function_id",[{"capture_id":TITLE,"stable_function_id":rows[0]["stable_function_id"]}])
    csv_rows(runtime/"GRSP_Frames.csv","capture_id,frame",[{"capture_id":TITLE,"frame":1}])
    csv_rows(runtime/"GRSP_ByMod.csv","capture_id,owner",[{"capture_id":TITLE,"owner":rows[0]["owner"]}])
    csv_rows(runtime/"GRSP_Markers.csv","capture_id,event",[{"capture_id":TITLE,"event":x} for x in ("START","STOP_REQUEST")])
    return len(rows)

def indexed(root):
    return {"SourceArchive":str(root), "Files":[{"Path":p.relative_to(root).as_posix(),
        "Bytes":p.stat().st_size,"Sha256":sha(p)} for p in sorted(root.rglob("*")) if p.is_file()]}

def command(label, args, work, env=None, timeout=600):
    log = work/(label+".raw")
    with log.open("wb") as stream:
        p = subprocess.run([str(x) for x in args],stdout=stream,stderr=subprocess.STDOUT,env=env,timeout=timeout)
    if p.returncode:
        # Fixed test/owner diagnostic categories only. No raw author source,
        # private paths, or exception messages in public Actions logs.
        raw=log.read_bytes()
        codes=sorted(set(re.findall(rb"\b(?:GCO|GRSP|REPLAY|REDSCRIPT|CP25|SOURCE)_[A-Z0-9_]{5,100}\b",raw)))
        # Stage breadcrumbs and exception-type metadata are authored by the
        # test harness. Only accept their bounded, source-free character set.
        markers=[line.decode("ascii") for line in raw.splitlines()
            if re.fullmatch(rb"REPLAY_STAGE_(?:OK|FAILURE) [A-Za-z0-9_.+<>| ]{1,1000}",line)]
        if label=="dav-legacy-contract":
            # This tracked synthetic fixture has no private author source. Publish
            # only its source location, never arbitrary process output or paths.
            clean=re.sub(rb"\x1b\[[0-9;]*m",b"",raw)
            markers.extend("REPLAY_STAGE_FAILURE DAV fixture line "+x.decode("ascii") for x in
                sorted(set(re.findall(rb"HotscenesDavActionSourceContract\.ps1:(\d+)",clean))))
        print(json.dumps({"stage":label,"exit":p.returncode,"codes":[x.decode("ascii") for x in codes[:30]],
                          "milestones":markers[-10:]}),flush=True)
        raise RuntimeError("REPLAY_COMMAND_FAILED_"+label)
    return log

def package_current(package, current):
    # Reuse the verified integrated runtime and native backend. Replace only
    # the current managed resolver publish in a private test copy and bind the
    # fixture manifest to its actual bytes. Never publish this fixture package.
    mf = package/"components/manifest.json"
    manifest=json.loads(mf.read_text(encoding="utf-8-sig"))
    require(manifest["targetGame"]=="2.5" and sha(mf)=="6933a433d2907104557f5a848f7e5d32533ceba3c693a51c9ebce578eb533a18",
        "REPLAY_PACKAGE_BASE_IDENTITY")
    entry=manifest["analysisTools"][0]
    resolver=package/"components/cet-resolver/app"
    native=resolver/"runtime/native/G-Engine.dll"
    require(sha(native)=="97247693e5a243c533196aeb4d6b9c6c15727ab28d7bbe331b5804d68ad76403",
        "REPLAY_NATIVE_IDENTITY")
    for f in current.rglob("*"):
        if not f.is_file(): continue
        rel=f.relative_to(current)
        require(rel.parts[:2]!=("runtime","native"),"REPLAY_MANAGED_PUBLISH_NATIVE_COLLISION")
        dest=resolver/rel
        dest.parent.mkdir(parents=True,exist_ok=True)
        shutil.copyfile(f,dest)
    entry["sha256"]=sha(package/entry["executable"])
    entry["files"]=[{"path":f.relative_to(package).as_posix(),"sha256":sha(f)} for f in sorted(resolver.rglob("*")) if f.is_file()]
    entry["sourceCommit"]=os.environ["GITHUB_SHA"]
    write_json(mf,manifest)
    return resolver, package/manifest["components"][0]["executable"] if manifest["components"][0]["id"]=="cet" else package/next(x["executable"] for x in manifest["components"] if x["id"]=="cet")

def lua_syntax(parser, content):
    p=subprocess.run([str(parser),"-e",'local f,e=loadstring(io.read("*a"),"@source.lua"); if not f then os.exit(1) end'],
        input=content.removeprefix(b"\xef\xbb\xbf"),stdout=subprocess.DEVNULL,stderr=subprocess.DEVNULL,timeout=30)
    return p.returncode==0

def rule_id(row):
    # Both owner-authored casing variants occur in the canonical manifest.
    return row.get("RuleId", row.get("ruleId"))

def manifest_contract():
    require(rule_id({"ruleId":"native-location-yaiba-bathtub"})=="native-location-yaiba-bathtub"
        and rule_id({"RuleId":"roulette"})=="roulette","REPLAY_MANIFEST_RULE_ID_CONTRACT")

def safe_reason(message):
    """Report only fixed labels from checked-in generators, never mod text,
    exception paths or arbitrary source snippets."""
    message=str(message or "")
    codes=sorted(set(re.findall(r"\b(?:RS|PASS4|GCO|GRSP|REDSCRIPT|REPLAY|SOURCE)_[A-Z0-9_]{3,100}\b",message)))
    labels=[]
    # These are developer-authored literals, read from tracked generator
    # source. Match complete literal text, not an author source excerpt.
    sources=ROOT/"components/cet/src/G.CETProfiler.Core/Services/ModPasses"
    for filename in ("DriveAerialVehicle.cs","NightCityAlliesMissions.cs","StraightEdgedControls.cs",
                     "YaibaDistantBathtub.cs","YaibaNativeWorker.cs"):
        for literal in re.findall(r'"([^"\\\r\n]{8,180})"',(sources/filename).read_text(encoding="utf-8-sig")):
            if re.fullmatch(r"(?:DAV|NCA Missions|Straight Edged Controls|Yaiba)[A-Za-z0-9 _().,:;/+-]{4,170}",literal) and literal in message:
                labels.append(literal)
    return {"codes":codes[:12],"labels":sorted(set(labels))[:8],
            "reasonFingerprint":hashlib.sha256(message.encode()).hexdigest()[:16] if message else None}

def catalog_source_evidence(game, owners):
    library=json.loads((ROOT/"components/cet/resolver-knowledge/semantic-library.json").read_text(encoding="utf-8-sig"))
    entries={x["id"]:x for x in library["entries"]}
    detail={}
    for key,owner in owners.items():
        if owner["domain"]!="CET":continue
        lua=[game/p for p in owner["paths"] if p.lower().endswith(".lua")]
        # Keep actual folder identities private; report only normalized
        # identity match and declared literal anchors from our own catalogue.
        names={p.relative_to(game/LUA).parts[0] for p in lua}
        norm=lambda s:re.sub(r"[^a-z0-9]","",s.casefold())
        blobs=[p.read_text(encoding="utf-8-sig",errors="replace") for p in lua]
        registered=Counter((k,t) for blob in blobs for k,t,_,_ in registrations(blob)[0])
        detail[key]={}
        for rid in owner["rules"]:
            rule=entries[rid]
            proof=rule.get("sourceProof",{})
            hints=rule.get("identityHints",[])
            detail[key][rid]={
                "identityHintExactNormalized":any(norm(a)==norm(b) for a in names for b in hints),
                "declaredLiteralCallbacks":sum(registered[(c["kind"],c["target"])] for c in rule.get("callbacks",[])),
                "missingCatalogAnchors":[i for i,a in enumerate(proof.get("ownerAll",[])) if not any(a in b for b in blobs)],
                "missingCompletionAnchors":[i for i,a in enumerate(proof.get("satisfiedAll",[])) if not any(a in b for b in blobs)],
                "completionMarkerPresent":bool(proof.get("alreadySatisfiedMarker")) and any(proof["alreadySatisfiedMarker"] in b for b in blobs)}
    return detail

def nca_update_registrar(src):
    """Recognize the original callback or the exact generic registrar shape.
    The latter is emitted by PassGeneratorService, including CET fallback.
    Do not accept an arbitrary renamed function or a generated marker alone.
    """
    def compact(value):
        return " "+" ".join(t[1] for t in tokens(value))+" "
    c=compact(src)
    opening='("onUpdate", function(dt)'
    if compact("registerForEvent"+opening) in c:
        return True
    owner='"NightCityAlliesMissions"'
    common=('local __gcetOk, __gcetEngine = pcall(GetMod, "0-Engine") '
            'local __gcetApi = __gcetEngine '
            'if __gcetOk and type(__gcetEngine) == "table" and '
            'type(__gcetEngine.GCET) == "table" and '
            'type(__gcetEngine.GCET.MakeEventRegistrar) == "function" '
            'then __gcetApi = __gcetEngine.GCET end '
            'if __gcetOk and type(__gcetApi) == "table" and '
            'type(__gcetApi.MakeEventRegistrar) == "function" then ')
    for token in set(re.findall(r"(?<!\w)__gcetRegisterEvent_\d+(?!\w)",c)):
        header=("local "+token+" = registerForEvent do "+common+
                token+" = __gcetApi.MakeEventRegistrar("+owner+", registerForEvent) end end")
        if compact(header) in c and compact(token+opening) in c:
            return True
    # Saturated Lua chunks use the generator's equivalent inline factory.
    # Its semicolons are intentional and are kept in the lexical proof.
    scoped=('((function() local __gcetRegister = registerForEvent; '+
            common.replace('GetMod, "0-Engine") ', 'GetMod, "0-Engine"); ')
                  .replace('local __gcetApi = __gcetEngine ', 'local __gcetApi = __gcetEngine; ')
                  .replace('then __gcetApi = __gcetEngine.GCET end ', 'then __gcetApi = __gcetEngine.GCET end; ')+
            '__gcetRegister = __gcetApi.MakeEventRegistrar('+owner+', registerForEvent) end; '
            'return __gcetRegister end)())'+opening)
    return compact(scoped) in c

def author_satisfied(game, owners):
    """Fixture-only evidence of upstream replacement of the *old operation*.
    Check code tokens, not comments, version numbers or generator markers.
    Keep author-satisfied separate from GCO emission and game compatibility.
    """
    def code(key, suffix):
        paths=[game/p for p in owners[key]["paths"] if p.replace("\\","/").endswith(suffix)]
        require(len(paths)==1,"REPLAY_AUTHOR_PROOF_FILE_"+key.upper().replace("-","_"))
        return paths[0].read_text(encoding="utf-8-sig")

    def compact(src):
        # Token separators prevent a match inside a longer identifier.
        return " "+" ".join(t[1] for t in tokens(src))+" "

    def has(src,*fragments):
        c=compact(src)
        return all(compact(fragment) in c for fragment in fragments)

    def absent(src,*fragments):
        c=compact(src)
        return all(compact(fragment) not in c for fragment in fragments)

    def lua_sources(key):
        return [(game/p).read_text(encoding="utf-8-sig")
                for p in owners[key]["paths"] if p.lower().endswith(".lua")]

    result=set()
    nca="nca-missions"
    init=code(nca,"NightCityAlliesMissions/init.lua")
    store=code(nca,"/ncam/store.lua")
    engine=code(nca,"/ncam/engine.lua")
    # Database remains authoritative in memory; explicit loading/migration,
    # dirty writes, elapsed-time save gate and lifecycle flush stay with author.
    load=compact("S.load(").strip()
    if (has(init,'local S = require("ncam/store")',
                'registerForEvent("onInit", function() S.load()',
                'E.update(dt)','registerForEvent("onShutdown", function() pcall(S.flush, true)')
            and nca_update_registrar(init)
            and has(store,"local db = nil","function S.get() if not db then S.load() end return db end",
                "function S.touch() dirty = true end","function S.load() local raw = readFile(S.FILE)",
                "function S.flush(force) if not db then return false end if not dirty and not force then return true end",
                "pcall(json.encode, db, true)","local wrote = writeFile(S.FILE, text)",
                "function S.update(dt) if not dirty then","sinceSave = sinceSave + (dt or 0)",
                "if sinceSave >= S.SAVE_EVERY then S.flush(true) end")
            and has(engine,'local S = require("ncam/store")',"function E.update(dt)","S.update(dt)")
            and sum(compact(x).count(" "+load+" ") for x in lua_sources(nca))==3
            and all(absent(x,"NCA_MissionDB","NCA_Missions:LoadMissions","NCA_Missions:SaveMissions") for x in lua_sources(nca))):
        result.add("nightcity-allies-missions")

    sec="straight-edged-controls"
    init=code(sec,"Straight Edged Controls/init.lua")
    lean=code(sec,"/modules/lean.lua")
    inspection=code(sec,"/modules/inspection.lua")
    attachments=code(sec,"/modules/attachments.lua")
    settings=code(sec,"/modules/settings_poll.lua")
    ui=code(sec,"/modules/ui_blocking.lua")
    aiming=code(sec,"/modules/faster_aiming.lua")
    hooks=[
        (lean,"SECInputState","NotifyLeanInput","SECInputState.reds"),
        (inspection,"SECInputState","NotifyInspectInput","SECInputState.reds"),
        (inspection,"SECTimers","NotifyInspectHoldFire","SECTimers.reds"),
        (attachments,"SECAttachments","NotifySuppressorInput","SECAttachments.reds"),
        (attachments,"SECAttachments","NotifySightInput","SECAttachments.reds"),
        (attachments,"SECTimers","NotifySuppressorHoldFire","SECTimers.reds"),
        (attachments,"SECTimers","NotifySightHoldFire","SECTimers.reds"),
        (attachments,"SECTimers","NotifyAttachmentStep","SECTimers.reds"),
        (settings,"SECSettings","NotifyLuaSettingsChanged","SECSettings.reds"),
        (ui,"SECUIWatch","NotifyBlocked","SECUIWatch.reds"),
    ]
    def producer(file,method):
        red=code(sec,"/StraightEdgedControls/"+file)
        # REDscript uses C-style comments, not Lua comments.
        red=re.sub(r"//[^\r\n]*|/\*[\s\S]*?\*/","",red)
        return has(red,"this."+method+"();","public func "+method+"()")
    if (all(absent(x,"Lean.pollInput(","Inspection.pollInput(","SettingsPoll.poll(",
                    "Attachments.update(","FasterAiming.tick(",
                    'registerForEvent("onUpdate"',"registerForEvent('onUpdate'")
            for x in lua_sources(sec))
            and all(has(source,"ObserveAfter('StraightEdgedControls."+target+"', '"+method+"', function(")
                    and producer(file,method) for source,target,method,file in hooks)
            and has(init,"Lean.onSessionReset()","Inspection.reset()","Attachments.reset()",
                    "SettingsPoll.invalidateZoom()","SettingsPoll.forceApply(true)","UIBlocking.reset()")
            and has(lean,"if cachedInputState ~= nil then","function Lean.onSessionReset() cachedInputState = nil",
                    "Lean.onKeyEvent(inputState.side, inputState.pressed, inputState.mode, inputState.switchSidesInstantly)")
            and has(inspection,"if cachedInputState ~= nil then return cachedInputState end",
                    "if not state.pendingInspect then return end","cachedInputState = nil")
            and has(attachments,"if cachedSettings ~= nil then","if cachedBridge ~= nil then",
                    "function Attachments.reset()","cachedSettings = nil","cachedBridge = nil")
            and has(settings,"if cachedSettingsSys ~= nil then","function Settings.onSettingsChanged() return Settings.forceApply(false) end")
            and has(aiming,"Observe('AimingStateEvents', 'OnEnter', function() if enabled then applyToCurrentWeapon() end",
                    "Observe('PlayerPuppet', 'OnItemEquipped', function() if enabled then applyToCurrentWeapon() end")):
        result.add("straight-edged-controls-input-dormancy")
    return result

def owner_probe(resolver, manager, package, game, cet, work, label, expected):
    cap=work/(label+"-cet")
    shutil.copytree(cet,cap)
    env=dict(os.environ,DOTNET_ROOT=str(package/"runtime"),DOTNET_ROOT_X64=str(package/"runtime"),DOTNET_MULTILEVEL_LOOKUP="0")
    command(label+"-report",[manager,"--report","--capture",cap,"--json"],work,env)
    exe=resolver/"G-CET-Resolver.exe"
    log=command(label+"-resolve",[exe,"--capture",cap,"--game",game,"--json"],work,env)
    cli=json.loads(log.read_text(encoding="utf-8-sig"))
    require(cli.get("ok") is True,"REPLAY_OWNER_ANALYSIS_REFUSED")
    report=json.loads(Path(cli["ResolverPath"]).read_text(encoding="utf-8-sig"))
    # Collect only expected rule identities and source proof/admission flags.
    matches={}
    def walk(v):
        if isinstance(v,dict):
            rid=v.get("RuleId",v.get("ruleId"))
            if rid in expected:
                flags={k:v[k] for k in ("Matched","SourceProofSatisfied","GenerationEnabled","AlreadySatisfied","PartialState","generationReady") if k in v and isinstance(v[k],(bool,int))}
                if flags: matches.setdefault(rid,[]).append(flags)
            for x in v.values(): walk(x)
        elif isinstance(v,list):
            for x in v: walk(x)
    walk(report)
    # The complete owner's real generation (not a direct semantic injector)
    # supplies the per-rule manifest, which GCO's public ZIP omits by design.
    raw=work/(label+"-owner.raw")
    err=work/(label+"-owner.err")
    out=work/(label+"-owner.zip")
    with raw.open("wb") as stdout,err.open("wb") as stderr:
        p=subprocess.run([str(exe),"--capture",str(cap),"--game",str(game),"--generate-pass","--pass-output",str(out),"--json"],
            stdout=stdout,stderr=stderr,env=env,timeout=240)
    if p.returncode:
        msg=err.read_text(encoding="utf-8-sig",errors="replace")
        if "The resolver produced no applicable generic or source-proven semantic transforms. No ZIP was generated." in msg and not out.exists():
            return {"matches":matches,"applied":[],"skipped":[],"noOp":True},None
        raise RuntimeError("REPLAY_CET_OWNER_GENERATION_FAILED_"+label)
    cli=json.loads(raw.read_text(encoding="utf-8-sig"))
    require(cli.get("ok") is True,"REPLAY_OWNER_GENERATION_REFUSED")
    doc=json.loads(Path(cli["pass"]["ManifestPath"]).read_text(encoding="utf-8-sig"))
    applied=sorted({rule_id(x) for x in doc["transforms"] if rule_id(x) in expected and x.get("type")=="SEMANTIC_RULE"})
    skipped=sorted({rule_id(x) for x in doc["skipped"] if rule_id(x) in expected})
    diagnostics=[{"rule":rule_id(x),"reason":safe_reason(x.get("reason",x.get("Reason")))}
        for x in doc["skipped"] if rule_id(x) in expected]
    types=Counter(x.get("type","UNKNOWN") for x in doc["transforms"])
    return {"matches":matches,"applied":applied,"skipped":skipped,"skipDiagnostics":diagnostics,
        "transformTypes":dict(types),"noOp":False},Path(cli["pass"]["ZipPath"])

def run(args):
    registration_contract()
    manifest_contract()
    work=args.work.resolve()
    work.mkdir(parents=True,exist_ok=False)
    package=args.package.resolve()
    game=args.game.resolve()
    resolver,manager=package_current(package,args.current.resolve())
    require(manager.is_file(),"REPLAY_REPORTER_MISSING")
    # Retain historical DAV generation and partial/repeat coverage in this
    # same regression job, with the current exact owner executable.
    legacy_env=dict(os.environ,DOTNET_ROOT=str(package/"runtime"),
        DOTNET_ROOT_X64=str(package/"runtime"),DOTNET_MULTILEVEL_LOOKUP="0")
    command("dav-legacy-contract",["pwsh","-NoProfile","-File",
        ROOT/"components/cet/tests/HotscenesDavActionSourceContract.ps1",
        "-ResolverRoot",resolver],work,legacy_env,timeout=420)
    # The geometry adaptation also has an isolated stock/custom/partial/refusal
    # contract; execute it in the same scoped replay rather than merely adding it.
    command("pass4-build",["dotnet","build",ROOT/"src/GRedscript.Pass4/GRedscript.Pass4.csproj",
        "-c","Release"],work,timeout=240)
    command("pass4-contract",[sys.executable,ROOT/"tests/GRedscript.Resolver.Tests/test_pass4_isolated.py"],
        work,timeout=420)
    owners=intake(args.private.resolve(),work,game)
    stock_proof=catalog_source_evidence(game,owners)
    stock_author=author_satisfied(game,owners)
    print(json.dumps({"stockAuthorSatisfied":sorted(stock_author)}),flush=True)
    # Fixture input snapshot excludes the game executable and native assets
    # from any output artifact; only source is copied for scoped SCC validation.
    stock_root=work/"compile-input/stock"
    for key in owners:
        for rel in owners[key]["paths"]:
            p=game/rel
            if p.suffix.lower()==".reds": copy_exact(p,stock_root/key/rel)
    (game/RED).mkdir(parents=True,exist_ok=True)
    session=package/"RESULTS"/SESSION
    require(not session.exists(),"REPLAY_SESSION_COLLISION")
    cet=session/"G-CET"; native=session/"G-REDscript"
    cet.mkdir(parents=True)
    count, unresolved=synthesize_cet(game,cet)
    reds=synthesize_red(game,native)
    env=dict(os.environ,DOTNET_ROOT=str(package/"runtime"),DOTNET_ROOT_X64=str(package/"runtime"),DOTNET_MULTILEVEL_LOOKUP="0")
    command("initial-reporter",[manager,"--report","--capture",cet,"--json"],work,env)
    require((cet/"CET_Summary.json").is_file(),"REPLAY_CET_SUMMARY_MISSING")
    write_json(session/"collection.json",{"SessionId":SID,"GameRoot":str(game),"Cet":indexed(cet),
        "Redscript":indexed(native),"FrameTimeCsv":None,"Restored":True,"CollectionAttempted":True,
        "PresentMonStopVerified":True,"CollectInvoked":True,"Skipped":[],"TargetGame":"2.5",
        "PackageManifestSha256":sha(package/"components/manifest.json")})
    print(json.dumps({"syntheticCapture":True,"literalCallbacks":count,"unresolvedCallbackForms":unresolved,
        "syntheticRedDeclarations":reds,"archives":len(owners),"gameplayValidated":False}),flush=True)
    expected={rid for x in owners.values() if x["domain"]=="CET" for rid in x["rules"]}
    before=inventory(game)
    def page(label):
        out=work/(label+".json")
        command(label,["dotnet","run","--project",ROOT/"tests/GTotalOptimizer.Core.Tests/GTotalOptimizer.Core.Tests.csproj",
            "-c","Release","--","--cp25-semantic-replay",package,game,SID,out],work,timeout=900)
        return json.loads(out.read_text(encoding="utf-8-sig"))
    result=page("page2-stock")
    require(inventory(game)==before,"REPLAY_PAGE2_MUTATED_SOURCE")
    first,owner_zip=owner_probe(resolver,manager,package,game,cet,work,"stock",expected)
    require(inventory(game)==before,"REPLAY_CET_PROBE_MUTATED_SOURCE")
    passed=result["pass"]
    require(passed is not None,"REPLAY_STOCK_NO_OUTPUT")
    zpath=Path(passed["ZipPath"])
    side=json.loads(Path(str(zpath)+".ownership.json").read_text(encoding="utf-8-sig"))
    changed={}
    with zipfile.ZipFile(zpath) as z:
        if owner_zip is not None:
            with zipfile.ZipFile(owner_zip) as cz:
                # Any changed non-framework owner Lua in the isolated owner
                # result must survive GCO's combined composition byte-for-byte.
                for name in cz.namelist():
                    parts=PurePosixPath(name).parts
                    if tuple(parts[:len(LUA.parts)])!=LUA.parts or len(parts)<=len(LUA.parts):continue
                    if parts[len(LUA.parts)].casefold() in {"0-engine","g-gc"}:continue
                    if name.lower().endswith(".lua") and (not (game/name).is_file() or cz.read(name)!=(game/name).read_bytes()):
                        require(name in z.namelist() and z.read(name)==cz.read(name),"REPLAY_CET_COMPOSITION_DRIFT")
        for member in z.infolist():
            if member.is_dir():continue
            data=z.read(member)
            p=game/member.filename
            if member.filename.lower().endswith(".lua"):
                require(lua_syntax(args.parser,data),"REPLAY_EMITTED_LUAJIT_SYNTAX")
            changed[member.filename]=not p.is_file() or p.read_bytes()!=data
        # Apply the real combined ZIP only after validating the full inventory.
        for member in z.infolist():
            if member.is_dir():continue
            p=game/member.filename
            require(p.resolve().is_relative_to(game),"REPLAY_OVERLAY_ESCAPE")
            p.parent.mkdir(parents=True,exist_ok=True)
            p.write_bytes(z.read(member))
    applied_red={x["id"] for x in side["redscriptAppliedRules"] if x["rewrittenExpressions"]>0 or x["newFiles"]>0}
    skipped_red={x["id"] for x in side["redscriptSkippedRules"]}
    red_diagnostics=[{"rule":x["id"],"reason":safe_reason(x.get("reason"))} for x in side["redscriptSkippedRules"] if x["id"] in {r for o in owners.values() if o["domain"]=="REDscript" for r in o["rules"]}]
    completion_proof=catalog_source_evidence(game,owners)
    generated_author=author_satisfied(game,owners)
    author_complete=stock_author & generated_author
    print(json.dumps({"stockAuthorSatisfied":sorted(stock_author),
        "generatedAuthorSatisfied":sorted(generated_author)}),flush=True)
    require(not author_complete.intersection(first["applied"]),"REPLAY_AUTHOR_SATISFIED_RULE_EMITTED")
    composed_rules=set()
    yaiba=owners["yaiba"]
    if "native-location-yaiba-bathtub" in first["applied"]:
        baths=[game/p for p in yaiba["paths"] if PurePosixPath(p).name.casefold()=="bathtub.lua"]
        require(len(baths)==1,"REPLAY_YAIBA_BATHTUB_SCOPE")
        bath=baths[0].read_text(encoding="utf-8-sig")
        worker=baths[0].parent/"GCET_Semantic/yaiba_native_worker.lua"
        # Coordinator resides at the actual owner root, not necessarily
        # beside a nested bathtub file.
        owner_folder=(game/LUA)/baths[0].relative_to(game/LUA).parts[0]
        worker=owner_folder/"GCET_Semantic/yaiba_native_worker.lua"
        body=worker.read_text(encoding="utf-8-sig") if worker.is_file() else ""
        bridge=(
            "-- G-CET semantic:yaiba-native-worker-v1",
            'require("GCET_Semantic/yaiba_native_worker").attach(lookup,',
            "function(near) __gcetBathNativeFar=not near end",
            "function() __gcetBathNativeFar=nil;return true end",
            "function bathtub.init()","function bathtub.update(player, pPos)",
            "if __gcetBathNativeFar == true then return end",
            "if __gcetBathNativeFar == nil then","ui.update()")
        worker_anchors=("function M.attach(host, onKnown, onUnknown)",
            "host:attachCompiled(10037, 1,","function() onKnown(true) end",
            "function() onKnown(false) end","onUnknown)",
            "return ok and attached == true")
        if (all(x in bath for x in bridge) and bath.count(bridge[0])==1
                and body.startswith(("-- G-CET semantic coordinator:native-location-yaiba-bathtub\n",
                                     "-- G-CET semantic coordinator:yaiba-native-worker\n"))
                and all(x in body for x in worker_anchors)
                and body.rstrip().endswith("return M")):
            composed_rules.add("yaiba-native-worker")
    owner_prefixes={key:{tuple(PurePosixPath(p).parts[:len(LUA.parts)+1]) if p.startswith(LUA.as_posix()+"/") else tuple(PurePosixPath(p).parts[:3]) for p in x["paths"]} for key,x in owners.items()}
    for key,owner in owners.items():
        red=owner["domain"]=="REDscript"
        applied=applied_red if red else set(first["applied"])
        skipped=skipped_red if red else set(first["skipped"])
        owner["applied"]=[r for r in owner["rules"] if r in applied]
        owner["authorSatisfied"]=[r for r in owner["rules"] if r in author_complete]
        owner["skipped"]=[r for r in owner["rules"] if r in skipped and r not in author_complete]
        owner["composedComplete"]=[r for r in owner["rules"] if r in composed_rules and r not in applied]
        owner["unproven"]=[r for r in owner["rules"] if r not in applied and r not in skipped and r not in composed_rules and r not in author_complete]
        owner["changedSourceFiles"]=sum(changed.get(p,False) for p in owner["paths"])
        # Keep source-relative ownership privately for scoped compile input;
        # public report contains no archive filenames or author source paths.
        if any(changed.get(p,False) and p.lower().endswith(".reds") for p in owner["paths"]):
            dest=work/"compile-input/generated"/key
            for rel in owner["paths"]:
                if rel.lower().endswith(".reds"):copy_exact(game/rel,dest/rel)
            # Include owner-added REDscript helpers, using the same top-level
            # source owner and the actual final published ZIP paths.
            roots={tuple(PurePosixPath(p).parts[:3]) for p in owner["paths"] if p.startswith("r6/scripts/")}
            for rel in changed:
                if rel.lower().endswith(".reds") and tuple(PurePosixPath(rel).parts[:3]) in roots:
                    copy_exact(game/rel,dest/rel)
            for p in (game/RED/"G-RedRuntime").rglob("*.reds"):
                copy_exact(p,dest/p.relative_to(game))
        del owner["paths"]
    # Preserve the exact same synthetic capture for the repeat; the real
    # Resolver must discover the optimized current source, not a new workload.
    public={"syntheticCapture":True,"gameplayValidated":False,"owners":owners,
        "cetAnalysis":first,"redSkipDiagnostics":red_diagnostics,"stockCatalogProof":stock_proof,"generatedCatalogProof":completion_proof,"first":{"cetTransforms":passed["CetTransforms"],"redscriptEdits":passed["RedscriptEdits"],
        "generatedFiles":passed["GeneratedFiles"]},"repeatNoOp":None}
    # Preserve bounded stock evidence even if repeat hits a real blocker.
    write_json(work/"summary.json",public)
    print(json.dumps(public),flush=True)
    repeat=page("page2-repeat")
    residual=repeat["pass"]
    public["repeatNoOp"]=residual is None
    if residual is not None:
        residual_path=Path(residual["ZipPath"])
        residual_side=json.loads(Path(str(residual_path)+".ownership.json").read_text(encoding="utf-8-sig"))
        counts=Counter()
        framework_changes=[]
        with zipfile.ZipFile(residual_path) as z:
            for name in z.namelist():
                parts=PurePosixPath(name).parts
                keys=[key for key,prefixes in owner_prefixes.items() if any(tuple(parts[:len(prefix)])==prefix for prefix in prefixes)]
                bucket="+".join(sorted(keys)) if keys else ("cet-framework" if tuple(parts[:len(LUA.parts)])==LUA.parts else "red-framework" if tuple(parts[:2])==RED.parts else "native-or-other")
                identical=(game/name).is_file() and (game/name).read_bytes()==z.read(name)
                counts[bucket+(":identical" if identical else ":changed")]+=1
                if bucket=="cet-framework" and not identical:
                    # Framework paths are our own public source, not third-party source.
                    relative=PurePosixPath(name).relative_to(PurePosixPath(LUA.as_posix()))
                    if relative.parts[0].casefold()=="0-engine":
                        data=z.read(name)
                        original=(game/name).read_bytes() if (game/name).is_file() else b""
                        framework_changes.append({"path":relative.as_posix(),
                            "oldBytes":len(original),"newBytes":len(data),
                            "normalizedEolEqual":original.replace(b"\r\n",b"\n")==data.replace(b"\r\n",b"\n"),
                            "oldBindingCount":original.count(b"G-CET derived shared provider binding v1"),
                            "newBindingCount":data.count(b"G-CET derived shared provider binding v1")})
        public["repeat"]={"cetTransforms":residual["CetTransforms"],"redscriptEdits":residual["RedscriptEdits"],
            "files":residual["GeneratedFiles"],"fileGroups":dict(counts),"frameworkChanges":framework_changes,
            "redRules":[{"id":x["id"],"edits":x["rewrittenExpressions"],"newFiles":x["newFiles"]} for x in residual_side["redscriptAppliedRules"]],
            "controllerPayload":residual["ControllerPayloadIncluded"],"nativeReplacement":residual["NativeRuntimeReplacementIncluded"]}
        write_json(work/"summary.json",public)
        print(json.dumps({"repeat":public["repeat"]}),flush=True)
        repeated, _=owner_probe(resolver,manager,package,game,cet,work,"repeat",expected)
        public["repeat"]["cetOwner"]=repeated
    write_json(work/"summary.json",public)
    print(json.dumps({"repeatNoOp":public["repeatNoOp"],"repeat":public.get("repeat")}),flush=True)
    require(residual is None,"REPLAY_REPEAT_NOT_IDEMPOTENT")
    # Missing rules are explicit findings, not proof of success. Keep CI red
    # for compatible-owner rules not generated until their source-state is
    # independently classified. No assumption that a non-emission is a defect.
    require(all(not x["unproven"] and not x["skipped"] for x in owners.values()
        if x["association"]=="HISTORICAL_RULE_ASSOCIATION" and
        not (x["domain"]=="CET" and x["lua"]==0)),"REPLAY_RULES_REQUIRE_REVIEW")

if __name__=="__main__":
    p=argparse.ArgumentParser()
    for name in ("private","work","package","game","current","parser"):
        p.add_argument("--"+name,type=Path,required=True)
    a=p.parse_args()
    try: run(a)
    except (RuntimeError, OSError, ValueError, subprocess.TimeoutExpired) as exc:
        # Never publish private raw diagnostics.
        code=str(exc)
        print(code if re.fullmatch(r"REPLAY_[A-Za-z0-9_-]+",code) else "REPLAY_INFRASTRUCTURE_FAILED_"+type(exc).__name__,flush=True)
        sys.exit(1)
