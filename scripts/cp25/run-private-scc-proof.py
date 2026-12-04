"""Invoke existing GCO SCC proof; keep private source and raw diagnostics off public CI."""
import hashlib
import json
from pathlib import Path
import subprocess
import sys

work, dll = map(Path, sys.argv[1:])
native = work / "compiler/scc_lib.dll"
expected_cache = "b78043064ae90fb80861b0d885d1c8dbcd22070f1db71f20664d19f2d83c4aac"
def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()

def run(args, raw):
    with raw.open("wb") as stream:
        return subprocess.run(["dotnet", str(dll), *map(str, args)], stdout=stream, stderr=subprocess.STDOUT).returncode

# Controlled external provider source: prove the actual official SCC consumes
# the same dependency tree the plan/source seal covers, without private mod text.
provider_game = work / "provider-fixture"
provider_scripts = provider_game / "r6/scripts"
provider_scripts.mkdir(parents=True)
provider_cache = provider_game / "r6/cache/final.redscripts"
provider_cache.parent.mkdir(parents=True)
import shutil
shutil.copyfile(work / "installed/r6/cache/final.redscripts", provider_cache)
provider = provider_game / "red4ext/plugins/FixtureProvider/Scripts/Dependency.reds"
provider.parent.mkdir(parents=True)
provider.write_text("module GcoFixtureDependency\npublic func DependencyValue() -> Int32 { return 7; }\n", encoding="utf-8")
(provider_scripts / "Consumer.reds").write_text(
    "module GcoFixtureConsumer\nimport GcoFixtureDependency.*\n"
    "public func ConsumerValue() -> Int32 { return DependencyValue(); }\n", encoding="utf-8")
results = {}
for scope in ("installed", "framework", "provider-fixture"):
    game = work / scope
    audit = work / (scope + "-audit.json")
    proof = work / (scope + "-proof")
    cache = game / "r6/cache/final.redscripts"
    if sha(cache) != expected_cache:
        raise SystemExit("CP25_STOCK_CACHE_DRIFT_BEFORE_COMPILE")
    status = run(["source-audit", "--game", game, "--out", audit], work / (scope + "-audit.raw"))
    if status or not audit.is_file():
        results[scope] = {"success": False, "category": "SOURCE_AUDIT_FAILED", "exitCode": status}
        continue
    fingerprint = json.loads(audit.read_text(encoding="utf-8-sig"))["sourceStackSha256"]
    status = run(["scc-proof", "--game", game, "--base-overlay", work / "empty-overlay",
                  "--workspace", proof, "--scc-native", native, "--scc-version", "0.5.32",
                  "--expected-source-sha256", fingerprint], work / (scope + "-compile.raw"))
    result = proof / "scc-result.json"
    evidence = json.loads(result.read_text(encoding="utf-8-sig")) if result.is_file() else {}
    unchanged = sha(cache) == expected_cache
    ok = status == 0 and unchanged and evidence.get("success") is True and evidence.get("originalCacheUnchanged") is True and evidence.get("generatedOutputPresent") is True
    results[scope] = {"success": ok, "exitCode": status, "compilerVersion": evidence.get("compilerVersion"),
                      "originalCacheUnchanged": unchanged, "outputBytes": evidence.get("generatedOutputBytes", 0),
                      "errorCodeCounts": evidence.get("errorCodeCounts", {}), "elapsedSeconds": evidence.get("elapsedSeconds")}
# A changed provider must refuse the old fingerprint before SCC copies it.
provider_hash = json.loads((work / "provider-fixture-audit.json").read_text(encoding="utf-8-sig"))["sourceStackSha256"]
old_provider = provider.read_bytes()
provider.write_bytes(old_provider + b"// changed after source admission\n")
drift_workspace = work / "provider-drift-proof"
drift = run(["scc-proof", "--game", provider_game, "--base-overlay", work / "empty-overlay",
             "--workspace", drift_workspace, "--scc-native", native, "--scc-version", "0.5.32",
             "--expected-source-sha256", provider_hash], work / "provider-drift.raw")
drift_refused = drift != 0 and not drift_workspace.exists()
provider.write_bytes(old_provider)
if not drift_refused:
    raise SystemExit("CP25_EXTERNAL_PROVIDER_DRIFT_NOT_REFUSED_BEFORE_COPY")
print(json.dumps({"actualWindowsScc": any(r.get("compilerVersion") == "0.5.32" for r in results.values()), "scopes": results, "externalProviderDriftRefused": drift_refused, "gameplayValidated": False, "fullModStackValidated": False}))
if not all(r["success"] for r in results.values()):
    raise SystemExit("CP25_ACTUAL_SCC_PROOF_FAILED")
