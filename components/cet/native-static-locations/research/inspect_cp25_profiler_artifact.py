"""Consume the exact completed CP2.5 profiler build and its same-build evidence.
No raw PDB, no rebuild, no live attachment or assumed official offsets.
"""
import argparse
import json
from pathlib import Path, PurePosixPath
import struct
import subprocess
import uuid
import zipfile
from inspect_cet_dispatch import PE, require, sha
from inspect_cp25_dispatch import extent_evidence, compiled_cold_frame_evidence, stage, clear_inline_candidates, aggregate_dispatch_candidates, require_aggregate_lock_contract

REPO = "giorgioherma/Gs-Cyberpunk2077_Optimizations"
RUN = 47218499873
SOURCE = "44efaeb52800fee229ac4755b5f8c3a3adcf3602"
DLL = "474ece2ad74d525f8947d8216a581c2dff865bc845a8783355f857ff9edac318"
PDB = "2ff8ade814d5c248837fc9b4934c972ad50317a98e1439c629a27739801852d3"
PAYLOAD = (15782580966, "8904220a1bcfad5c45fb07c2a81123df1db42269a66ddbcacfc0f67da7b5378c",
           "GCET-CP25-GCO-native-")
EVIDENCE = (15782805564, "c0c8860ef59e154f51d0bfc3ee80b3448656a4406dff881fe70a6848e65a0352",
            "CP25-profiler-dispatch-evidence-")


def gh(path):
    return json.loads(subprocess.check_output(["gh", "api", path]))


def archive(work, spec):
    aid, digest, prefix = spec
    api = f"repos/{REPO}/actions/artifacts/{aid}"
    meta = gh(api)
    require(meta["id"] == aid and not meta["expired"] and meta["name"] == prefix+SOURCE
            and meta["digest"] == "sha256:"+digest and meta["workflow_run"]["id"] == RUN
            and meta["workflow_run"]["head_sha"] == SOURCE, "Profiler artifact provenance mismatch")
    path = work / f"{aid}.zip"
    with path.open("wb") as stream:
        subprocess.run(["gh", "api", api+"/zip"], stdout=stream, check=True)
    require(sha(path.read_bytes()) == digest, "Profiler artifact archive digest mismatch")
    return zipfile.ZipFile(path)


