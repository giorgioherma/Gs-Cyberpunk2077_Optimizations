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

class ArchiveRefusal(RuntimeError):
    def __init__(self,code,detail):
        super().__init__(code)
        self.detail=detail

def payload_profile(items):
    # Fixed vocabulary only; never emit private paths or filenames.
    counts=Counter()
    prefixes=set()
    for item in items:
        if item.is_dir():
            continue
        parts=item.filename.replace(chr(92),"/").casefold().split("/")
        suffix=PurePosixPath(parts[-1]).suffix
        anchors=[i for i,p in enumerate(parts[:-1]) if p in GAME_ROOTS]
        rel=parts[anchors[0]:] if anchors else []
        if anchors:
            prefixes.add(tuple(parts[:anchors[0]]))
        if "fomod" in parts[:-1]:
            kind="INSTALLER_METADATA"
        elif suffix in SCRIPT_SUFFIXES:
            kind="REDSCRIPT" if suffix==".reds" else "LUA"
            if not anchors:
                counts["UNANCHORED_"+kind]+=1
        elif suffix in (".dll",".asi",".exe"):
            kind="NATIVE_BINARY"
            if not anchors:
                counts["UNANCHORED_NATIVE"]+=1
        elif suffix==".archive":
            kind="GAME_ARCHIVE"
        elif suffix==".xl" and rel[:3]==["archive","pc","mod"]:
            kind="ARCHIVEXL_DATA"
        elif rel[:2]==["r6","tweaks"] and suffix in (".yaml",".yml",".tweak"):
            kind="TWEAKXL_DATA"
        elif rel[:1]==["mods"] and suffix in (".json",".tweak",".yaml",".yml"):
            kind="REDMOD_DATA"
        elif suffix in (".zip",".7z",".rar"):
            kind="NESTED_ARCHIVE"
        elif suffix in (".txt",".md",".pdf",".png",".jpg",".jpeg",".webp"):
            kind="DOCUMENT_OR_IMAGE"
        elif suffix in (".ini",".json",".yaml",".yml",".xml",".toml",".cfg",".tweak",".xl"):
            kind="CONFIG_OR_DATA"
        else:
            kind="OTHER_PAYLOAD"
        counts[kind]+=1
    return {"fileKinds":dict(sorted(counts.items())),"gameRootPrefixes":len(prefixes)}

class SevenZipEntry:
    def __init__(self, fields):
        self.filename=fields["Path"]
        self.file_size=int(fields.get("Size","0"))
        self.external_attr=0
        self.directory=fields.get("Folder")=="+" or fields.get("Attributes","").startswith("D")
        attrs=fields.get("Attributes","")
        reasons=[]
        for field,reason in (("Symbolic Link","SYMBOLIC_LINK_FIELD"),
                             ("Hard Link","HARD_LINK_FIELD"),("Copy Link","COPY_LINK_FIELD")):
            # 7-Zip CFieldPrinter::PrintItemInfo emits the property label
            # even for VT_EMPTY. Only an actual target constitutes a link.
            if fields.get(field,"")!="":
                reasons.append(reason)
        if fields.get("Alternate Stream","-")!="-":
            reasons.append("ALTERNATE_STREAM")
        if re.search(r"(?:^|\s)l[rwxstST-]{9}(?:$|\s)",attrs):
            reasons.append("POSIX_SYMLINK")
        if "L" in attrs.split(" ")[0]:
            reasons.append("WINDOWS_REPARSE_POINT")
        if fields.get("Encrypted","-")!="-":
            reasons.append("ENCRYPTED_OR_UNKNOWN_FLAG")
        if reasons:
            raise ArchiveRefusal("ZIP_LINK_OR_ENCRYPTED","+".join(reasons))
        require(self.file_size>=0,"ZIP_INVALID_SIZE")

    def is_dir(self):
        return self.directory

class SevenZipReader:
    # Never extract to disk: inspect metadata and stream only exact script entries.
    # Disable wildcard matching and interactive prompts. Bound listing/read output.
    def __init__(self, archive):
        self.archive=archive.resolve()
        self.exe=os.environ.get("GCO_STOCK_7ZIP") or shutil.which("7z") or shutil.which("7zz")
        require(bool(self.exe),"ZIP_READER_MISSING")

    def __enter__(self):
        return self

    def __exit__(self,*args):
        return False

    def command(self,args,limit):
        # A temporary output file avoids pipe deadlocks; monitor output and deadline.
        import time
        with tempfile.TemporaryFile() as output:
            with subprocess.Popen([self.exe,*args],stdin=subprocess.DEVNULL,
                                  stdout=output,stderr=subprocess.DEVNULL) as proc:
                deadline=time.monotonic()+120
                while proc.poll() is None:
                    if os.fstat(output.fileno()).st_size>limit or time.monotonic()>deadline:
                        proc.kill()
                        proc.wait()
                        raise RuntimeError("ZIP_READER_LIMIT")
                    time.sleep(0.02)
                require(proc.returncode==0,"ZIP_UNREADABLE_OR_UNSUPPORTED")
            require(os.fstat(output.fileno()).st_size<=limit,"ZIP_READER_LIMIT")
            output.seek(0)
            return output.read(limit+1)

    def infolist(self):
        listing=self.command(["l","-slt","-sccUTF-8","-pGCO_NO_PASSWORD","--",str(self.archive)],32*1024*1024)
        lines=listing.decode("utf-8-sig").splitlines()
        require("----------" in lines,"ZIP_UNREADABLE_OR_UNSUPPORTED")
        entries=[]
        fields={}
        for line in lines[lines.index("----------")+1:]+[""]:
            if not line:
                if fields:
                    require("Path" in fields and "Size" in fields,"ZIP_INVALID_LISTING")
                    entries.append(SevenZipEntry(fields))
                    fields={}
                continue
            key,sep,value=line.partition(" = ")
            require(bool(sep) and key not in fields,"ZIP_INVALID_LISTING")
            fields[key]=value
        require(0<len(entries)<=100000,"ZIP_ENTRY_LIMIT")
        return entries

    def read(self,item):
        data=self.command(["x","-so","-spd","-sccUTF-8","-pGCO_NO_PASSWORD","--",
                           str(self.archive),item.filename],item.file_size)
        require(len(data)==item.file_size,"ZIP_SCRIPT_SIZE_MISMATCH")
        return data

