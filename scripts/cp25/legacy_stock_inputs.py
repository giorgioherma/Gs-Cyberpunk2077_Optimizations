"""Shared exact CP2.31 fixture and historical script-provider staging."""
from pathlib import PurePosixPath
import hashlib
import zipfile

def require(ok,reason):
    if not ok:
        raise RuntimeError(reason)

def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()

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


def prepare_legacy_inputs(private,work):
    legacy = private / "Compiler"
    compiler31 = extract_named(legacy / "ssc.zip", "scc_lib.dll", work / "compiler31/scc_lib.dll")
    require(sha(compiler31) == "49eb60a3613c990cd13b6136e827a74f9f64ad68e2f911d8c93e4e3d3f53c100", "LEGACY_SCC_HASH_MISMATCH")
    exe31 = extract_named(legacy / "ssc.zip", "scc.exe", work / "compiler31/scc.exe")
    require(sha(exe31) == "da2c0de580173010c907a05fdd2f3cd2430d6e62bf748339d65060118ae32edd", "LEGACY_SCC_EXE_HASH_MISMATCH")
    cache31 = extract_named(legacy / "finalCLEANbaseline.zip", "final.redscripts", work / "cache31/final.redscripts")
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
    return compiler31,exe31,cache31,provider_root
