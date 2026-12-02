"""Stage exact private CP2.5 fixture and public official SCC; never expose source bytes."""
import hashlib
import io
import json
from pathlib import Path, PurePosixPath
import shutil
import sys
import urllib.request
import zipfile

root, work = map(Path, sys.argv[1:])
def sha(data):
    return hashlib.sha256(data).hexdigest()

def require(condition, reason):
    if not condition:
        raise SystemExit(reason)

fixture = root / "CP25-private-SCC-fixture.zip"
require(fixture.is_file(), "CP25_PRIVATE_FIXTURE_MISSING")
require(sha(fixture.read_bytes()) == "2f809526d5ae716214afb46b4b3cf30f7d5e723800539f38b3b87d7c3fcbe34c", "CP25_FIXTURE_ARCHIVE_HASH_MISMATCH")
require(not work.exists(), "CP25_SCC_WORKSPACE_ALREADY_EXISTS")
cache_name = "r6/cache/final.redscripts"
script_name = "r6/scripts/arasaka_smart_knife/ask_collision.reds"
expected = {
    cache_name: "b78043064ae90fb80861b0d885d1c8dbcd22070f1db71f20664d19f2d83c4aac",
    script_name: "2469cd6a8b6993f0a949ca9bb8a787222e5c2fd5abde37c09a85ec0f5b892a8c",
}
with zipfile.ZipFile(fixture) as z:
    names = [i.filename for i in z.infolist() if not i.is_dir()]
    require(len(names) == len(expected) and set(names) == set(expected), "CP25_FIXTURE_CONTENT_MISMATCH")
    require(z.testzip() is None, "CP25_FIXTURE_CRC_MISMATCH")
    data = {n: z.read(n) for n in expected}
for name, digest in expected.items():
    require(sha(data[name]) == digest, "CP25_FIXTURE_MEMBER_HASH_MISMATCH")
with urllib.request.urlopen("https://github.com/jac3km4/redscript/releases/download/v0.5.32/redscript-v0.5.32-windows.zip", timeout=60) as response:
    compiler = response.read()
require(sha(compiler) == "882c57a80b07e453bc8a34cd8430f460aceed789581de8743638e19dcfb7936f",
        "CP25_OFFICIAL_SCC_ARCHIVE_MISMATCH")
compiler_hashes = {
    "scc.exe": "f7bf0a5a0986aec61d360ae79a3e957b8e21c0781309193a2a056c7bde0e90bc",
    "scc_lib.dll": "114851d192ec815119bbfa2272da572bf026fea8e5c0a910a4c8ad84b877dc09",
}
binaries = {}
with zipfile.ZipFile(io.BytesIO(compiler)) as z:
    for name, digest in compiler_hashes.items():
        matches = [i for i in z.infolist() if not i.is_dir() and PurePosixPath(i.filename).name.lower() == name]
        require(len(matches) == 1, "CP25_SCC_MEMBER_MISSING_OR_AMBIGUOUS")
        binaries[name] = z.read(matches[0])
        require(sha(binaries[name]) == digest, "CP25_SCC_MEMBER_HASH_MISMATCH")
for name, content in binaries.items():
    target = work / "compiler" / name
    target.parent.mkdir(parents=True, exist_ok=True)
    target.write_bytes(content)
for name, content in data.items():
    target = work / "installed" / name
    target.parent.mkdir(parents=True, exist_ok=True)
    target.write_bytes(content)
root_source = Path(__file__).resolve().parents[2] / "components/redruntime/r6/scripts/G-RedRuntime"
require(root_source.is_dir() and any(root_source.rglob("*.reds")), "CP25_REDRUNTIME_SOURCE_MISSING")
vanilla_cache = work / "framework" / cache_name
vanilla_cache.parent.mkdir(parents=True, exist_ok=True)
vanilla_cache.write_bytes(data[cache_name])
shutil.copytree(root_source, work / "framework/r6/scripts/G-RedRuntime")
(work / "empty-overlay/r6/scripts").mkdir(parents=True)
print(json.dumps({"exactCp25Inputs": True, "stockCacheSha256": expected[cache_name],
                  "compilerLibrarySha256": compiler_hashes["scc_lib.dll"], "actualSccExecuted": False}))
