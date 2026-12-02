"""One-time, exact source import; no builds, release, or private input access."""
import hashlib
import json
from pathlib import Path, PurePosixPath
import re
import subprocess
import tempfile

ROOT = Path(__file__).resolve().parents[2]
MANIFEST = ROOT / "integrations/cp25/ComponentSourceImports.json"
LEDGER = ROOT / "integrations/cp25/ImportedSourceLedger.json"

def git(*args, cwd=ROOT):
    return subprocess.check_output(["git", *args], cwd=cwd)

def digest(data):
    return hashlib.sha256(data).hexdigest()

def destination(spec, name):
    if name.startswith(".github/") or name in ("AGENTS.md", "CURRENT-TASK.md", "CI-CP25.txt") or name.startswith(".ci/"):
        return ROOT / "docs/reference/cp25-donors" / spec["component"] / name
    return ROOT / spec["destination"] / name

def main():
    m = json.loads(MANIFEST.read_text())
    if git("branch", "--show-current").decode().strip() != m["targetBranch"]:
        raise SystemExit("Source import is restricted to the GCO CP2.5 development branch")
    if LEDGER.exists() or (ROOT / "components").exists() or (ROOT / "docs/reference/cp25-donors").exists():
        raise SystemExit("Source import is one-time; refuse to overwrite existing component work")
    planned = {}
    records = []
    with tempfile.TemporaryDirectory() as tmp:
        for spec in m["imports"]:
            repo, sha = spec["repository"], spec["commit"]
            if not re.fullmatch(r"giorgioherma/[A-Za-z0-9_.-]+", repo) or not re.fullmatch(r"[a-f0-9]{40}", sha):
                raise ValueError("Invalid immutable donor identity")
            work = Path(tmp) / spec["component"]
            work.mkdir()
            git("init", "--quiet", cwd=work)
            git("fetch", "--quiet", "--depth=1", "https://github.com/" + repo + ".git", sha, cwd=work)
            if git("rev-parse", "FETCH_HEAD", cwd=work).decode().strip() != sha:
                raise RuntimeError("Donor commit mismatch")
            entries = git("ls-tree", "-r", "-z", sha, cwd=work).split(b"\0")
            files = []
            omitted = []
            for entry in entries:
                if not entry:
                    continue
                metadata, path = entry.split(b"\t", 1)
                mode, kind, oid = metadata.decode().split()
                name = path.decode("utf-8")
                if not name.startswith(spec["include"]):
                    continue
                if name in spec["exclude"]:
                    omitted.append(name)
                    continue
                p = PurePosixPath(name)
                if p.is_absolute() or ".." in p.parts or "\\" in name or kind != "blob" or mode not in ("100644", "100755"):
                    raise RuntimeError("Unsupported donor path or mode: " + name)
                if p.suffix.lower() in {".dll", ".exe", ".asi", ".pdb", ".lib", ".zip", ".7z", ".bin"}:
                    raise RuntimeError("Unexpected binary payload: " + name)
                target = destination(spec, name)
                rel = target.relative_to(ROOT).as_posix()
                if target.exists() or rel.casefold() in planned:
                    raise RuntimeError("Source import collision: " + rel)
                data = git("cat-file", "blob", oid, cwd=work)
                if hashlib.sha1(b"blob " + str(len(data)).encode() + b"\0" + data).hexdigest() != oid:
                    raise RuntimeError("Git blob mismatch: " + name)
                planned[rel.casefold()] = (target, data, mode)
                files.append({"path": rel, "gitBlob": oid, "sha256": digest(data), "mode": mode})
            if not files or set(omitted) != set(spec["exclude"]):
                raise RuntimeError("Empty donor or unexpected exclusion inventory")
            records.append({"component": spec["component"], "repository": repo, "commit": sha,
                            "excluded": omitted, "files": files})
    # Write only after every donor has been fetched and verified.
    for target, data, mode in planned.values():
        target.parent.mkdir(parents=True, exist_ok=True)
        target.write_bytes(data)
        target.chmod(0o755 if mode == "100755" else 0o644)
        if digest(target.read_bytes()) != digest(data):
            raise RuntimeError("Written source mismatch")
    LEDGER.write_text(json.dumps({"schema": 1, "imports": records}, indent=2) + "\n", encoding="utf-8")
    print("Verified", len(planned), "donor files; no binary payloads, native rebuilds, or release actions")

if __name__ == "__main__":
    main()