def archive_package(archive, work, index, archive_hash=None, *, scripts_only=False):
    # Read only scripts into an isolated workspace; never extract executable
    # payloads or install anything. Preserve the package boundary, including
    # mixed r6/bin content and any single enclosing directory.
    root=work/"stock-archives"/str(index)
    root.mkdir(parents=True)
    label=archive.name
    archive_hash=archive_hash or sha_file(archive)
    profile=None
    try:
        with (zipfile.ZipFile(archive) if archive.suffix.casefold()==".zip" else SevenZipReader(archive)) as z:
            entries=[]
            roots=set()
            unanchored_payload=False
            items=z.infolist()
            profile=payload_profile(items) if not scripts_only else None
            ignored_scripts=0
            for item in items:
                if item.is_dir(): continue
                raw=item.filename.replace("\\","/")
                parts=raw.split("/")
                if scripts_only:
                    # Only exact source-root sequences identify payloads, never
                    # the first generic directory name (e.g. a wrapper "mods").
                    suffix=PurePosixPath(raw).suffix.casefold()
                    folded=tuple(p.casefold() for p in parts)
                    matches=[i for prefix, extension in ((LUA,".lua"),(RED,".reds"),(EXT,".reds"))
                             if suffix==extension
                             for i in range(len(parts)-len(prefix.parts))
                             if folded[i:i+len(prefix.parts)]==prefix.parts]
                    if not matches:
                        ignored_scripts+=int(suffix in SCRIPT_SUFFIXES)
                        continue
                    require(len(matches)==1,"ZIP_AMBIGUOUS_SCRIPT_ROOT")
                require(len(parts)<=64 and all(
                    p and p not in (".","..") and not p.endswith((" ",".")) and
                    not any(c in p for c in ':<>|?*"') and
                    not any(ord(c)<32 for c in p) and
                    p.split(".")[0].casefold() not in
                    {"con","prn","aux","nul",*[f"com{i}" for i in range(1,10)],*[f"lpt{i}" for i in range(1,10)]}
                    for p in parts), "ZIP_UNSAFE_PATH")
                require(not stat.S_ISLNK(item.external_attr>>16),"ZIP_SYMLINK")
                anchors=matches if scripts_only else [i for i,p in enumerate(parts[:-1]) if p.casefold() in GAME_ROOTS]
                if anchors:
                    start=anchors[0]
                    wrapper=tuple(p.casefold() for p in parts[:start])
                    roots.add(wrapper)
                    entries.append((item,parts[start:],wrapper))
                elif PurePosixPath(raw).suffix.casefold() in SCRIPT_SUFFIXES|{".dll",".asi"}:
                    raise RuntimeError("ZIP_UNRECOGNIZED_SCRIPT_OR_NATIVE_LAYOUT")
                elif PurePosixPath(raw).suffix.casefold() not in {".txt",".md",".pdf"}:
                    unanchored_payload=True
            if not scripts_only:
                require(len(roots)==1,"ZIP_NO_OR_MULTIPLE_GAME_ROOTS")
            variants={wrapper:root/("variant-%04d" % (i+1))
                      for i,wrapper in enumerate(sorted(roots))} if scripts_only else {}
            seen=set()
            total=0
            natives=0
            other=0
            asset_only=not unanchored_payload
            for item,parts,wrapper in entries:
                key=(wrapper,"/".join(parts).casefold()) if scripts_only else "/".join(parts).casefold()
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
                    dst=(variants[wrapper] if scripts_only else root).joinpath(*parts)
                    dst.parent.mkdir(parents=True,exist_ok=True)
                    with dst.open("xb") as stream:
                        stream.write(z.read(item))
                else:
                    other+=1
                    # Only known asset payloads; config, unknown binaries and metadata
                    # are not evidence of an asset-only package.
                    if not (parts[0].casefold()=="archive" and suffix==".archive"):
                        asset_only=False
        if scripts_only:
            # Distinct wrapper prefixes stay independent; the caller can
            # cohort disjoint owners but must never merge alternative versions.
            units=[]
            for wrapper,variant in variants.items():
                unit=package(variant)
                unit.update(name=label,archiveSha256=archive_hash,
                            wrapper="/".join(wrapper))
                units.append(unit)
            return {"variants":units,"ignoredScriptPaths":ignored_scripts}
        unit=package(root)
        unit.update(name=label, archiveSha256=archive_hash, nativeCount=natives,
                    unvalidatedPayloadFiles=other, payloadProfile=profile, assetOnly=asset_only and other>0 and not natives and not (unit["red"] or unit["lua"] or unit["external"] or unit["outside"]))
        return unit
    except (RuntimeError,zipfile.BadZipFile,NotImplementedError,OSError,ValueError) as exc:
        # Keep raw private paths/messages out of public CI reports.
        code=str(exc)
        if not re.fullmatch(r"ZIP_[A-Z_]+",code): code="ZIP_UNREADABLE_OR_UNSUPPORTED"
        shutil.rmtree(root,ignore_errors=True)
        return {"kind":"package","batch":"incoming","name":label,"root":root,
                "red":[],"lua":[],"external":[],"native":[],"outside":[],
                "red_names":[],"lua_names":[],"archiveError":code,"archiveSha256":archive_hash,
                "archiveErrorDetail":getattr(exc,"detail",None),"payloadProfile":profile}

def sha_file(path):
    digest=hashlib.sha256()
    with path.open("rb") as stream:
        while chunk:=stream.read(1024*1024):
            digest.update(chunk)
    return digest.hexdigest()


ARCHIVE_SUFFIXES = {".zip", ".7z", ".rar"}
ARCHIVE_RESULTS_SCHEMA = "gco.cp25.archive-results.v1"

