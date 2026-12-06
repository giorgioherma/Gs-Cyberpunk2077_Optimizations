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
RUN = 47342589062
SOURCE = "03cb4e71c5c2ff0d6683bfd6fbccf13f806a9e2f"
DLL = "ed5a33c84d7747c37b926d669c1cdce7eb30abcb8293c7609e7aa3999a950e7d"
PDB = "a706c1c76d3b9820897224d63a73e71f14192f70804b6330275eb0844fec01ef"
PAYLOAD = (15846272929, "9c9c6eff86484121f5d7ca5f9cdaf9541c593b9a9cbb3f7593fbcd1a187504da",
           "GCET-CP25-GCO-native-")
EVIDENCE = (15846522822, "e782aff66c7059776a257c06eef5ea4822d7c4459a392e7daa76a9c069bc1a81",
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


def compiled_owner(pe, records):
    # Independently matched constructor, allocation, publication and
    # startup witnesses from corrected PE. No neighboring-slot inference.
    witnesses = {
        0x2b660:"b948340000", 0x2b672:"488bc8e806a1fdff",
        0x2b682:"4889057f8e7300", 0x57af:"488bf1",
        0x595e:"488d9e582a0000", 0x5a85:"488d8b88010000",
        0x5a9e:"e8dde91800", 0x5aa4:"66c783d00500000000",
        0x1944bf:"488bf9", 0x19473a:"488d9fb8020000",
        0x1947c5:"4889bbf8000000", 0x1947cf:"4c89ab00010000",
        0x194846:"48891dfbfc5c00", 0x158015:"c685d005000001",
    }
    for at, raw in witnesses.items():
        require(pe.read_rva(at,len(bytes.fromhex(raw))).hex()==raw,
                f"Corrected profiler owner witness changed {at:#x}")
        require(any(a<=at<b for a,b,_ in records),f"Owner witness outside linked extent {at:#x}")
    def rel(at, size, offset):
        return at+size+struct.unpack("<i",pe.read_rva(at+offset,4))[0]
    def field(at, offset):
        return struct.unpack("<I",pe.read_rva(at+offset,4))[0]
    vm=field(0x595e,3)
    scripting=vm+field(0x5a85,3)
    override=scripting+field(0x19473a,3)
    owner={"size":field(0x2b660,1),"scripting":scripting,"override":override,
           "mutex":override+field(0x1947cf,3),"scriptingBackPointer":field(0x1947c5,3),
           "startup":vm+field(0x158015,2),"root_slot":hex(rel(0x2b682,7,3)),
           "singleton_slot":hex(rel(0x194846,7,3))}
    require(owner=={"size":13384,"scripting":11232,"override":11928,"mutex":12184,
                    "scriptingBackPointer":248,"startup":12328,
                    "root_slot":"0x764508","singleton_slot":"0x764548"},
            "Corrected profiler owner layout mismatch")
    return owner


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
    stage(result,"compiledOwner",lambda:compiled_owner(pe,records))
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
    require(result['stages']['compiledOwner']['status']=='EVIDENCE','Corrected profiler owner proof failed')


if __name__ == "__main__":
    main()
