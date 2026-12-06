"""Targeted enum-context review of exact prior stock package identities.

No SCC, generated source, mod execution, cache rebinding, or private source in
public reports. The prior ledger is verified, and only its enum findings are
reclassified using the authoritative scanner and the original source bytes.
"""
import argparse
from collections import Counter
import copy
import hashlib
import json
import os
from pathlib import Path
import re
import tempfile

import cet_rtti_compatibility as rtti
import stock_mod_compatibility as stock


def request(path, mode="enum"):
    lines = path.read_text(encoding="utf-8").splitlines()
    stock.require(len(lines) >= 8 and (len(lines)-6)%2 == 0 and
                  len(lines) <= 70 and mode in ("enum","rtti") and lines[0] == mode and bool(lines[1]),
                  "ENUM_REQUEST_FORMAT")
    ref, run, artifact, ledger_hash = lines[2:6]
    artifact_prefix = "CP25-stock-compatibility-" if mode=="enum" else "CP25-enum-context-"
    stock.require(re.fullmatch(r"[a-f0-9]{40}",ref) and
                  re.fullmatch(r"[0-9]+",run) and
                  re.fullmatch(artifact_prefix+r"[a-f0-9]{40}",artifact) and
                  re.fullmatch(r"[a-f0-9]{64}",ledger_hash), "ENUM_REQUEST_IDENTITY")
    batches = []
    seen = set()
    for i in range(6,len(lines),2):
        p,h = lines[i:i+2]
        stock.require(re.fullmatch(r"mods_to_check_2\.5_compatibility/[A-Za-z0-9_-]+/[A-Za-z0-9_-]+\.zip",p) and
                      re.fullmatch(r"[a-f0-9]{64}",h) and p not in seen,
                      "ENUM_REQUEST_BATCH_IDENTITY")
        seen.add(p)
        batches.append((p,h))
    return ref,run,artifact,ledger_hash,batches


def old_enum_findings(row):
    return {f["referenceId"]:f for f in (row.get("cetRtti") or {}).get("findings",[])
            if f["kind"]=="enum" and f["state"]=="CHANGED_SIGNATURE_OR_OVERLOAD"
            and f.get("deltaReason")=="ENUM_VALUE_CHANGED"}


def review_row(row, fresh):
    old = old_enum_findings(row)
    new = {f["referenceId"]:f for f in fresh["findings"]
           if f["kind"]=="enum" and f["state"] in rtti.ENUM_DELTA_STATES}
    stock.require(bool(old) and set(old)==set(new), "ENUM_EXACT_REFERENCE_SET_MISMATCH")
    stock.require(fresh["unreadableOrBytecodeFiles"]==0 and
                  row["cetRtti"].get("unreadableOrBytecodeFiles")==0,
                  "ENUM_UNREADABLE_CONTEXT")
    out = copy.deepcopy(row)
    ev = out["cetRtti"]
    counts = Counter(ev["counts"])
    bykind = Counter(ev["byKind"]["enum"])
    findings = []
    for finding in ev["findings"]:
        if finding["referenceId"] in old and finding["kind"]=="enum":
            current = new[finding["referenceId"]]
            stock.require(current["deltaReason"]==finding["deltaReason"],
                          "ENUM_REASON_MISMATCH")
            previous = finding["state"]
            stock.require(counts[previous]>0 and bykind[previous]>0,
                          "ENUM_LEDGER_COUNTS_MISMATCH")
            counts[previous]-=1
            bykind[previous]-=1
            counts[current["state"]]+=1
            bykind[current["state"]]+=1
            findings.append(current)
        else:
            findings.append(finding)
    stock.require(sum(counts.values())==ev["references"],"ENUM_REFERENCE_COUNT_CHANGED")
    ev["counts"] = dict(+counts)
    ev["byKind"]["enum"] = dict(+bykind)
    ev["findings"] = findings
    ev["enumNumericContext"] = fresh["enumNumericContext"]
    ev["state"] = rtti.rtti_result_state(counts,ev["unreadableOrBytecodeFiles"],bool(row["cet"]["files"]))
    group = stock.migration_group({},row["state"],row["redscript"],
                                  row["legacy231"],row["cet"],ev)
    if row["group"]!="CET_RTTI_MIGRATION_REVIEW":
        stock.require(group==row["group"],"ENUM_INDEPENDENT_GROUP_CHANGED")
    stock.require(group!="YES_SOURCE" or
                  (not row["nativeFiles"] and row["state"]=="CET_GAME_API_UNKNOWN"),
                  "ENUM_NATIVE_OR_SOURCE_BLOCKER_BYPASS")
    out["group"] = group
    return out