def framework_family(label):
    # Known baseline archive identity, not a mod compatibility heuristic.
    # Nexus archive titles include a stable mod ID followed by version/timestamp.
    name=Path(label).name
    m=re.fullmatch(r"(.+?)-([1-9]\d{2,})-(v?\d[\w.-]*)-(\d{10})\.(zip|7z|rar)",name,re.I)
    if m:
        return ("nexus",norm(m[1]),m[2])
    # Nexus also emits space-separated filenames with ISO download timestamps.
    m=re.fullmatch(r"(.+?) ([1-9]\d{2,}) (v?\d[\w.-]*) \d{4}-\d{2}-\d{2}T\d{2}-\d{2}Z [A-Za-z0-9_-]+\.(zip|7z|rar)",name,re.I)
    if m:
        return ("nexus",norm(m[1]),m[2])
    m=re.fullmatch(r"(.+?)[_-]v?\d+(?:[.-]\d+){1,5}\.(zip|7z|rar)",name,re.I)
    if m:
        return ("release",norm(m[1]))
    return None

def is_baseline_family(family, known):
    if family is None:
        return False
    if family in known:
        return True
    # A pinned official release name can also identify the exact same
    # framework title in Nexus's versioned archive naming convention.
    # Do not match substrings or infer other Nexus IDs from title alone
    # when a known Nexus identity already exists.
    if family[0]=="nexus":
        title=family[1]
        return ("release",title) in known and not any(
            x[0]=="nexus" and x[1]==title for x in known)
    return False

def archive_context(provider_evidence,core_evidence,deps,baseline,legacy_baseline,rtti):
    # The workflow cache key also binds the actual checker, compiler/vanilla
    # fixture, provider bundle, RTTI dumps and resolver source inputs.
    payload={"providers":[(p["owner"],p["assetSha256"]) for p in provider_evidence],
             "core":core_evidence,
             "dependencies":[(d["id"],d.get("archiveSha256"),d["state"]) for d in deps],
             "baseline":baseline["state"],"legacy":legacy_baseline["state"],"rtti":rtti}
    return hashlib.sha256(json.dumps(payload,sort_keys=True).encode()).hexdigest()

def load_archive_cache(path,context):
    if path is None or not path.is_file():
        return {}
    try:
        data=json.loads(path.read_text(encoding="utf-8"))
        if data.get("schema")!=ARCHIVE_RESULTS_SCHEMA or data.get("context")!=context:
            return {}
        rows=data["results"]
        if not isinstance(rows,list):
            return {}
        found={}
        for row in rows:
            h=row.get("archiveSha256")
            if not isinstance(h,str) or not re.fullmatch("[a-f0-9]{64}",h) or h in found:
                return {}
            if row.get("group")=="BASELINE":
                if row.get("state")!="BASELINE": return {}
            elif (row.get("scope")!="package" or
                  row.get("group") not in {"YES_SOURCE","NO_SOURCE","UNRESOLVED",
                      "DEPENDENCY_OR_CHANGED_IMPORT","MIGRATION_INCOMPATIBILITY_CANDIDATE","CET_RTTI_MIGRATION_REVIEW"} or
                  not all(isinstance(row.get(k),dict) for k in ("redscript","cet","cetRtti","legacy231"))):
                return {}
            found[h]=row
        return found
    except (OSError,ValueError,TypeError,AttributeError,KeyError):
        return {}

def split_superseded(cumulative, replacements):
    """Produce the active view and retain exact old results separately.

    Only owner-provided, manifest-backed identity pairs are accepted. A
    replacement must itself have a checked archive row (including a negative
    result or baseline exclusion). No filename/version guessing is involved.
    """
    require(isinstance(replacements,list),"STOCK_SUPERSESSION_FORMAT")
    links={}
    for pair in replacements:
        require(isinstance(pair,dict),"STOCK_SUPERSESSION_PAIR")
        old,new=pair.get("originalSha256"),pair.get("replacementSha256")
        require(all(isinstance(h,str) and re.fullmatch(r"[a-f0-9]{64}",h)
                    for h in (old,new)) and old!=new and old not in links,
                "STOCK_SUPERSESSION_IDENTITY")
        require(all(isinstance(pair.get(k),str) and re.fullmatch(r"[1-9][0-9]*",pair[k])
                    for k in ("modId","originalFileId","replacementFileId")) and
                pair["originalFileId"]!=pair["replacementFileId"],
                "STOCK_SUPERSESSION_NEXUS_IDENTITY")
        links[old]=new
    endpoints={}
    for old in links:
        seen={old}
        new=links[old]
        while new in links:
            require(new not in seen,"STOCK_SUPERSESSION_CYCLE")
            seen.add(new)
            new=links[new]
        require(new in cumulative,"STOCK_SUPERSESSION_REPLACEMENT_NOT_CHECKED")
        endpoints[old]=new
    active={h:r for h,r in cumulative.items() if h not in endpoints}
    historical={h:dict(r,supersededByArchiveSha256=endpoints[h])
                for h,r in cumulative.items() if h in endpoints}
    return active,historical

