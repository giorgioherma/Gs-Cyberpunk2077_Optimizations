"""Route CP2.5 CI by the actual push diff, never by stale request contents."""
import argparse
import os
import re
from pathlib import Path
import subprocess

CHECKPOINTS = ".ci/checkpoints/"
ROUTES = {
    "cp25-cet-native": ("cet",),
    "cp25-grsp": ("grsp",),
    "cp25-engine-core": ("core",),
    "cp25-engine-sdk": ("sdk",),
    "cp25": ("managed",),
    "cp25-redruntime": ("redruntime",),
    "cp25-scc-fixture": ("scc",),
    "cp25-legacy-corpus": ("legacy",),
    "cp25-mod-compatibility": ("discovery", "providers"),
    "cp25-semantic-release": ("semantic_cet", "semantic_reds"),
    "cp25-profiler-inputs": ("owner",),
}
MODES = {
    "cp25-engine-core": {"core": ("core",), "dispatch": ("dispatch",), "all": ("core", "dispatch")},
    "cp25-mod-compatibility": {"discovery": ("discovery",), "providers": ("providers",), "all": ("discovery", "providers"), "stock": ("providers",), "enum": ("enum_context",), "rtti": ("enum_context",)},
    "cp25-semantic-release": {"review": ("semantic_source_review",), "replacements": ("semantic_replacements",), "cet": ("semantic_cet",), "reds": ("semantic_reds",), "all": ("semantic_cet", "semantic_reds")},
    "cp25-profiler-inputs": {"route-test": (), "owner": ("owner",), "snapshot": ("owner", "snapshot")},
}
ALL = sorted({route for routes in ROUTES.values() for route in routes} |
             {route for modes in MODES.values() for routes in modes.values() for route in routes})

def select(changed, root):
    selected = set()
    for name, defaults in ROUTES.items():
        path = CHECKPOINTS + name + ".txt"
        if path not in changed:
            continue
        file = root / path
        if not file.is_file():
            raise ValueError(f"Checkpoint deleted: {path}")
        lines = file.read_text(encoding="utf-8").splitlines()
        if not lines or not lines[0].strip():
            raise ValueError(f"Empty checkpoint: {path}")
        mode = lines[0].strip()
        if mode in MODES.get(name, {}) and (len(lines) < 2 or not lines[1].strip()):
            raise ValueError(f"Explicit mode requires a unique request ID: {path}")
        selected.update(MODES.get(name, {}).get(mode, defaults))
    return selected

def changed_files(before, after, root):
    if not re.fullmatch(r"[0-9a-f]{40}", before) or not re.fullmatch(r"[0-9a-f]{40}", after) or before == "0" * 40:
        raise ValueError("A valid prior push SHA and head SHA are required")
    # Checkout is shallow. Fetch only the exact prior commit if it is absent.
    if subprocess.run(["git", "cat-file", "-e", before + "^{commit}"], cwd=root,
                      stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL).returncode:
        subprocess.run(["git", "fetch", "--no-tags", "--depth=1", "origin", before], cwd=root, check=True)
    data = subprocess.check_output(["git", "diff", "--name-only", "-z", "--no-renames",
                                    before, after, "--", CHECKPOINTS], cwd=root)
    return set(data.decode("utf-8").split("\0")) - {""}

def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--before", required=True)
    parser.add_argument("--after", required=True)
    args = parser.parse_args()
    root = Path.cwd()
    selected = select(changed_files(args.before, args.after, root), root)
    print("Selected CP2.5 lanes:", ", ".join(sorted(selected)) or "routing verification only")
    with open(os.environ["GITHUB_OUTPUT"], "a", encoding="utf-8") as out:
        for route in ALL:
            print(f"{route}={'true' if route in selected else 'false'}", file=out)

if __name__ == "__main__":
    main()