def check_contract():
    f = {"kind":"enum","state":"CHANGED_SIGNATURE_OR_OVERLOAD",
         "referenceId":"abc","deltaReason":"ENUM_VALUE_CHANGED"}
    row = {"group":"CET_RTTI_MIGRATION_REVIEW","state":"CET_GAME_API_UNKNOWN",
           "nativeFiles":0,"cet":{"state":"SYNTAX_OK_API_UNKNOWN","files":1},
           "redscript":{"state":"NOT_PRESENT"},"legacy231":{"state":"NOT_NEEDED"},
           "cetRtti":{"state":"RTTI_MIGRATION_REVIEW","references":1,
                      "counts":{"CHANGED_SIGNATURE_OR_OVERLOAD":1},
                      "byKind":{"enum":{"CHANGED_SIGNATURE_OR_OVERLOAD":1}},
                      "findings":[f],"unreadableOrBytecodeFiles":0}}
    stock.require(old_enum_findings({"group":"BASELINE"})=={},
                  "ENUM_BASELINE_WITHOUT_RTTI_CONTRACT")
    before = copy.deepcopy(row)
    fresh = {"findings":[dict(f,state=rtti.ENUM_RENUMBERED)],
             "unreadableOrBytecodeFiles":0,"enumNumericContext":{}}
    stock.require(review_row(row,fresh)["group"]=="YES_SOURCE" and row==before,
                  "ENUM_LEDGER_NAMED_PROMOTION_CONTRACT")
    native = dict(row,state="NATIVE_COMPATIBILITY_UNKNOWN",nativeFiles=1)
    stock.require(review_row(native,fresh)["group"]=="UNRESOLVED",
                  "ENUM_LEDGER_NATIVE_CONTRACT")
    numeric = dict(fresh,findings=[dict(f,state=rtti.ENUM_NUMERIC_REVIEW,
                                      numericContextReasons=["LUA_ENUM_INT"])])
    stock.require(review_row(row,numeric)["group"]=="CET_RTTI_MIGRATION_REVIEW",
                  "ENUM_LEDGER_NUMERIC_REVIEW_CONTRACT")
    mixed = copy.deepcopy(row)
    ev = mixed["cetRtti"]
    ev["references"] += 1
    ev["counts"]["OLD_ONLY"] = 1
    ev["byKind"]["hook"] = {"OLD_ONLY":1}
    ev["findings"].append({"kind":"hook","state":"OLD_ONLY","referenceId":"def"})
    stock.require(review_row(mixed,fresh)["group"]=="CET_RTTI_MIGRATION_REVIEW",
                  "ENUM_LEDGER_OTHER_API_CONTRACT")
    dep = dict(row,group="DEPENDENCY_OR_CHANGED_IMPORT",state="STOCK_SCC_REJECTED_DEPENDENCY_OR_API",
               redscript={"state":"COMPILER_REJECTED","nativeDiagnosticCodeCounts":{"UNRESOLVED_IMPORT":1}})
    stock.require(review_row(dep,fresh)["group"]==dep["group"],
                  "ENUM_LEDGER_DEPENDENCY_CONTRACT")
    try:
        review_row(row,dict(fresh,findings=[]))
    except RuntimeError as exc:
        stock.require(str(exc)=="ENUM_EXACT_REFERENCE_SET_MISMATCH","ENUM_LEDGER_REFUSAL_REASON")
    else:
        raise RuntimeError("ENUM_LEDGER_MISSING_REFERENCE_ACCEPTED")


def load_ledger(ledger_path, ledger_hash):
    data = ledger_path.read_bytes()
    stock.require(hashlib.sha256(data).hexdigest()==ledger_hash,"ENUM_LEDGER_HASH_MISMATCH")
    ledger = json.loads(data)
    stock.require(ledger.get("schema")=="gco.cp25.archive-results.v1","ENUM_LEDGER_SCHEMA")
    rows = ledger["results"]
    active = {r["archiveSha256"]:r for r in rows}
    stock.require(len(active)==len(rows) and all(re.fullmatch(r"[a-f0-9]{64}",h) for h in active),
                  "ENUM_LEDGER_ACTIVE_IDENTITY")
    targets = {h:r for h,r in active.items() if old_enum_findings(r)}
    stock.require(bool(targets),"ENUM_LEDGER_NO_TARGETS")
    for row in targets.values():
        stock.require(row["scope"]=="package" and not row["archiveError"] and
                      row["cet"]["files"]>0 and
                      row["cetRtti"]["unreadableOrBytecodeFiles"]==0 and
                      row["unrecognizedScriptFiles"]==0,
                      "ENUM_TARGET_LEDGER_SOURCE_CONTEXT")
    return ledger,rows,targets


