r"""Local-only collection source regression: actual GCO Analyze -> Generate.
All source and binaries are copied into D:\CP25-Compatibility. No game/mod
execution, deployment, downloads, uploads, CI or production manifest changes.
Synthetic workload is test admission evidence, NEVER measured performance.
"""
import argparse
from collections import Counter
import csv
from datetime import datetime
import hashlib
import json
import os
from pathlib import Path, PurePosixPath
import shutil
import stat
import subprocess
import sys
import tempfile
import uuid
import zipfile

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import semantic_replacement_replay as replay
import stock_mod_compatibility as stock

ROOT = replay.ROOT
WORKSPACE = Path(r"D:\CP25-Compatibility")
DEFAULT_GAME = Path(r"D:\Users\grego\Cyberpunk 2077 - 2.5 EDGERUNNER 2\Cyberpunk 2077")
DEFAULT_ACQUISITION = WORKSPACE / "latest-acquisition"
DEFAULT_BATCHES = Path(r"D:\Users\grego\Cyberpunk 2077 - 2.5 EDGERUNNER 2\dev_Cyberpunk2077_v2.5\Auto update mods\mods_to_check_2.5_compatibility")
PROTECTED = (Path(r"D:\Games\PC\Cyberpunk 2077"), Path(r"D:\Vortex Mods"),
             DEFAULT_GAME, DEFAULT_GAME.parent / "Vortex_Staging",
             Path(os.environ.get("APPDATA", r"C:\Users\grego\AppData\Roaming")) / "Vortex")
RESOLVER = Path("components/cet-resolver/app")
IDENTITY_FILES = (
    "bin/x64/Cyberpunk2077.exe", "red4ext/RED4ext.dll",
    "engine/tools/scc.exe", "engine/tools/scc_lib.dll",
    "engine/tools/scc.dll", "engine/config/base/scripts.ini",
    "bin/x64/plugins/cyber_engine_tweaks.asi",
)
REPARSE = 0x400
CET = stock.LUA
RED = stock.RED
EXT = stock.EXT


def require(ok, message):
    if not ok:
        raise RuntimeError(message)