def member(z, filename):
    names = [x for x in z.namelist() if PurePosixPath(x.replace("\\", "/")).name == filename]
    require(len(names) == 1, "Missing or ambiguous archive member: "+filename)
    return z.read(names[0])


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--work", type=Path, required=True)
    args = parser.parse_args()
    args.work.mkdir(parents=True, exist_ok=False)
    run = gh(f"repos/{REPO}/actions/runs/{RUN}")
    require(run["head_sha"] == SOURCE and run["status"] == "completed" and run["conclusion"] == "success",
            "Profiler producer run mismatch")
    with archive(args.work, PAYLOAD) as z:
        image = member(z, "cyber_engine_tweaks.PROFILER.dll")
        provenance = json.loads(member(z, "provenance.json").decode("utf-8-sig"))
    with archive(args.work, EVIDENCE) as z:
        report = json.loads(member(z, "cp25-profiler-dispatch.json"))
    require(sha(image) == DLL and provenance["dllSha256"] == DLL and provenance["sourceCommit"] == SOURCE
            and provenance["targetGame"] == "2.5" and provenance["targetCET"] == "1.38.1",
            "Profiler binary/manifest identity mismatch")
    pe = PE(image)
    require(report["sourceCommit"] == SOURCE and str(report["producerRun"]) == str(RUN)
            and report["imageSha256"] == DLL and report["pdbSha256"] == PDB
            and report["codeviewGuid"] == str(uuid.UUID(bytes_le=pe.identity[0]))
            and report["codeviewAge"] == pe.identity[1] and report["imageSize"] == pe.image_size
            and report["negativeIdentityTest"] == "PASS" and not report["missingOrAmbiguous"],
            "Profiler paired-symbol evidence identity mismatch")
    records = set(struct.iter_unpack("<III", pe.read_rva(*pe.exception_directory)))
    result = {"producerRun": RUN, "sourceCommit": SOURCE, "dllSha256": DLL, "pdbSha256": PDB,
              "nativeAdmission": "NOT_AUTHORIZED", "layouts": report["stages"].get("compiledCallbackMembership"),
              "candidates": {}}
    code = report["stages"]["compiledCodeCandidates"]["result"]
    checked = 0
    for key in ("HookRunPureScriptFunction", "HandleOverridenFunction", "ExecuteChain", "Clear"):
        result["candidates"][key] = []
        for obj in code[key]:
            if obj["status"] != "DECODED_CANDIDATE":
                continue
            ins = obj["instructions"]
            for x in ins:
                at, raw = int(x["rva"],16), bytes.fromhex(x["bytes"])
                require(pe.read_rva(at,len(raw)) == raw, "Profiler evidence instruction differs from actual PE")
                checked += 1
            start,end = map(lambda x:int(x,16), obj["extent"])
            record = (start,end,int(obj["unwind"],16))
            require(record in records, "Profiler evidence runtime extent differs from actual PE")
            item = {"extent": obj["extent"], "unwind": extent_evidence(pe, record, records),
                    "entry": obj["entry"], "symbol": obj["symbol"]}
            if key == "ExecuteChain":
                item["loops"] = obj.get("loops", [])
                item["chainSlotCandidates"] = [x for x in ins if "[rbp - 0x68]" in x["instruction"] or
                                                "[rsp + 0x58]" in x["instruction"] or
                                                "[rsp + 0x68]" in x["instruction"]]
            if key in ("HookRunPureScriptFunction", "HandleOverridenFunction"):
                item["fieldTests"] = [ins[max(0,i-4):i+8] for i,x in enumerate(ins)
                    if "cmp byte ptr" in x["instruction"] and any(y in x["instruction"] for y in (" + 0x70]", " + 0x78]"))]
                item["executeCalls"] = [x for x in obj["calls"] if any("ExecuteChain" in y for y in x.get("symbols",[]))]
            if key == "Clear":
                item["exclusiveAcquires"] = [ins[max(0,i-12):i+8] for i,x in enumerate(ins)
                    if x.get("import")=="KERNEL32.dll!AcquireSRWLockExclusive"]
            result["candidates"][key].append(item)
        require(result["candidates"][key], "No decoded profiler candidate: "+key)
    result["stages"]={}
    if len(code["ExecuteChain"])==1:
        stage(result,"compiledColdInvocation",lambda:compiled_cold_frame_evidence(pe,code["ExecuteChain"][0],True))
    # Matched profiler PDB callback member evidence must actually exist.
    # The independent exact PE lock-reference candidate is 0x764548,
    # derived from both compiled acquisition sequences; do not infer root.
    layouts=result["layouts"]
    if layouts and layouts.get("status")=="EVIDENCE":
        stage(result,"aggregateDispatchCandidates",lambda:aggregate_dispatch_candidates(
            pe,code,layouts["result"],{"singleton_slot":"0x764548"},True))
        stage(result,"inlineClearCandidates",lambda:clear_inline_candidates(
            pe,None,report["inlineSites"],layouts["result"],{"singleton_slot":"0x764548"}))
    else:
        result["stages"]["inlineClearCandidates"]={"status":"NOT_PROVEN","reason":"matched profiler PDB member layout absent"}
    # Reuse matched linked public symbol references for possible root
    # identity. A missing CET::Get call is not a guessed singleton address.
    root_calls=[]
    for items in code.values():
        for obj in items:
            for call in obj.get("calls",[]):
                if any(n.startswith("?Get@CET@@") for n in call.get("symbols",[])):
                    root_calls.append(call)
    result["rootGetterCalls"]=root_calls
    print("PROFILER ROOT GETTER CALLS",json.dumps(root_calls),flush=True)
    result["verifiedInstructions"] = checked
    (args.work/"profiler-candidate-evidence.json").write_text(json.dumps(result, indent=2), encoding="utf-8")
    print("PROFILER LAYOUT STATUS", json.dumps({k:v for k,v in (result["layouts"] or {}).items() if k!="result"}),flush=True)
    for key, value in result["stages"].items():
        print("PROFILER PROOF",key,json.dumps(value),flush=True)
    print("PROFILER MATCHED INSTRUCTIONS",checked,"nativeAdmission",result["nativeAdmission"],flush=True)
    for key, items in result["candidates"].items():
        for item in items:
            print("PROFILER CANDIDATE",key,json.dumps(item),flush=True)
    require_aggregate_lock_contract(result)


if __name__ == "__main__":
    main()