def check_supersession_contract():
    a,b,c,d=("a"*64,"b"*64,"c"*64,"d"*64)
    def pair(old,new,old_id="1",new_id="2"):
        return {"originalSha256":old,"replacementSha256":new,
                "modId":"123","originalFileId":old_id,"replacementFileId":new_id}
    ledger={a:{"group":"YES_SOURCE"},b:{"group":"UNRESOLVED"},
            c:{"group":"BASELINE"}}
    active,historical=split_superseded(ledger,[pair(a,b)])
    require(set(active)=={b,c} and active[b]["group"]=="UNRESOLVED" and
            historical[a]["group"]=="YES_SOURCE" and
            historical[a]["supersededByArchiveSha256"]==b and
            split_superseded(ledger,[pair(a,b)])==(active,historical) and
            ledger[a]=={"group":"YES_SOURCE"},
            "STOCK_SUPERSESSION_ACTIVE_HISTORY_CONTRACT")
    chain_active,chain_old=split_superseded(ledger,[pair(a,b),pair(b,c,"2","3")])
    require(set(chain_active)=={c} and set(chain_old)=={a,b} and
            all(r["supersededByArchiveSha256"]==c for r in chain_old.values()),
            "STOCK_SUPERSESSION_CHAIN_CONTRACT")
    for pairs,code in (([pair(a,d)],"STOCK_SUPERSESSION_REPLACEMENT_NOT_CHECKED"),
                       ([pair(a,b),pair(b,a)],"STOCK_SUPERSESSION_CYCLE"),
                       ([pair(a,b),pair(a,c)],"STOCK_SUPERSESSION_IDENTITY"),
                       ([pair(a,a)],"STOCK_SUPERSESSION_IDENTITY")):
        try:
            split_superseded(ledger,pairs)
        except RuntimeError as error:
            require(str(error)==code,"STOCK_SUPERSESSION_REFUSAL_DIAGNOSTIC")
        else:
            raise RuntimeError("STOCK_SUPERSESSION_UNSAFE_ACCEPTANCE")

def stage_stock_batch(bundle, expected_hash, work, retain=None):
    # Outer transport ZIP contains original mod archives, not an installed stack.
    # Preserve exact inner bytes and filenames; never execute or unpack mod code here.
    require(re.fullmatch(r"[a-f0-9]{64}",expected_hash or "") is not None,
            "STOCK_BATCH_HASH_REQUIRED")
    require(bundle.is_file() and sha_file(bundle)==expected_hash,
            "STOCK_BATCH_BYTES_MISSING_OR_MISMATCH")
    root=work/"stock-batch"
    root.mkdir(parents=True)
    try:
        with zipfile.ZipFile(bundle) as z:
            members=[]
            seen=set()
            for item in z.infolist():
                if item.is_dir():
                    continue
                parts=item.filename.replace("\\","/").split("/")
                require(len(parts)<=64 and all(
                    p and p not in (".","..") and not p.endswith((" ",".")) and
                    not any(c in p for c in ':<>|?*"') and
                    not any(ord(c)<32 for c in p) and
                    p.split(".")[0].casefold() not in
                    {"con","prn","aux","nul",*[f"com{i}" for i in range(1,10)],*[f"lpt{i}" for i in range(1,10)]}
                    for p in parts), "STOCK_BATCH_UNSAFE_PATH")
                require(not stat.S_ISLNK(item.external_attr>>16),"STOCK_BATCH_SYMLINK")
                name=parts[-1]
                suffix=PurePosixPath(name).suffix.casefold()
                if suffix in (".csv",".json",".txt"):
                    continue
                require(suffix in ARCHIVE_SUFFIXES,"STOCK_BATCH_UNEXPECTED_PAYLOAD")
                key=name.casefold()
                require(key not in seen,"STOCK_BATCH_FILENAME_COLLISION")
                seen.add(key)
                members.append((item,name))
            require(0<len(members)<=2000 and sum(i.file_size for i,_ in members)<=8*1024**3,
                    "STOCK_BATCH_COUNT_OR_SIZE")
            for item,name in members:
                with z.open(item) as src,(root/name).open("xb") as dst:
                    shutil.copyfileobj(src,dst,1024*1024)
                if retain is not None and not retain(sha_file(root/name)):
                    (root/name).unlink()
        return sorted(root.iterdir())
    except (RuntimeError,zipfile.BadZipFile,NotImplementedError,OSError) as exc:
        shutil.rmtree(root,ignore_errors=True)
        code=str(exc)
        if not re.fullmatch(r"STOCK_BATCH_[A-Z_]+",code):
            code="STOCK_BATCH_UNREADABLE"
        raise RuntimeError(code) from None

def check_stock_batch_contract(work):
    fixture=work/"transport-contract.zip"
    payload=b"original archive bytes"
    with zipfile.ZipFile(fixture,"w") as z:
        z.writestr("CP25-batch/Mod [a].zip",payload)
        z.writestr("CP25-batch/Other.7z",b"other")
        z.writestr("CP25-batch/collection-manifest.csv","metadata")
    stage=work/"transport-contract-work"
    stage.mkdir()
    paths=stage_stock_batch(fixture,sha_file(fixture),stage)
    require([p.name for p in paths]==["Mod [a].zip","Other.7z"] and
            paths[0].read_bytes()==payload,"STOCK_BATCH_PRESERVATION_CONTRACT")
    def refuse(label,expected):
        target=work/("transport-refusal-"+label)
        target.mkdir()
        try:
            stage_stock_batch(fixture,expected,target)
        except RuntimeError as exc:
            require(str(exc)==label,"STOCK_BATCH_REFUSAL_CONTRACT")
        else:
            raise RuntimeError("STOCK_BATCH_REFUSAL_CONTRACT")
    refuse("STOCK_BATCH_BYTES_MISSING_OR_MISMATCH","0"*64)
    with zipfile.ZipFile(fixture,"w") as z:
        z.writestr("../escape.zip",payload)
    refuse("STOCK_BATCH_UNSAFE_PATH",sha_file(fixture))
    with zipfile.ZipFile(fixture,"w") as z:
        z.writestr("a/Mod.zip",payload)
        z.writestr("b/mod.ZIP",payload)
    refuse("STOCK_BATCH_FILENAME_COLLISION",sha_file(fixture))
    fixture.unlink()
    shutil.rmtree(stage)