def read_json(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def write_json(path, value):
    replay.write_json(path, value)


def regular(path):
    st = path.lstat()
    require(not path.is_symlink() and not getattr(st, "st_file_attributes", 0) & REPARSE
            and (stat.S_ISDIR(st.st_mode) or stat.S_ISREG(st.st_mode)),
            "LINKED_OR_NONREGULAR_INPUT: " + str(path))
    return st


def safe_root(path):
    path = path.absolute()
    for part in reversed((path, *path.parents)):
        regular(part)
    return path.resolve(strict=True)


def overlaps(a, b):
    return a == b or a.is_relative_to(b) or b.is_relative_to(a)


def walk_files(root):
    root = safe_root(root)
    for folder, dirs, files in os.walk(root, followlinks=False):
        for name in sorted(dirs, key=str.casefold):
            regular(Path(folder) / name)
        for name in sorted(files, key=str.casefold):
            p = Path(folder) / name
            regular(p)
            yield p


def copy_file(src, dst):
    src = safe_root(src)
    before = stock.sha_file(src)
    dst.parent.mkdir(parents=True, exist_ok=True)
    require(not dst.exists(), "DESTINATION_COLLISION: " + str(dst))
    shutil.copyfile(src, dst)
    require(stock.sha_file(dst) == before == stock.sha_file(src),
            "INPUT_DRIFT_OR_COPY_FAILURE: " + str(src))
    return before


def copy_tree(src, dst):
    for p in walk_files(src):
        copy_file(p, dst / p.relative_to(src))


def rel_safe(value):
    p = PurePosixPath(str(value).replace("\\", "/"))
    require(not p.is_absolute() and p.parts and ".." not in p.parts
            and not any(":" in k for k in p.parts), "UNSAFE_RELATIVE_PATH")
    return Path(*p.parts)


def owner_key(path):
    p = Path(path)
    for prefix in (CET, RED, EXT):
        if p.is_relative_to(prefix):
            rel = p.relative_to(prefix)
            if rel.parts:
                return (prefix.as_posix() + "/" + rel.parts[0]).casefold()
    raise RuntimeError("OUTSIDE_SOURCE_ROOT")


def source_rows(unit):
    return [(f.relative_to(unit["root"]).as_posix(), f)
            for f in unit["lua"] + unit["red"] + unit["external"]]


def receipt_inputs(root, selected=None):
    # The queue and aggregate results identify the actual acquisition set,
    # including VERIFIED_LOCAL receipts without a candidate file.
    queue=read_json(safe_root(root/"queue.json"))["rows"]
    results=read_json(safe_root(root/"acquisition-results.json"))
    def identity(row):
        return int(row["mod_id"]),int(row["file_id"])
    q={identity(row):row for row in queue}
    receipts={identity(row):row for row in results}
    require(len(q)==len(queue) and len(receipts)==len(results) and q.keys()==receipts.keys(),
            "ACQUISITION_QUEUE_RECEIPT_IDENTITY_MISMATCH")
    for key,entry in sorted(receipts.items()):
        mod,file=key
        if selected is not None and ("%d-%d" % key) not in selected:
            continue
        folder=root/("%d-%d" % key)
        meta={"collection":"MY_STACK","archive":str(folder.relative_to(root)),
              "modId":mod,"fileId":file,"name":q[key].get("name"),
              "version":entry.get("version"),"acquisitionStatus":entry.get("status"),
              "originalFileIds":[o.get("installed_file_id") for o in q[key].get("owners",[])]}
        try:
            receipt=read_json(safe_root(folder/"receipt.json"))
            require(identity(receipt)==key and all(receipt.get(k)==entry.get(k)
                    for k in ("sha256","bytes","status","archive")),
                    "ACQUISITION_RECEIPT_MISMATCH")
            require(entry["status"] in ("VERIFIED_LOCAL","VERIFIED_DOWNLOAD"),
                    "ACQUISITION_NOT_VERIFIED")
            if entry["status"]=="VERIFIED_LOCAL":
                path=safe_root(Path(receipt["archive"]))
            else:
                candidates=[p for p in safe_root(folder).iterdir()
                            if p.stem.casefold()=="candidate" and p.suffix.casefold() in stock.ARCHIVE_SUFFIXES]
                require(len(candidates)==1,"ACQUISITION_CANDIDATE_MISSING_OR_AMBIGUOUS")
                path=safe_root(candidates[0])
            require(path.suffix.casefold() in stock.ARCHIVE_SUFFIXES and path.is_file()
                    and path.stat().st_size==entry["bytes"],"ACQUISITION_ARCHIVE_SIZE_OR_TYPE")
            meta["archivePath"]=str(path)
            yield path,meta,entry["sha256"]
        except (OSError,ValueError,TypeError,KeyError,RuntimeError) as exc:
            yield None,dict(meta,status="INTAKE_BLOCKED",reason=str(exc)),None


def batch_manifest(folder):
    # Hashes, not filenames, associate a historical member with the manifest.
    index={}
    for path in sorted(folder.glob("*manifest*.csv")):
        with safe_root(path).open(encoding="utf-8-sig",newline="") as stream:
            for row in csv.DictReader(stream):
                for field in ("BatchSHA256","OriginalSHA256"):
                    digest=row.get(field,"")
                    if digest and len(digest)==64:
                        index.setdefault(digest.casefold(),[]).append({
                            "manifest":path.name,"hashRole":field,"modId":row.get("ModId"),
                            "originalFileId":row.get("OriginalFileId"),
                            "selectedFileId":row.get("SelectedFileId"),
                            "status":row.get("RecoveryStatus") or row.get("Status")})
    return index


def intake(args, run, retry_rows=None):
    rows, units, seen = [], [], set()
    selected=None if retry_rows is None else {
        (x["collection"],x["archive"]):x for x in retry_rows}
    visited=set()
    if selected is not None:
        require(len(selected)==len(retry_rows),"DUPLICATE_RETRY_RECORD_IDENTITY")
    def process(path,meta,expected=None,manifest=None):
        row=dict(meta,status="PENDING")
        try:
            digest=stock.sha_file(path)
            row["sha256"]=digest
            if selected is not None:
                key=(meta["collection"],meta["archive"])
                require(key in selected,"UNEXPECTED_RETRY_INPUT")
                require(digest==selected[key]["sha256"],"RETRY_ARCHIVE_CHANGED")
            require(expected is None or digest.casefold()==expected.casefold(),
                    "ACQUISITION_ARCHIVE_HASH_MISMATCH")
            if manifest is not None:
                row["manifestMatches"]=manifest.get(digest,[])
                row["provenanceStatus"]="MATCHED_HASH" if row["manifestMatches"] else "UNMATCHED_HASH"
            if digest in seen:
                row["status"]="DUPLICATE_BYTES"
                rows.append(row)
                return
            result=stock.archive_package(path,run/"intake",len(rows)+1,digest,scripts_only=True)
            require(stock.sha_file(path)==digest,"ARCHIVE_CHANGED_DURING_INTAKE")
            if result.get("archiveError"):
                row.update(status="REVIEW_ARCHIVE_LAYOUT",reason=result["archiveError"])
                rows.append(row)
                return
            seen.add(digest)
            variants=result["variants"]
            row["ignoredScriptPaths"]=result["ignoredScriptPaths"]
            if not variants:
                row["status"]="NO_REWRITE_SOURCE"
                rows.append(row)
                return
            for number,unit in enumerate(variants,1):
                variant=dict(row,variant=number,wrapper=unit["wrapper"],
                             lua=len(unit["lua"]),reds=len(unit["red"]),
                             external=len(unit["external"]),outside=len(unit["outside"]))
                # Archive identity remains unique even for generic candidate.zip
                # names or multiple author wrapper variants.
                variant["archive"]=row["archive"]+"#"+str(number)
                sources=source_rows(unit)
                keys={owner_key(p) for p,_ in sources}
                variant.update(status="STAGED",owners=sorted(keys))
                rows.append(variant)
                units.append((variant,sources,keys))
        except (OSError,ValueError,TypeError,RuntimeError) as exc:
            rows.append(dict(row,status="INTAKE_BLOCKED",reason=str(exc)))

    for root in args.acquisition:
        wanted=None if selected is None else {name for (collection,name) in selected if collection=="MY_STACK"}
        for path,meta,expected in receipt_inputs(root,wanted):
            if selected is not None:
                key=(meta["collection"],meta["archive"])
                require(key not in visited,"DUPLICATE_RETRY_INPUT")
                visited.add(key)
            if path is None:
                rows.append(meta)
            else:
                process(path,meta,expected=expected)
    for root in args.batches:
        for folder in sorted(root.glob("CP25-batch*")):
            folder=safe_root(folder)
            if not folder.is_dir():
                continue
            manifest=batch_manifest(folder)
            for outer in sorted(folder.glob("*.zip")):
                outer=safe_root(outer)
                prefix=str(outer.relative_to(root))
                if selected is not None and not any(
                        collection=="REST_OF_STACK" and old.get("batchArchive")==prefix
                        for (collection,_),old in selected.items()):
                    continue
                print("Historical batch:",prefix,flush=True)
                try:
                    with zipfile.ZipFile(outer) as z:
                        for member in z.infolist():
                            suffix=Path(member.filename).suffix.casefold()
                            if member.is_dir() or suffix not in stock.ARCHIVE_SUFFIXES:
                                continue
                            meta={"collection":"REST_OF_STACK","archive":prefix+"!/"+member.filename,
                                  "batchArchive":prefix,"batchMember":member.filename}
                            if selected is not None:
                                key=(meta["collection"],meta["archive"])
                                if key not in selected:
                                    continue
                                require(key not in visited,"DUPLICATE_RETRY_INPUT")
                                visited.add(key)
                            if stat.S_ISLNK(member.external_attr>>16):
                                rows.append(dict(meta,status="INTAKE_BLOCKED",reason="BATCH_MEMBER_SYMLINK"))
                                continue
                            # Do not extract by author filename or into original
                            # folders. Stream each nested archive to a unique
                            # workspace temp file and discard it after intake.
                            with tempfile.TemporaryDirectory(dir=run) as scratch:
                                path=Path(scratch)/("member"+suffix)
                                try:
                                    with z.open(member) as src,path.open("xb") as dst:
                                        shutil.copyfileobj(src,dst,1024*1024)
                                    require(path.stat().st_size==member.file_size,"BATCH_MEMBER_SIZE_MISMATCH")
                                    process(path,meta,manifest=manifest)
                                except (OSError,ValueError,RuntimeError,zipfile.BadZipFile) as exc:
                                    rows.append(dict(meta,status="INTAKE_BLOCKED",reason=str(exc)))
                except (OSError,ValueError,RuntimeError,zipfile.BadZipFile) as exc:
                    rows.append({"collection":"REST_OF_STACK","archive":prefix,
                                 "status":"INTAKE_BLOCKED","reason":str(exc)})
    if selected is not None:
        # Preserve missing/renamed entries as unresolved, not as successes.
        for key in sorted(selected.keys()-visited):
            rows.append(dict(selected[key],status="INTAKE_BLOCKED",reason="RETRY_INPUT_NOT_FOUND"))
        return rows, units
    for root in args.archives:
        for path in walk_files(root):
            if path.suffix.casefold() in stock.ARCHIVE_SUFFIXES:
                process(path,{"collection":"EXPLICIT_ARCHIVES","archive":str(path)})
    for root in args.source_tree:
        unit = stock.package(root)
        row = {"archive": root.name, "kind": "EXTRACTED_SOURCE_TREE",
               "lua": len(unit["lua"]), "reds": len(unit["red"]),
               "external": len(unit["external"]), "outside": len(unit["outside"])}
        rows.append(row)
        sources = source_rows(unit)
        if not sources or unit["outside"]:
            row["status"] = "REVIEW_SOURCE_LAYOUT"
            continue
        keys = {owner_key(p) for p, _ in sources}
        row["owners"] = sorted(keys)
        row["status"] = "STAGED"
        units.append((row, sources, keys))
    return rows, units


def cohorts(units):
    # Distinct archives with the same physical owner root must not blend
    # releases, even when individual filenames do not conflict. Greedy,
    # deterministic cohorts keep all distinct source-bearing packages tested.
    batches = []
    for row, sources, keys in units:
        for batch in batches:
            if not keys.intersection(batch["keys"]):
                break
        else:
            batch = {"keys": set(), "units": []}
            batches.append(batch)
        batch["keys"].update(keys)
        batch["units"].append((row, sources))
        row["cohort"] = batches.index(batch) + 1
    return batches


def verify_package(package, manifest):
    require(manifest.get("schemaVersion") == 3 and manifest.get("targetGame") == "2.5",
            "USE_COMPLETE_CP25_GCO_PACKAGE")
    require(len(manifest.get("analysisTools", [])) == 1, "MISSING_RESOLVER_MANIFEST")
    checks = [(x["executable"], x["sha256"]) for x in
              manifest["components"] + manifest["analysisTools"]]
    checks += [(x["path"], x["sha256"]) for x in manifest["payloads"]]
    checks += [(x["path"], x["sha256"]) for x in manifest["analysisTools"][0]["files"]]
    for rel, digest in checks:
        p = safe_root(package / rel_safe(rel))
        require(p.is_relative_to(package) and stock.sha_file(p).casefold() == digest.casefold(),
                "GCO_PACKAGE_HASH_MISMATCH: " + rel)


def exec_local(args, log, env, cwd=ROOT, timeout=1800):
    print("  " + log.stem, flush=True)
    with log.open("wb") as stream:
        result = subprocess.run([str(x) for x in args], cwd=cwd,
                                stdout=stream, stderr=subprocess.STDOUT,
                                env=env, timeout=timeout)
    require(result.returncode == 0,
            "COMMAND_FAILED: " + str(log) + " (exit " + str(result.returncode) + ")")


def prepare_tools(args, run, env):
    # Real checked-in managed code, not an old bundled Resolver or a mocked
    # generator. Build once; use ONLY installed SDK/packs/local NuGet cache.
    require(ROOT.is_relative_to(args.work), "PUT_GCO_CHECKOUT_INSIDE_WORKSPACE")
    git = subprocess.check_output(["git", "-C", str(ROOT), "rev-parse", "HEAD"],
                                  env=env, text=True).strip()
    require(not subprocess.check_output(["git", "-C", str(ROOT), "status",
                "--porcelain", "--untracked-files=no"], env=env, text=True).strip(),
            "COMMIT_OR_REVERT_TRACKED_CHECKOUT_CHANGES_FIRST")
    harness_project = ROOT / "tests/GTotalOptimizer.Core.Tests/GTotalOptimizer.Core.Tests.csproj"
    cet_project = ROOT / "components/cet/src/G.CETResolver.App/G.CETResolver.App.csproj"
    empty = run / "offline-nuget"
    empty.mkdir()
    harness = run / "harness"
    published = run / "current-resolver"
    for project, tag in ((harness_project, "harness"), (cet_project, "cet")):
        exec_local(["dotnet", "restore", project, "--source", empty, "-p:NuGetAudit=false"],
                   run / ("restore-" + tag + ".log"), env)
    exec_local(["dotnet", "build", harness_project, "-c", "Release", "--no-restore",
                "-o", harness], run / "build-harness.log", env)
    exec_local(["dotnet", "publish", cet_project, "-c", "Release", "--no-restore",
                "--self-contained", "false", "-o", published], run / "publish-cet.log", env)
    dll = harness / "GTotalOptimizer.Core.Tests.dll"
    require(dll.is_file() and (published / "G-CET-Resolver.exe").is_file(),
            "MANAGED_BUILD_OUTPUT_MISSING")
    return git, dll, published


def reuse_retry_tools(args, previous, prior_report, env):
    # Only the local intake driver and its living task record may differ.
    # The actual managed Resolver/harness sources must be unchanged.
    git=subprocess.check_output(["git","-C",str(ROOT),"rev-parse","HEAD"],env=env,text=True).strip()
    require(ROOT.is_relative_to(args.work),"PUT_GCO_CHECKOUT_INSIDE_WORKSPACE")
    require(not subprocess.check_output(["git","-C",str(ROOT),"status","--porcelain","--untracked-files=no"],
                                        env=env,text=True).strip(),"COMMIT_OR_REVERT_TRACKED_CHECKOUT_CHANGES_FIRST")
    prior_commit=prior_report["sourceCommit"]
    require(len(prior_commit)==40 and all(c in "0123456789abcdef" for c in prior_commit),"INVALID_PREVIOUS_SOURCE_COMMIT")
    changed=subprocess.check_output(["git","-C",str(ROOT),"diff","--name-only",prior_commit,git,"--"],
                                    env=env,text=True).splitlines()
    require(set(changed)<={"scripts/cp25/local/replay_updated_mods.py","CURRENT-TASK.md"},
            "PREVIOUS_REPLAY_MANAGED_SOURCE_CHANGED")
    package=safe_root(previous/"package")
    harness=safe_root(previous/"harness/GTotalOptimizer.Core.Tests.dll")
    original=safe_root(args.package/"components/manifest.json")
    base_hash=stock.sha_file(original)
    require(base_hash==prior_report["originalPackageManifestSha256"],"PREVIOUS_REPLAY_ORIGINAL_PACKAGE_CHANGED")
    manifest_path=safe_root(package/"components/manifest.json")
    require(stock.sha_file(manifest_path)==prior_report["sandboxPackageManifestSha256"],
            "PREVIOUS_REPLAY_SANDBOX_MANIFEST_CHANGED")
    manifest=read_json(manifest_path)
    require(manifest["analysisTools"][0]["sourceCommit"]==prior_commit,"PREVIOUS_REPLAY_RESOLVER_COMMIT_MISMATCH")
    verify_package(package,manifest)
    require("Build succeeded." in safe_root(previous/"build-harness.log").read_text(encoding="utf-8-sig",errors="replace"),
            "PREVIOUS_REPLAY_HARNESS_BUILD_NOT_VERIFIED")
    # The first run did not record historical harness hashes. Record the
    # reused bytes now and verify immutability during this retry; do not
    # claim retrospective byte-identity proof for that harness.
    harness_inventory={p.relative_to(harness.parent).as_posix():stock.sha_file(p)
                       for p in walk_files(harness.parent)}
    return prior_commit,harness,package,base_hash,git,harness_inventory


def stage_package(args, run, git, published):
    original_manifest = args.package / "components/manifest.json"
    manifest = read_json(original_manifest)
    verify_package(args.package, manifest)
    original_hash = stock.sha_file(original_manifest)
    package = run / "package"
    for directory in ("components", "runtime"):
        copy_tree(args.package / directory, package / directory)
    # The existing private replay replaces only the current managed
    # resolver publish. Native producers and their exact pins stay unchanged.
    resolver = package / RESOLVER
    for p in walk_files(published):
        rel = p.relative_to(published)
        require(rel.parts[:2] != ("runtime", "native"), "MANAGED_NATIVE_COLLISION")
        dst = resolver / rel
        if dst.exists():
            dst.unlink()  # independent sandbox file only
        copy_file(p, dst)
    entry = manifest["analysisTools"][0]
    entry["sha256"] = stock.sha_file(package / rel_safe(entry["executable"]))
    entry["sourceCommit"] = git
    entry["files"] = [{"path": p.relative_to(package).as_posix(),
                       "sha256": stock.sha_file(p)} for p in walk_files(resolver)]
    write_json(package / "components/manifest.json", manifest)
    require(stock.sha_file(original_manifest) == original_hash, "ORIGINAL_MANIFEST_CHANGED")
    verify_package(package, read_json(package / "components/manifest.json"))
    manager = package / rel_safe(next(x["executable"] for x in manifest["components"] if x["id"] == "cet"))
    return package, resolver, manager, original_hash


def stage_game(args, case, batch):
    game = case / "game"
    identity = {}
    for rel in IDENTITY_FILES:
        p = args.game / rel
        if p.is_file():
            identity[rel] = copy_file(p, game / rel)
    require("bin/x64/Cyberpunk2077.exe" in identity, "CP25_GAME_EXE_MISSING")
    # Original 0-Engine is a real source prerequisite, never a fake mod.
    # An explicitly tested archive that owns 0-Engine is kept separate.
    has_host = (CET / "0-Engine").as_posix().casefold() in batch["keys"]
    if not has_host:
        copy_tree(args.host, game / CET / "0-Engine")
    index = {}
    for row, sources in batch["units"]:
        for rel, src in sources:
            key = rel.casefold()
            require(key not in index, "SOURCE_CASE_COLLISION")
            index[key] = row["archive"]
            copy_file(src, game / rel_safe(rel))
    require((game / CET / "0-Engine/init.lua").is_file(), "SOURCE_HOST_INIT_MISSING")
    (game / RED).mkdir(parents=True, exist_ok=True)
    (game / EXT).mkdir(parents=True, exist_ok=True)
    return game, index, identity


def synthetic_capture(game, package, case_number, manager, env, case):
    # Actual source-derived literal registrations only; no invented mod
    # timings presented as measurements. Neutral test-only sentinel for a
    # missing domain allows Page 2's required paired-evidence path to run.
    def has_callbacks():
        for p in (game / CET).rglob("*.lua"):
            owner = p.relative_to(game / CET).parts[0].casefold()
            if owner in ("0-engine", "g-gc"):
                continue
            try:
                if replay.registrations(p.read_text(encoding="utf-8-sig"))[0]:
                    return True
            except UnicodeError:
                pass
        return False

    sentinels = []
    if not has_callbacks():
        p = game / CET / "GCO_LocalReplaySentinel/init.lua"
        require(not p.exists(), "SENTINEL_OWNER_COLLISION")
        p.parent.mkdir(parents=True)
        p.write_text('registerForEvent("onInit", function() end)\n', encoding="utf-8")
        sentinels.append("CET")
    # The shared synthesizer expects at least one source declaration.
    # Add a neutral declaration only when none is present in r6/scripts.
    import re
    declaration = re.compile(r"(?m)^\s*(?:(?:public|private|protected|static|final|native|cb)\s+)*func\s+[A-Za-z_]\w*\s*\(")
    if not any(declaration.search(p.read_text(encoding="utf-8-sig", errors="replace"))
               for p in (game / RED).rglob("*.reds")):
        p = game / RED / "GCO_LocalReplaySentinel.reds"
        require(not p.exists(), "SENTINEL_OWNER_COLLISION")
        p.write_text("public class GCOLocalReplaySentinel {\n public func Probe() -> Bool { return true; }\n}\n", encoding="utf-8")
        sentinels.append("REDscript")
    sid = uuid.uuid4().hex
    # Dated layout is mandatory; each cohort receives its own isolated
    # package RESULTS tree, so date names cannot collide.
    session = package / "RESULTS" / datetime.now().strftime("GCO-Capture-%d%m%Y_%H%M%S")
    cet, red = session / "G-CET", session / "G-REDscript"
    cet.mkdir(parents=True)
    callbacks, unresolved = replay.synthesize_cet(game, cet)
    declarations = replay.synthesize_red(game, red)
    exec_local([manager, "--report", "--capture", cet, "--json"],
               case / "reporter.log", env, timeout=240)
    require((cet / "CET_Summary.json").is_file(), "CET_SUMMARY_MISSING")
    write_json(session / "collection.json", {"SessionId": sid, "GameRoot": str(game),
        "Cet": replay.indexed(cet), "Redscript": replay.indexed(red),
        "FrameTimeCsv": None, "Restored": True, "CollectionAttempted": True,
        "PresentMonStopVerified": True, "CollectInvoked": True, "Skipped": [],
        "TargetGame": "2.5", "PackageManifestSha256": stock.sha_file(package / "components/manifest.json")})
    return sid, cet, dict(literalCallbacks=callbacks, unresolvedCallbackForms=unresolved,
                          declarations=declarations, testOnlySentinels=sentinels)


def run_case(args, run, batch, number, shared, harness, env, expected):
    case = run / ("cohort-%03d" % number)
    case.mkdir()
    # Copy package from the checked sandbox (never use the live package).
    package = case / "package"
    copy_tree(shared, package)
    resolver = package / RESOLVER
    manifest = read_json(package / "components/manifest.json")
    manager = package / rel_safe(next(x["executable"] for x in manifest["components"] if x["id"] == "cet"))
    env = dict(env, DOTNET_ROOT=str(package / "runtime"),
               DOTNET_ROOT_X64=str(package / "runtime"), DOTNET_MULTILEVEL_LOOKUP="0")
    game, ownership, identity = stage_game(args, case, batch)
    sid, cet, capture = synthetic_capture(game, package, number, manager, env, case)
    before = replay.inventory(game)

    def page(label):
        out = case / (label + ".json")
        exec_local(["dotnet", harness, "--cp25-semantic-replay", package, game, sid, out],
                   case / (label + ".log"), env)
        return read_json(out)

    first = page("page2-stock")
    require(replay.inventory(game) == before, "ANALYZE_GENERATE_MUTATED_INPUT")
    pass_data=first["pass"]
    outcome={"status":"PASS_NO_NEW_WORK" if pass_data is None else "GENERATED",
             "synthetic":capture,"targetIdentity":identity,"cetAnalysis":first["cet"],
             "redscriptPlan":[{k:row.get(k) for k in
                 ("Id","Status","Eligible","AlreadyComplete","SourceRefusal")}
                 for row in first["redPlan"]["Rules"]],
             "redscriptSkipped":first["availability"]["RedscriptSkipped"],
             "cetSkipped":[],"output":None,"changedOriginalFilesByArchive":{}}
    # The actual Page 2 ZIP is the evidence. Never install/apply it or run a
    # repeat, compiler, syntax, runtime or optimization-correctness test.
    if pass_data is not None:
        zpath=Path(pass_data["ZipPath"])
        require(zpath.resolve().is_relative_to(case),"GENERATED_ZIP_OUTSIDE_CASE")
        side=read_json(Path(str(zpath)+".ownership.json"))
        emitted=Counter()
        new_files=0
        for item in side["files"]:
            rel=rel_safe(item["path"])
            group=ownership.get(rel.as_posix().casefold())
            if group:
                if (item.get("originalSha256") or "").casefold() != item["optimizedSha256"].casefold():
                    emitted[group]+=1
            else:
                new_files+=1
        outcome.update(output={k:pass_data[k] for k in
                       ("CetTransforms","RedscriptEdits","GeneratedFiles")},
                       changedOriginalFilesByArchive=dict(emitted),
                       newOrFrameworkFiles=new_files,
                       redscriptApplied=side["redscriptAppliedRules"],
                       redscriptSkipped=side["redscriptSkippedRules"],
                       cetSkipped=pass_data["CetSkipDetails"])
    write_json(case/"case-summary.json",outcome)
    # The shared Page 2 service intentionally discards the raw owner report.
    # Retain existing owner diagnostic probe for per-rule recognition and
    # skip reasons (including no-op cases), not an optimized-source repeat.
    try:
        owner,_=replay.owner_probe(resolver,manager,package,game,cet,case,"stock",expected)
        outcome["cetRuleResults"]=owner
    except (OSError,ValueError,RuntimeError,subprocess.SubprocessError) as exc:
        outcome["cetDiagnosticError"]=str(exc)
    require(replay.inventory(game)==before,"OWNER_PROBE_MUTATED_INPUT")
    write_json(case/"case-summary.json",outcome)
    return outcome


def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("--package", type=Path, required=True, help="Extracted full GCO 2.5 package, read-only")
    p.add_argument("--acquisition", type=Path, action="append", default=[], help="MY STACK acquisition queue/receipt root")
    p.add_argument("--batches", type=Path, action="append", default=[], help="REST OF STACK historical nested batch root")
    p.add_argument("--archives", type=Path, action="append", default=[], help="Optional individual ZIP/7z/RAR directory; repeat if needed")
    p.add_argument("--source-tree", type=Path, action="append", default=[], help="Optional extracted game-relative mod source collection")
    p.add_argument("--game", type=Path, default=DEFAULT_GAME, help="Read-only CP2.5 executable/framework source")
    p.add_argument("--host", type=Path, help="Original 0-Engine folder if not physically deployed")
    p.add_argument("--work", type=Path, default=WORKSPACE)
    p.add_argument("--retry-from",type=Path,help="Prior local replay-summary.json: retry ZIP_READER_MISSING entries only")
    a = p.parse_args()
    require(os.name == "nt", "RUN_ON_LOCAL_WINDOWS_PC")
    a.work = safe_root(a.work)
    require(a.work == safe_root(WORKSPACE), "USE_EXTERNAL_CP25_WORKSPACE")
    a.package, a.game = safe_root(a.package), safe_root(a.game)
    if not (a.acquisition or a.batches or a.archives or a.source_tree):
        a.acquisition=[DEFAULT_ACQUISITION]
        a.batches=[DEFAULT_BATCHES]
    a.acquisition=[safe_root(x) for x in a.acquisition]
    a.batches=[safe_root(x) for x in a.batches]
    a.archives=[safe_root(x) for x in a.archives]
    a.source_tree=[safe_root(x) for x in a.source_tree]
    a.host = safe_root(a.host or (a.game / CET / "0-Engine"))
    for root in [a.game, a.package, a.host, *a.acquisition, *a.batches, *a.archives, *a.source_tree,
                 *(x.resolve() for x in PROTECTED if x.exists())]:
        # Package/archive inputs may be in workspace (common), but the
        # unique new output cannot be inside any read-only input directory.
        require(root != a.work and not a.work.is_relative_to(root),
                "WORKSPACE_INSIDE_READ_ONLY_INPUT")
    prior_report=None
    retry_rows=None
    if a.retry_from:
        a.retry_from=safe_root(a.retry_from)
        require(a.retry_from.is_relative_to(a.work) and a.retry_from.name=="replay-summary.json"
                and a.retry_from.parent.name.startswith("Updated-Mod-Replay-"),"USE_PREVIOUS_LOCAL_REPLAY_SUMMARY")
        require(not a.archives and not a.source_tree,"RETRY_USES_ORIGINAL_COLLECTIONS_ONLY")
        prior_report=read_json(a.retry_from)
        require(prior_report["scope"]=="LOCAL_SYNTHETIC_GENERATOR_REPLAY" and prior_report["target"]=="2.5"
                and prior_report["status"] in ("COMPLETE","REVIEW_REQUIRED"),"INVALID_PREVIOUS_REPLAY")
        retry_rows=[x for x in prior_report["archiveResults"]
                    if x.get("status")=="REVIEW_ARCHIVE_LAYOUT" and x.get("reason")=="ZIP_READER_MISSING"]
        require(retry_rows and all(x["collection"] in ("MY_STACK","REST_OF_STACK") for x in retry_rows),
                "NO_MISSING_READER_ENTRIES_TO_RETRY")
        previous_seen={x["sha256"] for x in prior_report["archiveResults"]
                       if x.get("status") in ("REPLAYED_WITH_SOURCE_OUTPUT","REPLAYED_NO_SOURCE_OUTPUT",
                                             "NO_REWRITE_SOURCE","DUPLICATE_BYTES") and "sha256" in x}
        require(not previous_seen.intersection(x["sha256"] for x in retry_rows),
                "RETRY_ALREADY_PROCESSED_BYTES")
    run = Path(tempfile.mkdtemp(prefix="Updated-Mod-Replay-", dir=a.work))
    for root in [a.game, a.package, a.host, *a.acquisition, *a.batches, *a.archives, *a.source_tree, *PROTECTED]:
        require(not overlaps(run, root.resolve()), "WORKSPACE_OVERLAPS_INPUT")
    env = dict(os.environ, DOTNET_CLI_TELEMETRY_OPTOUT="1",
               DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE="true",
               DOTNET_NOLOGO="1", GCO_STOCK_7ZIP=str(Path(os.environ["ProgramFiles"]) / "7-Zip/7z.exe"))
    tmp = run / "temp"
    tmp.mkdir()
    env.update(TEMP=str(tmp), TMP=str(tmp), TMPDIR=str(tmp))
    tempfile.tempdir=str(tmp)
    os.environ.update(TEMP=str(tmp),TMP=str(tmp),TMPDIR=str(tmp))
    # Archive reader runs in this Python process, not the child env.
    if Path(env["GCO_STOCK_7ZIP"]).is_file():
        os.environ["GCO_STOCK_7ZIP"]=env["GCO_STOCK_7ZIP"]
    elif os.environ.get("GCO_STOCK_7ZIP"):
        env["GCO_STOCK_7ZIP"]=os.environ["GCO_STOCK_7ZIP"]
    else:
        env.pop("GCO_STOCK_7ZIP",None)
    report = {"scope": "LOCAL_SYNTHETIC_GENERATOR_REPLAY", "target": "2.5",
              "gameplayValidated": False, "compilerValidated": False,
              "archiveResults": [], "cohorts": [], "status": "STARTED"}
    out = run / "replay-summary.json"
    print("Local workspace:", run, flush=True)
    try:
        # Validate source trees before archive intake; never traverse links.
        for root in [*a.source_tree]:
            list(walk_files(root))
        if retry_rows is not None:
            reader=os.environ.get("GCO_STOCK_7ZIP") or shutil.which("7z") or shutil.which("7zz")
            require(reader and Path(reader).is_file(),"ZIP_READER_MISSING_INSTALL_OR_SET_GCO_STOCK_7ZIP")
            exec_local([reader,"i"],run/"7zip-preflight.log",env,timeout=30)
            report.update(retryFrom=str(a.retry_from),retryFromSha256=stock.sha_file(a.retry_from),
                          retryInputCount=len(retry_rows),
                          retryUniqueArchiveCount=len({x["sha256"] for x in retry_rows}))
            print("Retry entries:",len(retry_rows),"unique hashes:",report["retryUniqueArchiveCount"],flush=True)
            git,harness,package,base_hash,driver_git,harness_inventory=reuse_retry_tools(
                a,a.retry_from.parent,prior_report,env)
            report.update(reusedManagedBuild=True,driverCommit=driver_git,
                          reusedHarnessSha256=harness_inventory,
                          sourceCommit=git,originalPackageManifestSha256=base_hash,
                          sandboxPackageManifestSha256=stock.sha_file(package/"components/manifest.json"))
        rows, units = intake(a, run, retry_rows)
        report["archiveResults"] = rows
        batches = cohorts(units)
        report["sourcePackages"] = len(units)
        report["cohortCount"] = len(batches)
        write_json(out, report)
        if retry_rows is None:
            require(batches, "NO_SUPPORTED_SOURCE_PACKAGES_FOUND")
            git, harness, published = prepare_tools(a, run, env)
            package, _, _, base_hash = stage_package(a, run, git, published)
            report.update(sourceCommit=git, originalPackageManifestSha256=base_hash,
                          sandboxPackageManifestSha256=stock.sha_file(package / "components/manifest.json"))
        library = read_json(ROOT / "components/cet/resolver-knowledge/semantic-library.json")
        expected = {x["id"] for x in library["entries"]}
        for number, batch in enumerate(batches, 1):
            print("Cohort", number, "/", len(batches), "packages:", len(batch["units"]), flush=True)
            result = {"cohort": number, "archives": [row["archive"] for row, _ in batch["units"]]}
            try:
                result.update(run_case(a, run, batch, number, package, harness, env, expected))
            except (OSError, ValueError, RuntimeError, subprocess.SubprocessError) as exc:
                result.update(status="REPLAY_FAILED", reason=str(exc).replace(str(run), "[WORKSPACE]"))
                log=run/("cohort-%03d" % number)/"page2-stock.log"
                if log.is_file():
                    import re
                    raw=log.read_text(encoding="utf-8-sig",errors="replace")
                    result["stageDiagnostics"]=[line for line in raw.splitlines() if line.startswith("REPLAY_STAGE_")]
                    result["failureCodes"]=sorted(set(re.findall(r"\b(?:GCO|GRSP|REPLAY|REDSCRIPT|CP25|SOURCE)_[A-Z0-9_]{5,100}\b",raw)))
                    result["localDiagnosticLog"]=str(log.relative_to(run))
            report["cohorts"].append(result)
            for row, _ in batch["units"]:
                row["cohortStatus"]=result["status"]
                row["changedOriginalFiles"]=result.get("changedOriginalFilesByArchive",{}).get(row["archive"],0)
                row["status"]=("REPLAYED_WITH_SOURCE_OUTPUT" if row["changedOriginalFiles"]
                               else "REPLAYED_NO_SOURCE_OUTPUT") if result["status"] in (
                               "GENERATED","PASS_NO_NEW_WORK") else result["status"]
            write_json(out, report)
        if retry_rows is not None:
            require({p.relative_to(harness.parent).as_posix():stock.sha_file(p)
                     for p in walk_files(harness.parent)}==harness_inventory,
                    "PREVIOUS_REPLAY_HARNESS_MUTATED")
            require(stock.sha_file(package/"components/manifest.json")==report["sandboxPackageManifestSha256"],
                    "PREVIOUS_REPLAY_SANDBOX_MANIFEST_MUTATED")
            verify_package(package,read_json(package/"components/manifest.json"))
            require(stock.sha_file(a.retry_from)==report["retryFromSha256"],"PREVIOUS_REPLAY_SUMMARY_MUTATED")
        report["status"] = "REVIEW_REQUIRED" if any(
            x["status"] not in ("REPLAYED_WITH_SOURCE_OUTPUT","REPLAYED_NO_SOURCE_OUTPUT","DUPLICATE_BYTES","NO_REWRITE_SOURCE")
            or x.get("provenanceStatus")=="UNMATCHED_HASH"
            for x in rows) or any(x.get("cetSkipped") or x.get("redscriptSkipped")
                                  or x.get("cetDiagnosticError") or x.get("cetRuleResults", {}).get("skipped") for x in report["cohorts"]) else "COMPLETE"
    except (OSError, ValueError, RuntimeError, subprocess.SubprocessError) as exc:
        report.update(status="BLOCKED", reason=str(exc).replace(str(run), "[WORKSPACE]"))
    finally:
        write_json(out, report)
        with (run / "archive-results.csv").open("w", encoding="utf-8-sig", newline="") as f:
            writer = csv.DictWriter(f, fieldnames=["collection","archive","modId","fileId","name","version","sha256","status","cohort","cohortStatus","changedOriginalFiles","variant","wrapper","lua","reds","external","ignoredScriptPaths","outside","provenanceStatus","reason"], extrasaction="ignore")
            writer.writeheader()
            writer.writerows(report["archiveResults"])
        print("STATUS:", report["status"], flush=True)
        print("SEND ME:", out, flush=True)
    return 0 if report["status"] == "COMPLETE" else 2 if report["status"] == "REVIEW_REQUIRED" else 1


if __name__ == "__main__":
    sys.exit(main())
