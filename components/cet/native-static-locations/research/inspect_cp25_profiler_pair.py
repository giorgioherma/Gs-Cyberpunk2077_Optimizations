"""Derive CP2.5 profiler dispatch candidates from the freshly linked PE/PDB.
The raw PDB stays on the build runner; only derived evidence is published.
"""
import argparse
import json
import os
from pathlib import Path
import shutil
import uuid
from inspect_cet_dispatch import PE, PDB, TARGETS, check_pair, require, sha, class_layouts
from inspect_cp25_dispatch import EXTRA, debug_procedures, merge_procedures, compiled_code_evidence, stage


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--image", type=Path, required=True)
    parser.add_argument("--pdb", type=Path, required=True)
    parser.add_argument("--output", type=Path, required=True)
    parser.add_argument("--pdbutil")
    args = parser.parse_args()
    require(args.image.is_file() and args.pdb.is_file(), "Fresh profiler PE/PDB pair missing")
    pe, pdb = PE(args.image.read_bytes()), PDB(args.pdb.read_bytes())
    check_pair(pe, pdb)
    wrong = object.__new__(PDB)
    wrong.identity = (pdb.identity[0], pdb.identity[1] + 1)
    try:
        check_pair(pe, wrong)
    except ValueError:
        pass
    else:
        raise AssertionError("Mismatched profiler PDB admitted")

    targets = {**TARGETS, **EXTRA}
    matches = {key: [] for key in targets}
    for name, section, offset in pdb.public_records(pe):
        for key, prefix in targets.items():
            if name.startswith(prefix):
                item = pe.function(section, offset)
                item["symbol"] = name
                if item not in matches[key]:
                    matches[key].append(item)
    pdbutil = args.pdbutil or shutil.which("llvm-pdbutil")
    report = {
        "sourceCommit": os.environ.get("GITHUB_SHA"), "producerRun": os.environ.get("GITHUB_RUN_ID"),
        "imageSha256": sha(pe.data), "pdbSha256": sha(pdb.data),
        "codeviewGuid": str(uuid.UUID(bytes_le=pe.identity[0])),
        "codeviewAge": pe.identity[1], "imageSize": pe.image_size,
        "negativeIdentityTest": "PASS", "nativeAdmission": "NOT_AUTHORIZED", "stages": {},
    }
    private, inline = debug_procedures(pe, pdb, args.pdb, pdbutil, targets)
    merge_procedures(matches, private)
    report["symbols"], report["inlineSites"] = matches, inline
    report["missingOrAmbiguous"] = [k for k, v in matches.items() if len(v) != 1 and not (not v and inline[k])]
    layouts = None
    if pdbutil:
        layouts = stage(report, "compiledCallbackMembership", lambda: class_layouts(pdb, args.pdb, pdbutil))
    else:
        report["stages"]["compiledCallbackMembership"] = {"status": "NOT_PROVEN", "reason": "llvm-pdbutil unavailable"}
    code = compiled_code_evidence(pe, pdb, matches, inline, layouts)
    report["stages"]["compiledCodeCandidates"] = {"status": "EVIDENCE", "result": code}
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text(json.dumps(report, indent=2), encoding="utf-8")
    print(json.dumps({k: report[k] for k in ("sourceCommit", "producerRun", "imageSha256",
        "pdbSha256", "codeviewGuid", "codeviewAge", "imageSize", "missingOrAmbiguous",
        "nativeAdmission")}), flush=True)
    require(any(x["status"] == "DECODED_CANDIDATE" for x in code["ExecuteChain"]),
            "Matching profiler pair did not yield an actual ExecuteChain extent")


if __name__ == "__main__":
    main()