def archive_intake(inputs,baseline_hashes,baseline_families,previous,work,recheck=()):
    units,reused,skipped=[],[],[]
    seen=set()
    stats={"archiveInputs":0,"duplicateInputs":0,"baselineSkipped":0,
           "reusedResults":0,"newArchives":0,"unsupportedArchives":0,
           "nonArchiveInputs":0}
    for i,p in enumerate(inputs):
        if p.is_dir():
            units.append(package(p))
            continue
        if not p.is_file() or p.suffix.casefold() not in ARCHIVE_SUFFIXES:
            stats["nonArchiveInputs"]+=1
            continue
        stats["archiveInputs"]+=1
        h=sha_file(p)
        if h in seen:
            stats["duplicateInputs"]+=1
            continue
        seen.add(h)
        family=framework_family(p.name)
        if (h in baseline_hashes or
            is_baseline_family(family,baseline_families) or
            previous.get(h,{}).get("group")=="BASELINE"):
            skipped.append({"archiveSha256":h,"group":"BASELINE","state":"BASELINE"})
            stats["baselineSkipped"]+=1
        elif h in previous and h not in recheck:
            reused.append(previous[h])
            stats["reusedResults"]+=1
        else:
            unit=archive_package(p,work,i,h)
            units.append(unit)
            stats["newArchives"]+=1
            if unit.get("archiveError"):
                stats["unsupportedArchives"]+=1
    return units,reused,skipped,stats

def check_intake_contract(work):
    require(framework_family("RedLogger 31920 1.5.1 2026-11-18T16-51Z OCk3C5s0P.zip")
            ==framework_family("RedLogger-31920-1-5-1-1750000000.zip"),
            "STOCK_FRAMEWORK_NEXUS_FILENAME_CONTRACT")
    require(is_baseline_family(framework_family("Codeware-7780-1-0-1750000000.zip"),
                               {("release","codeware")}) and
            not is_baseline_family(framework_family("Codeware Addon-9876-1-0-1750000000.zip"),
                                   {("release","codeware")}) and
            not is_baseline_family(framework_family("Codeware-9876-1-0-1750000000.zip"),
                                   {("release","codeware"),("nexus","codeware","7780")}),
            "STOCK_FRAMEWORK_IDENTITY_CONTRACT")
    folder=work/"intake-contract"
    folder.mkdir()
    def make(name,body):
        p=folder/name
        with zipfile.ZipFile(p,"w") as z:
            z.writestr("r6/scripts/example.reds",body)
        return p
    base=make("Framework-1234-1-0-1750000000.zip","module Framework")
    old=make("Framework-1234-0-9-1740000000.zip","module OlderFramework")
    mod=make("My Mod [test]-9876-1-0-1750000000.zip","module Mod")
    alias=folder/"renamed copy.zip"
    shutil.copyfile(mod,alias)
    update=make("My Mod [test]-9876-2-0-1750000001.zip","module UpdatedMod")
    invalid=folder/"archive.7z"
    invalid.write_bytes(b"unsupported")
    h=sha_file(mod)
    cached={"archiveSha256":h,"scope":"package","group":"YES_SOURCE","state":"STOCK_RED_SOURCE_COMPATIBLE",
            "redscript":{},"cet":{},"cetRtti":{},"legacy231":{}}
    units,reused,skipped,stats=archive_intake(
        [base,old,mod,alias,update,invalid],{sha_file(base)},{framework_family(base.name)},
        {h:cached},work/"intake-fixture")
    require(stats=={"archiveInputs":6,"duplicateInputs":1,"baselineSkipped":2,
                    "reusedResults":1,"newArchives":2,"unsupportedArchives":1,"nonArchiveInputs":0}
            and reused==[cached] and len(skipped)==2 and len(units)==2
            and units[0]["archiveSha256"]==sha_file(update)
            and units[1]["archiveError"]=="ZIP_UNREADABLE_OR_UNSUPPORTED",
            "STOCK_ARCHIVE_INTAKE_CONTRACT")
    ledger=folder/"results.json"
    ledger.write_text(json.dumps({"schema":ARCHIVE_RESULTS_SCHEMA,"context":"same","results":[cached]}),encoding="utf-8")
    require(load_archive_cache(ledger,"same")=={h:cached} and not load_archive_cache(ledger,"different"),
            "STOCK_ARCHIVE_CACHE_CONTEXT_CONTRACT")
    shutil.rmtree(folder)
    shutil.rmtree(work/"intake-fixture")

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

def migration_group(unit,state,red,legacy,lua,cet_rtti):
    group=result_group(unit,state,red,legacy)
    if group=="UNRESOLVED" and cet_rtti["state"]=="RTTI_MIGRATION_REVIEW":
        return "CET_RTTI_MIGRATION_REVIEW"
    if (state=="CET_GAME_API_UNKNOWN" and lua["state"]=="SYNTAX_OK_API_UNKNOWN" and
            cet_rtti["state"]=="RTTI_CHECKED_LITERALS_COMPATIBLE"):
        # A readable, syntax-valid source pass means no detected game-version
        # break. Missing-both and dynamic references remain informational.
        return "YES_SOURCE"
    return group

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