def audit(checkpoint, private, ledger_path, out):
    ref,run,artifact,ledger_hash,batches = request(checkpoint)
    ledger,rows,targets = load_ledger(ledger_path,ledger_hash)
    pair = rtti.Pair(private)
    checked = {}
    for batch_idx,(p,h) in enumerate(batches):
        with tempfile.TemporaryDirectory(prefix="cp25-enum-") as tmp:
            work = Path(tmp)
            inputs = stock.stage_stock_batch(private/p,h,work,
                           retain=lambda sha: sha in targets and sha not in checked)
            for i,archive in enumerate(inputs):
                sha = stock.sha_file(archive)
                if sha in checked:
                    continue
                old = targets[sha]
                unit = stock.archive_package(archive,work,i,sha)
                stock.require(not unit.get("archiveError") and not unit["outside"] and
                              len(unit["lua"])==old["cet"]["files"] and
                              len(unit["red"])+len(unit["external"])==old["redscript"]["files"] and
                              unit["nativeCount"]==old["nativeFiles"],
                              "ENUM_EXACT_SOURCE_LAYOUT_MISMATCH_"+sha[:16])
                new = pair.scan(unit["lua"],red_files=unit["red"]+unit["external"])
                try:
                    checked[sha] = review_row(old,new)
                except RuntimeError as exc:
                    raise RuntimeError(str(exc)+"_"+sha[:16]) from None
        print("Enum audit transport",batch_idx+1,"of",len(batches),
              "checked",len(checked),"of",len(targets),flush=True)
    stock.require(set(checked)==set(targets),"ENUM_TARGET_SOURCE_COVERAGE")
    reviewed = [checked.get(r["archiveSha256"],r) for r in rows]
    result = []
    for sha,row in sorted(checked.items()):
        prior = targets[sha]
        ev = row["cetRtti"]
        result.append({"archiveSha256":sha,"previousGroup":prior["group"],"group":row["group"],
                       "nativeFiles":row["nativeFiles"],"candidateRules":row["candidateRules"],
                       "renumberedReferences":ev["counts"].get(rtti.ENUM_RENUMBERED,0),
                       "numericReviewReferences":ev["counts"].get(rtti.ENUM_NUMERIC_REVIEW,0),
                       "numericReviewFindings":[f for f in ev["findings"]
                                                if f["state"]==rtti.ENUM_NUMERIC_REVIEW],
                       "context":ev["enumNumericContext"]})
    promoted = [x for x in result if x["previousGroup"]!="YES_SOURCE" and x["group"]=="YES_SOURCE"]
    report = {"schema":"gco.cp25.enum-context-results.v1","sourceRunId":int(run),
              "sourceLedgerSha256":ledger_hash,"privateRevision":ref,
              "scope":"Exact-source bounded enum context only; no SCC rerun, runtime or semantic admission",
              "previousGroups":dict(Counter(r["group"] for r in rows)),
              "reviewedGroups":dict(Counter(r["group"] for r in reviewed)),
              "targets":len(targets),"checked":len(checked),
              "promotedToYesSource":len(promoted),
              "promotedCandidateRules":sorted({v for x in promoted for v in x["candidateRules"]}),
              "rows":result}
    out.mkdir(parents=True,exist_ok=True)
    (out/"enum-context-results.json").write_text(json.dumps(report,indent=2),encoding="utf-8")
    (out/"reviewed-active-ledger.json").write_text(json.dumps({
        "schema":"gco.cp25.enum-context-reviewed-ledger.v1",
        "sourceLedgerSha256":ledger_hash,"sourceContext":ledger["context"],
        "cacheCompatible":False,"results":reviewed},indent=2),encoding="utf-8")
    print("Enum audit verified",len(checked),"exact packages;",
          len(promoted),"new source-compatible packages;",len(rows),"active records",flush=True)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("mode",choices=("request","preflight","audit"))
    parser.add_argument("checkpoint",type=Path)
    parser.add_argument("--private",type=Path)
    parser.add_argument("--ledger",type=Path)
    parser.add_argument("--out",type=Path)
    args = parser.parse_args()
    check_contract()
    if args.mode=="request":
        rtti.check_contract()
        ref,run,artifact,_,batches = request(args.checkpoint)
        with open(os.environ["GITHUB_OUTPUT"],"a",encoding="utf-8") as f:
            print("private_ref="+ref,"run_id="+run,"artifact_name="+artifact,sep="\n",file=f)
            print("batch_paths<<CP25_ENUM_PATHS",*[p for p,h in batches],
                  "CP25_ENUM_PATHS",sep="\n",file=f)
    elif args.mode=="preflight":
        stock.require(args.ledger,"ENUM_LEDGER_ARGUMENT")
        _,_,_,ledger_hash,_ = request(args.checkpoint)
        _,rows,targets = load_ledger(args.ledger,ledger_hash)
        print("Verified prior ledger:",len(rows),"active packages;",len(targets),"enum targets",flush=True)
    else:
        stock.require(args.private and args.ledger and args.out,"ENUM_AUDIT_ARGUMENTS")
        audit(args.checkpoint,args.private,args.ledger,args.out)


if __name__=="__main__":
    main()
