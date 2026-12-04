"""Read-only pinned CP2.5 runtime fixture staging. Never execute fixture binaries."""
import hashlib
import io
from pathlib import Path, PurePosixPath
import sys
import urllib.request
import zipfile

archive, game, host = map(Path, sys.argv[1:])

def require(condition, reason):
    if not condition:
        raise SystemExit(reason)

def sha(data):
    return hashlib.sha256(data).hexdigest()

def member_name(info):
    return PurePosixPath(info.filename.replace("\\", "/")).name.casefold()

def get_member(z, name, limit):
    matches = [i for i in z.infolist() if not i.is_dir() and member_name(i) == name]
    require(len(matches) == 1, "CP25_FIXTURE_MISSING_OR_AMBIGUOUS_" + name.upper())
    require(0 < matches[0].file_size <= limit, "CP25_FIXTURE_MEMBER_SIZE_" + name.upper())
    return z.read(matches[0])

def write(relative, data):
    target = game / relative
    target.parent.mkdir(parents=True, exist_ok=True)
    with target.open("xb") as stream:
        stream.write(data)

require(archive.is_file() and archive.stat().st_size == 78560450, "CP25_RUNTIME_ARCHIVE_SIZE_MISMATCH")
require(not game.exists(), "CP25_RUNTIME_WORKSPACE_EXISTS")
raw = archive.read_bytes()
# Pin the exact uploaded Git object; additionally report archive SHA-256.
blob = hashlib.sha1(("blob " + str(len(raw)) + "\0").encode() + raw).hexdigest()
require(blob == "b836bb83deeb36a4a00c2a1145cf6d001737aaca", "CP25_RUNTIME_ARCHIVE_BLOB_MISMATCH")
with zipfile.ZipFile(io.BytesIO(raw)) as z:
    require(len(z.infolist()) <= 256, "CP25_RUNTIME_ARCHIVE_TOO_MANY_MEMBERS")
    exe = get_member(z, "cyberpunk2077.exe", 1024 * 1024 * 1024)
    require(sha(exe) == "d36e74c47592e9c656ae250078cb40b2be63c782af5bfbeff2280d43e653fab4",
            "CP25_EXECUTABLE_HASH_MISMATCH")
    red4 = get_member(z, "red4ext.dll", 64 * 1024 * 1024)
    # The game-shipped JSON has over a million entries. Do not silently
    # skip it under the small-DLL limit or allocate its decompressed bytes.
    maps = [info for info in z.infolist() if not info.is_dir()
            and member_name(info) == "cyberpunk2077_addresses.json"]
    require(len(maps) == 1, "CP25_ADDRESS_MAP_MISSING_OR_AMBIGUOUS count=" + str(len(maps)))
    info = maps[0]
    require(0 < info.file_size <= 512 * 1024 * 1024,
            "CP25_ADDRESS_MAP_SIZE_OUT_OF_BOUNDS size=" + str(info.file_size))
    digest = hashlib.sha256()
    total = 0
    with z.open(info) as stream:
        while chunk := stream.read(1024 * 1024):
            total += len(chunk)
            require(total <= info.file_size, "CP25_ADDRESS_MAP_SIZE_MISMATCH")
            digest.update(chunk)
    require(total == info.file_size, "CP25_ADDRESS_MAP_SIZE_MISMATCH")
    actual = digest.hexdigest()
    require(actual == "eab304f38074145ab5ef53e2aa741576ba00674138761fafff23252005948fd4",
            "CP25_ADDRESS_MAP_HASH_MISMATCH size=" + str(total) + " sha256=" + actual)
    print("PASS exact address map size=" + str(total) + " sha256=" + actual)
# Official redscript release, same exact identities as the existing SCC proof.
with urllib.request.urlopen("https://github.com/jac3km4/redscript/releases/download/v0.5.32/redscript-v0.5.32-windows.zip", timeout=60) as response:
    compiler = response.read(64 * 1024 * 1024 + 1)
require(sha(compiler) == "882c57a80b07e453bc8a34cd8430f460aceed789581de8743638e19dcfb7936f",
        "CP25_OFFICIAL_SCC_ARCHIVE_MISMATCH")
with zipfile.ZipFile(io.BytesIO(compiler)) as z:
    scc = get_member(z, "scc.exe", 16 * 1024 * 1024)
    library = get_member(z, "scc_lib.dll", 16 * 1024 * 1024)
    config = get_member(z, "scripts.ini", 1024 * 1024)
require(sha(scc) == "f7bf0a5a0986aec61d360ae79a3e957b8e21c0781309193a2a056c7bde0e90bc", "CP25_SCC_EXE_MISMATCH")
require(sha(library) == "114851d192ec815119bbfa2272da572bf026fea8e5c0a910a4c8ad84b877dc09", "CP25_SCC_LIBRARY_MISMATCH")
write("bin/x64/Cyberpunk2077.exe", exe)
write("red4ext/RED4ext.dll", red4)
write("engine/tools/scc.exe", scc)
write("engine/tools/scc_lib.dll", library)
write("engine/config/base/scripts.ini", config)
# The private checkout is pinned to the same immutable input commit.
# Use the actual historical host, not a presence-only placeholder. This
# proves owner source transformation/restore, never Lua runtime behavior.
host_init = host / "init.lua"
require(host_init.is_file(), "CP25_REAL_HOST_MISSING")
host_bytes = host_init.read_bytes()
host_blob = hashlib.sha1(("blob " + str(len(host_bytes)) + "\0").encode() + host_bytes).hexdigest()
require(host_blob == "23461f79bf9b52c6705280fe536761282ab66432", "CP25_REAL_HOST_IDENTITY_MISMATCH")
host_files = sorted(p for p in host.rglob("*.lua") if p.is_file())
require(len(host_files) == 18, "CP25_REAL_HOST_SOURCE_INVENTORY_MISMATCH")
for path in host_files:
    require(not path.is_symlink() and 0 < path.stat().st_size <= 1024 * 1024,
            "CP25_REAL_HOST_SOURCE_INVALID")
    write(Path("bin/x64/plugins/cyber_engine_tweaks/mods/0-Engine") / path.relative_to(host), path.read_bytes())
print("PASS pinned historical 0-Engine host source (18 Lua files), no execution")
print("PASS pinned private runtime fixture, exact executable/address map and SCC pair; archive SHA256=" + sha(raw))
print("RED4ext fixture SHA256=" + sha(red4) + "; actual PE version checked by GCO")