def check_sevenzip_contract(work):
    # Real 7z input with script, native payload, and literal wildcard characters
    # (Windows cannot create wildcard names; brackets exercise exact matching).
    source=work/"sevenzip-contract-source"
    script=source/"r6/scripts/Example [test]/Test.reds"
    script.parent.mkdir(parents=True)
    script.write_text("module Example",encoding="ascii")
    native=source/"red4ext/plugins/Example/Example.dll"
    native.parent.mkdir(parents=True)
    native.write_bytes(b"never extract")
    fixture=work/"sevenzip-contract.7z"
    reader=SevenZipReader(fixture)
    subprocess.run([reader.exe,"a","-t7z",str(fixture),"r6","red4ext"],cwd=source,
                   stdin=subprocess.DEVNULL,stdout=subprocess.DEVNULL,stderr=subprocess.DEVNULL,
                   check=True,timeout=60)
    unit=archive_package(fixture,work,"sevenzip-contract")
    require(len(unit["red"])==unit["nativeCount"]==1 and
            unit["red"][0].read_bytes()==b"module Example" and
            not files(unit["root"],".dll"),"SEVENZIP_REAL_INTAKE_CONTRACT")
    # Minimal real RAR4 stored member: no external RAR writer or binary fixture.
    import struct, zlib
    def header(kind,flags,body):
        raw=struct.pack("<BHH",kind,flags,7+len(body))+body
        return struct.pack("<H",zlib.crc32(raw)&0xffff)+raw
    name=b"r6/scripts/Example/Test.reds"
    payload=b"module Example"
    rar=work/"rar-contract.rar"
    rar.write_bytes(bytes.fromhex("526172211a0700")+header(0x73,0,bytes(6))+
        header(0x74,0x8000,struct.pack("<IIBIIBBHI",len(payload),len(payload),2,
            zlib.crc32(payload),0,20,0x30,len(name),0x20)+name)+payload+
        header(0x7b,0,b""))
    rar_unit=archive_package(rar,work,"rar-contract")
    if len(rar_unit["red"])!=1 or rar_unit["red"][0].read_bytes()!=payload:
        # The archive contains only our synthetic fixture, no private names.
        print("RAR fixture error:",rar_unit.get("archiveError"),flush=True)
        for args in (["l","-slt","-sccUTF-8","--",str(rar)],
                     ["x","-so","-spd","-sccUTF-8","--",str(rar),name.decode()]):
            diagnostic=subprocess.run([reader.exe,*args],stdin=subprocess.DEVNULL,
                                      capture_output=True,timeout=30)
            print("RAR diagnostic:",diagnostic.returncode,
                  diagnostic.stdout.decode("utf-8",errors="replace"),
                  diagnostic.stderr.decode("utf-8",errors="replace"),flush=True)
        raise RuntimeError("RAR_REAL_INTAKE_CONTRACT")
    # Real RAR5 stored member, constructed with valid header/data CRCs
    # and independently read back with rarfile before committing.
    rar5=work/"rar5-contract.rar"
    rar5.write_bytes(bytes.fromhex(
        "526172211a070100c51a3332030100003121a38b2902020e040e20261f5a7f00001c"
        "72362f736372697074732f4578616d706c652f546573742e726564736d6f64756c65"
        "204578616d706c6519b23a3503050000"))
    rar5_unit=archive_package(rar5,work,"rar5-contract")
    require(len(rar5_unit["red"])==1 and rar5_unit["red"][0].read_bytes()==payload,
            "RAR5_REAL_INTAKE_CONTRACT")
    # RAR5 emits negative alternate stream and empty link properties.
    ordinary=SevenZipEntry({"Path":"r6/scripts/test.reds","Size":"3",
                           "Alternate Stream":"-","Encrypted":"-","Attributes":"A",
                           "Symbolic Link":"","Hard Link":"","Copy Link":""})
    require(ordinary.file_size==3 and not ordinary.is_dir(),"RAR5_FALSE_ALT_STREAM_CONTRACT")
    # Reject actual links/streams/encryption and unknown flag values.
    for extra in ({"Symbolic Link":"target"},{"Hard Link":"target"},{"Copy Link":"target"},
                  {"Alternate Stream":"+"},{"Alternate Stream":"unknown"},
                  {"Encrypted":"+"},{"Attributes":"A L"},{"Attributes":"A lrwxrwxrwx"}):
        # Windows link flag occurs in the first attribute token; POSIX link
        # mode is independently recognized. Test the actual supported syntax.
        if extra.get("Attributes")=="A L":
            extra={"Attributes":"AL"}
        try:
            SevenZipEntry({"Path":"bad","Size":"0",**extra})
        except RuntimeError as exc:
            require(str(exc)=="ZIP_LINK_OR_ENCRYPTED","SEVENZIP_LINK_CONTRACT")
        else:
            raise RuntimeError("SEVENZIP_LINK_CONTRACT")
    asset=work/"asset-contract.zip"
    with zipfile.ZipFile(asset,"w") as z:
        z.writestr("archive/pc/mod/Test.archive",b"asset")
    asset_unit=archive_package(asset,work,"asset-contract")
    require(asset_unit["payloadProfile"]=={"fileKinds":{"GAME_ARCHIVE":1},"gameRootPrefixes":1},
            "STOCK_PAYLOAD_PROFILE_CONTRACT")
    with zipfile.ZipFile(asset,"w") as z:
        z.writestr("archive/pc/mod/Test.archive",b"asset")
        z.writestr("archive/pc/mod/Test.archive.xl","metadata")
        z.writestr("r6/tweaks/Test.yaml","data")
    mixed=archive_package(asset,work,"data-contract")
    require(mixed["payloadProfile"]["fileKinds"]=={"ARCHIVEXL_DATA":1,"GAME_ARCHIVE":1,"TWEAKXL_DATA":1}
            and not mixed["assetOnly"],"STOCK_DATA_PAYLOAD_PROFILE_CONTRACT")
    require(asset_unit["assetOnly"] and result_state(asset_unit,{"state":"NOT_PRESENT"},
            {"state":"NOT_PRESENT","files":0})=="ASSET_ONLY_UNCHECKED","ASSET_ONLY_CONTRACT")
    require(migration_group(asset_unit,"ASSET_ONLY_UNCHECKED",{}, {},{},{"state":"NOT_CHECKED"})
            =="UNRESOLVED","ASSET_ONLY_NOT_COMPATIBILITY_CONTRACT")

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

def dependency_inputs(private,work,parser,baseline,compile_case,framework_families=None):
    root=private/"CP25-mod-check/dependencies"
    units=[package(p) for p in sorted(root.iterdir()) if p.is_dir()] if root.is_dir() else []
    bundled,bundle_hash=framework_bundle_inputs(private,work)
    units+=bundled
    if framework_families is not None:
        framework_families.update(f for u in bundled if (f:=framework_family(u["name"])) is not None)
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
    return "ASSET_ONLY_UNCHECKED" if unit.get("assetOnly") else "NO_SUPPORTED_SOURCE"

def run(private,work,parser,baseline,compile_case,provider_evidence,core_evidence,compile_legacy,legacy_baseline,base_provider_root=None):
    check_archive_contract(work)
    check_sevenzip_contract(work)
    check_intake_contract(work)
    check_stock_batch_contract(work)
    check_supersession_contract()
    require(result_group({}, "STOCK_RED_SOURCE_COMPATIBLE",{}, {})=="YES_SOURCE" and
            result_group({}, "STOCK_SCC_REJECTED",{}, {"state":"COMPILED"})=="MIGRATION_INCOMPATIBILITY_CANDIDATE" and
            result_group({}, "STOCK_SCC_REJECTED_DEPENDENCY_OR_API",{"nativeDiagnosticCodeCounts":{"UNRESOLVED_IMPORT":1}},{"state":"COMPILER_REJECTED"})=="DEPENDENCY_OR_CHANGED_IMPORT" and
            result_group({}, "STOCK_SCC_REJECTED_DEPENDENCY_OR_API",{"nativeDiagnosticCodeCounts":{"UNRESOLVED_TYPE":1}},{"state":"COMPILER_REJECTED"})=="UNRESOLVED" and
            result_group({}, "CET_GAME_API_UNKNOWN",{}, {})=="UNRESOLVED",
            "STOCK_CLASSIFICATION_CONTRACT")
    # Real migration verdict policy preserves hard checks and scoped refusals.
    pass_rtti={"state":"RTTI_CHECKED_LITERALS_COMPATIBLE"}
    review_rtti={"state":"RTTI_MIGRATION_REVIEW"}
    ok_lua={"state":"SYNTAX_OK_API_UNKNOWN"}
    require(migration_group({}, "CET_GAME_API_UNKNOWN",{}, {},ok_lua,pass_rtti)=="YES_SOURCE" and
            migration_group({}, "CET_GAME_API_UNKNOWN",{}, {},ok_lua,review_rtti)=="CET_RTTI_MIGRATION_REVIEW" and
            migration_group({}, "CET_GAME_API_UNKNOWN",{}, {},ok_lua,{"state":"RTTI_UNRESOLVED"})=="UNRESOLVED" and
            migration_group({}, "CET_GAME_API_UNKNOWN",{}, {},{"state":"BYTECODE_UNCHECKED"},pass_rtti)=="UNRESOLVED" and
            migration_group({}, "NATIVE_COMPATIBILITY_UNKNOWN",{}, {},ok_lua,pass_rtti)=="UNRESOLVED" and
            migration_group({}, "ARCHIVE_UNSUPPORTED",{}, {},ok_lua,pass_rtti)=="UNRESOLVED" and
            migration_group({}, "STOCK_CHECK_BLOCKED",{}, {},ok_lua,pass_rtti)=="UNRESOLVED" and
            migration_group({}, "STOCK_LUA_SYNTAX_REJECTED",{}, {},{"state":"SYNTAX_REJECTED"},pass_rtti)=="NO_SOURCE" and
            migration_group({}, "STOCK_SCC_REJECTED",{}, {"state":"COMPILED"},ok_lua,pass_rtti)=="MIGRATION_INCOMPATIBILITY_CANDIDATE" and
            migration_group({}, "STOCK_SCC_REJECTED_DEPENDENCY_OR_API",{"nativeDiagnosticCodeCounts":{"UNRESOLVED_IMPORT":1}},{"state":"COMPILER_REJECTED"},ok_lua,pass_rtti)=="DEPENDENCY_OR_CHANGED_IMPORT",
            "STOCK_MIGRATION_DELTA_ONLY_CONTRACT")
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
    framework_families={f for p in provider_evidence+core_evidence
                        if (f:=framework_family(p.get("archiveName",""))) is not None}
    deps,extra,baseline,dependency_summary=dependency_inputs(private,work,parser,baseline,compile_case,framework_families)
    extra_decl = Declarations.from_files(files(extra/RED,".reds") + files(extra/EXT,".reds")) if rtti and extra else Declarations()
    incoming=private/"CP25-mod-check/mods"
    inputs=sorted(incoming.iterdir()) if incoming.is_dir() else []
    batch_file=os.getenv("GCO_STOCK_BATCH_FILE")
    batch_hash=os.getenv("GCO_STOCK_BATCH_SHA256")
    batch_manifest=os.getenv("GCO_STOCK_BATCH_MANIFEST")
    require(bool(batch_file)==bool(batch_hash) and not (batch_file and batch_manifest),"STOCK_BATCH_INPUT_PAIR_REQUIRED")
    baseline_hashes={h for p in provider_evidence+core_evidence+deps
                     for h in (p.get("assetSha256"),p.get("archiveSha256")) if h}
    context=archive_context(provider_evidence,core_evidence,deps,baseline,legacy_baseline,rtti_evidence)
    cache_path=Path(os.environ["GCO_STOCK_RESULT_CACHE"]) if os.getenv("GCO_STOCK_RESULT_CACHE") else None
    cache_allowed=baseline["state"]=="COMPILED" and legacy_baseline["state"]=="COMPILED"
    previous=load_archive_cache(cache_path,context) if cache_allowed else {}
    supersession_path=private/"mods_to_check_2.5_compatibility/CP25-active-supersession.json"
    replacements=[]
    if supersession_path.is_file():
        supersession=json.loads(supersession_path.read_text(encoding="utf-8"))
        require(supersession.get("schema")=="gco.cp25.supersession.v1",
                "STOCK_SUPERSESSION_SCHEMA")
        replacements=supersession["replacements"]
        require(cache_allowed,"STOCK_SUPERSESSION_PROVIDER_BASELINE")
    recovery=os.getenv("GCO_STOCK_RECOVERY")=="1"
    targets=set()
    if recovery:
        # Exact Batch 10 ledger: only link metadata refusals are affected.
        require(bool(batch_manifest) and cache_path is not None and
                cache_path.is_file() and
                sha_file(cache_path)=="b7fe719dabb17408b176d23d3647be403c7643fef6166428dae1d5e98533d5a4" and
                len(previous)==566 and
                sum(r.get("archiveErrorDetail")=="SYMBOLIC_LINK_FIELD+HARD_LINK_FIELD+COPY_LINK_FIELD"
                    for r in previous.values())==39,
                "STOCK_RECOVERY_LEDGER_MISSING_OR_WRONG")
        targets={h for h,r in previous.items()
                 if r.get("archiveErrorDetail")=="SYMBOLIC_LINK_FIELD+HARD_LINK_FIELD+COPY_LINK_FIELD"}
    if batch_file:
        inputs=stage_stock_batch(Path(batch_file),batch_hash,work)
    batch_hashes=[]
    if batch_manifest:
        manifest=json.loads(batch_manifest)
        require(isinstance(manifest,list) and 1<=len(manifest)<=32,"STOCK_BATCH_MANIFEST_INVALID")
        inputs=[]
        encountered=set()
        def retain(h):
            encountered.add(h)
            return not recovery or h in targets or h not in previous
        for i,item in enumerate(manifest):
            batch_hashes.append(item["sha256"])
            inputs.extend(stage_stock_batch(Path(item["path"]),item["sha256"],
                                            work/("transport-"+str(i)),retain))
        if recovery:
            require(set(previous)<=encountered and targets<=encountered,"STOCK_RECOVERY_ARCHIVE_COVERAGE")
    units,reused,skipped,intake=archive_intake(inputs,baseline_hashes,framework_families,previous,work,targets)
    # A batch made entirely of known frameworks or repeated mods is a valid
    # empty new scan. Do not silently fall back to the historical corpus.
    if not inputs and not (batch_file or batch_manifest):
        units=list(groups(private,"historical"))+list(groups(private/"1_batch_of_mods_for_2.5","supplied-25"))
    require(bool(units or reused or skipped),"STOCK_INPUT_EMPTY")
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
        cet_rtti=rtti.scan(unit["lua"],(base_decl,extra_decl,own_decl),unit["red"]+unit["external"]) if rtti and unit["lua"] and lua["state"]!="SYNTAX_REJECTED" else {"state":"NOT_CHECKED"}
        group=migration_group(unit,state,red,legacy,lua,cet_rtti)
        return {"id":ident,"input":unit["batch"],"scope":unit["kind"],
                "group":group,"cetRtti":cet_rtti,
                "legacy231":legacy,
                "archiveError":unit.get("archiveError"),
                "archiveErrorDetail":unit.get("archiveErrorDetail"),
                "payloadProfile":unit.get("payloadProfile"),
                "archiveSha256":unit.get("archiveSha256"),
                "unvalidatedPayloadFiles":unit.get("unvalidatedPayloadFiles"),
                "assetOnly":unit.get("assetOnly",False),
                "redscript":red,"cet":lua,"nativeFiles":unit.get("nativeCount",len(unit["native"])),
                "unrecognizedScriptFiles":len(unit["outside"]),"state":state,
                "candidateRules":red_rules+lua_rules,
                # Owner-scoped candidates, NOT a global enable of a multi-owner rule.
                "sourceCompatibleRules":red_rules if state=="STOCK_RED_SOURCE_COMPATIBLE" else [],
                "wholeModRuntimeVerified":False}
    with ThreadPoolExecutor(max_workers=2) as pool:
        rows=list(pool.map(check,enumerate(units)))+reused
    # Retain all checked identities in the cache; publish only active identities.
    require(baseline["state"]!="PROOF_FAILED" and legacy_baseline["state"]!="PROOF_FAILED" and not any(
        r["redscript"]["state"]=="PROOF_FAILED" or r["legacy231"]["state"]=="PROOF_FAILED" for r in rows),"STOCK_SCC_INFRASTRUCTURE_FAILED")
    cumulative=dict(previous)
    for row in rows+skipped:
        if row.get("archiveSha256"):
            cumulative[row["archiveSha256"]]=row
    active,historical=split_superseded(cumulative,replacements)
    rows=[r for r in rows if r.get("archiveSha256") not in historical]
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
             "scope":"STOCK_SOURCE_ONLY","migrationPolicy":"GAME_VERSION_DELTA_ONLY_V2_ENUM_CONTEXT","providerBaseline":baseline,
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
             "supersession":{"activeArchiveCount":len(active),"historicalArchiveCount":len(historical),"replacementPairs":len(replacements)},
             "archiveIntake":intake,"transportSha256":batch_hash,"transportSha256s":batch_hashes,"unprocessedArchiveInputs":intake["nonArchiveInputs"]}
    (work/"stock-compatibility.json").write_text(json.dumps(summary,indent=2),encoding="utf-8")
    print(json.dumps({"stockCompatibility":summary["counts"],"sourceUnits":len(rows),
        "providerBaseline":baseline["state"],"additionalFrameworkBaseline":dependency_summary,
        "groups":dict(sorted(grouped.items())),
        "cetRttiInputs":rtti_evidence,"cetRttiGroups":dict(sorted(cet_rtti_counts.items())),
        "cetRttiTotals":rtti_totals,
        "knownRuleIds":len(rules),"archiveIntake":intake,
        "supersession":summary["supersession"],
        "generationPerformed":False}),flush=True)
    # Private filenames never enter the public compatibility artifacts.
    ledger={"schema":ARCHIVE_RESULTS_SCHEMA,"context":context,
            "results":[active[h] for h in sorted(active)]}
    (work/"archive-results.json").write_text(json.dumps(ledger,indent=2),encoding="utf-8")
    history={"schema":"gco.cp25.superseded-archive-results.v1","context":context,
             "results":[historical[h] for h in sorted(historical)]}
    (work/"superseded-archive-results.json").write_text(json.dumps(history,indent=2),encoding="utf-8")
    if cache_path is not None and cache_allowed and cumulative:
        cache_path.parent.mkdir(parents=True,exist_ok=True)
        cache_ledger={"schema":ARCHIVE_RESULTS_SCHEMA,"context":context,
                      "results":[cumulative[h] for h in sorted(cumulative)]}
        cache_path.write_text(json.dumps(cache_ledger,indent=2),encoding="utf-8")
    elif cache_path is not None:
        cache_path.unlink(missing_ok=True)

