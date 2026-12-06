"""Scoped source-context diagnostics for semantic-associated CET RTTI deltas.

Only original package script bytes and paired RTTI are inspected; no mod
execution, generator changes, SCC, native verification, or verdict promotion.
Public evidence contains opaque references and paths, not author source or
private reflected names. Observer-prefix evidence is not runtime admission.
"""
import argparse
from collections import Counter, defaultdict
import hashlib
import json
import os
from pathlib import Path
import tempfile
import zipfile

import audit_enum_context as shared
import cet_rtti_compatibility as rtti
import stock_mod_compatibility as stock


def ref_id(ref):
    return hashlib.sha256("\0".join(ref).encode()).hexdigest()[:16]


def findings(row):
    return {f["referenceId"]: f for f in (row.get("cetRtti") or {}).get("findings", [])
            if f["kind"] in ("hook", "method", "game", "property", "type")
            and f["state"] in ("OLD_ONLY", "CHANGED_SIGNATURE_OR_OVERLOAD")}


def targets_from(ledger):
    stock.require(ledger.get("schema")=="gco.cp25.enum-context-reviewed-ledger.v1"
                  and ledger.get("cacheCompatible") is False,
                  "RTTI_CONTEXT_LEDGER_SCHEMA")
    rows = ledger["results"]
    active = {r["archiveSha256"]:r for r in rows}
    stock.require(len(active)==len(rows) and all(stock.re.fullmatch(r"[a-f0-9]{64}",h)
                  for h in active), "RTTI_CONTEXT_LEDGER_IDENTITY")
    targets = {h:r for h,r in active.items()
               if r.get("candidateRules") and r["group"]=="CET_RTTI_MIGRATION_REVIEW"
               and findings(r)}
    stock.require(bool(targets),"RTTI_CONTEXT_NO_TARGETS")
    for row in targets.values():
        stock.require(row["scope"]=="package" and not row["archiveError"] and
                      row["cet"]["files"]>0 and
                      row["cetRtti"]["unreadableOrBytecodeFiles"]==0 and
                      row["unrecognizedScriptFiles"]==0,"RTTI_CONTEXT_SOURCE_IDENTITY")
    return rows,targets


def load_ledger(path, digest):
    data = path.read_bytes()
    stock.require(hashlib.sha256(data).hexdigest()==digest,"RTTI_CONTEXT_LEDGER_HASH")
    return targets_from(json.loads(data))


def tokens(src):
    line = 1
    result = []
    for m in rtti.TOKEN.finditer(src):
        if m.lastgroup not in ("longcomment","comment","space"):
            result.append((m.lastgroup,m.group(),line))
        line += m.group().count("\n")
    return result


def callback_arity(ts,start):
    """Fixed anonymous function declaration only, not a Lua data-flow guess."""
    if start+1 >= len(ts) or [t[1] for t in ts[start:start+2]]!=["function","("]:
        return None
    i=start+2
    if i < len(ts) and ts[i][1]==")":
        return 0
    count=0
    while i < len(ts):
        if ts[i][0]!="id" or ts[i][1] in rtti.CONTROL:
            return None
        count+=1
        i+=1
        if i>=len(ts):
            return None
        if ts[i][1]==")":
            return count
        if ts[i][1]!=",":
            return None
        i+=1
    return None


def hook_sites(src, ref):
    ts=tokens(src)
    result=[]
    for i,t in enumerate(ts):
        if t[0]!="id" or t[1] not in rtti.HOOKS or i+5>=len(ts):
            continue
        if i and ts[i-1][1] in (".",":","function"):
            continue
        if [ts[j][1] for j in (i+1,i+3,i+5)]!=["(",",",","]:
            continue
        if (rtti.literal(ts[i+2][:2]),rtti.literal(ts[i+4][:2]))!=ref[1:]:
            continue
        result.append((t[2],t[1],callback_arity(ts,i+6)))
    return result


def method_sites(src, name):
    """Lexical same-name calls in a file with a typed reference; not all are
    necessarily calls on the reflected receiver. Keep candidates distinct."""
    ts=tokens(src)
    out=[]
    for i,t in enumerate(ts):
        if not i or i+1>=len(ts) or t[0]!="id" or t[1]!=name:
            continue
        if ts[i-1][1] not in (".",":") or ts[i+1][1]!="(":
            continue
        stack=[")"]
        count=0
        has_token=False
        for k in range(i+2,len(ts)):
            v=ts[k][1]
            if v in ("(","[","{"):
                stack.append({"(":")","[":"]","{":"}"}[v])
                has_token=True
            elif v in (")","]","}"):
                if not stack or v!=stack.pop():
                    break
                if not stack:
                    out.append((t[2],count+int(has_token)))
                    break
            elif len(stack)==1 and v==",":
                count+=1
                has_token=False
            else:
                has_token=True
    return out


def function_metadata(private, refs):
    """Use actual declaring classes in each dump, not guessed static flags.
    Inherited or ambiguous definitions remain review rather than promotion."""
    classes={ref[1] for ref in refs if ref[0] in ("hook","method")}
    result={}
    for version in ("231","25"):
        path=private/"RTTI RESULTS"/rtti.DUMPS[version][0]
        found={}
        with zipfile.ZipFile(path) as z:
            for item in z.infolist():
                name=item.filename.replace("\\","/")
                if not name.startswith("json/classes/") or not name.endswith(".json"):
                    continue
                # File basename is only a shortcut. Actual JSON identity is
                # validated; fall back to bounded complete class walk below.
                if name.rsplit("/",1)[-1][:-5] not in classes:
                    continue
                obj=json.loads(z.read(item))
                if obj.get("name") in classes:
                    found[obj["name"]]=obj
            if set(found)!=classes:
                missing=classes-set(found)
                for item in z.infolist():
                    name=item.filename.replace("\\","/")
                    if name.startswith("json/classes/") and name.endswith(".json"):
                        obj=json.loads(z.read(item))
                        if obj.get("name") in missing:
                            found[obj["name"]]=obj
                            missing.remove(obj["name"])
                            if not missing:
                                break
        result[version]=found
    return result


def single_definition(index, version, ref, expected):
    obj=index[version].get(ref[1],{})
    matches=[]
    for field in ("funcs","staticFuncs"):
        for func in obj.get(field,[]):
            if ref[2] in rtti.names(func):
                matches.append((field,func))
    if len(matches)!=1 or {rtti.signature(matches[0][1])}!=expected:
        return None
    return matches[0]


def prefix_evidence(pair,index,ref):
    a=pair.old.lookup(*ref)
    b=pair.new.lookup(*ref)
    out={"oldSignatures":len(a),"newSignatures":len(b),"stablePrefix":0,
         "uniqueSameKind":False}
    if ref[0] not in ("hook","method") or len(a)!=1 or len(b)!=1:
        return out
    old=single_definition(index,"231",ref,a)
    new=single_definition(index,"25",ref,b)
    if not old or not new:
        return out
    f1,f2=old[1],new[1]
    sa,sb=rtti.signature(f1),rtti.signature(f2)
    if old[0]!=new[0] or sa[1]!=sb[1] or sa[3]!=sb[3]:
        return out
    prefix=0
    for p,q in zip(f1.get("params",[]),f2.get("params",[])):
        if any(p.get(k,0)!=q.get(k,0) for k in ("name","type","flags")):
            break
        prefix+=1
    out.update(uniqueSameKind=True,stablePrefix=prefix,
               oldParameters=len(sa[2]),newParameters=len(sb[2]),
               instance=(old[0]=="funcs"),
               oldSignatureSha256=hashlib.sha256(repr(sa).encode()).hexdigest(),
               newSignatureSha256=hashlib.sha256(repr(sb).encode()).hexdigest())
    return out


def hook_classification(kind,arity,signature):
    if kind=="Override":
        return "OVERRIDE_WRAPPED_ARGUMENT_REVIEW"
    if arity is None:
        return "CALLBACK_FORM_REVIEW"
    if not signature["uniqueSameKind"]:
        return "AMBIGUOUS_SIGNATURE_REVIEW"
    if arity<=signature["stablePrefix"]+int(signature["instance"]):
        return "FIXED_OBSERVER_STABLE_PREFIX"
    return "OBSERVED_ARGUMENT_CHANGED_REVIEW"


def check_contract():
    ref=("hook","Example","Method")
    sample="""-- Observe('Example','Method',function(a,b) end)
local s="Observe('Example','Method',function(a,b) end)"
Observe('Example','Method',function(self,value) return value end)
ObserveAfter("Example","Method",function(self,...) end)
Override("Example","Method",function(self,value,wrapped) return wrapped(value) end)
Observe("Example","Method",callback)
"""
    hits=hook_sites(sample,ref)
    sig={"uniqueSameKind":True,"stablePrefix":1,"instance":True}
    stock.require([hook_classification(kind,n,sig) for _,kind,n in hits]==[
        "FIXED_OBSERVER_STABLE_PREFIX","CALLBACK_FORM_REVIEW",
        "OVERRIDE_WRAPPED_ARGUMENT_REVIEW","CALLBACK_FORM_REVIEW"],
        "RTTI_CONTEXT_OBSERVER_CONTRACT")
    stock.require(hook_classification("Observe",3,sig)=="OBSERVED_ARGUMENT_CHANGED_REVIEW"
                  and hook_classification("Observe",2,dict(sig,instance=False))
                  =="OBSERVED_ARGUMENT_CHANGED_REVIEW","RTTI_CONTEXT_PREFIX_CONTRACT")
    stock.require(method_sites("obj:Method(a,f(b,c))\nobj.Method()\n--obj:Method(a)", "Method")
                  ==[(1,2),(2,0)],"RTTI_CONTEXT_METHOD_ARGUMENT_CONTRACT")
    # Ensure no unrelated source-compatible or unassociated archives selected.
    base={"schema":"gco.cp25.enum-context-reviewed-ledger.v1","cacheCompatible":False}
    f={"referenceId":"abc","kind":"hook","state":"CHANGED_SIGNATURE_OR_OVERLOAD"}
    row={"archiveSha256":"a"*64,"scope":"package","group":"CET_RTTI_MIGRATION_REVIEW",
         "archiveError":None,"cet":{"files":1},"unrecognizedScriptFiles":0,
         "cetRtti":{"findings":[f],"unreadableOrBytecodeFiles":0},"candidateRules":["example"]}
    base["results"]=[row,dict(row,archiveSha256="b"*64,candidateRules=[]),
                     dict(row,archiveSha256="c"*64,group="YES_SOURCE")]
    _,wanted=targets_from(base)
    stock.require(set(wanted)=={"a"*64},"RTTI_CONTEXT_SEMANTIC_SCOPE_CONTRACT")


def audit(checkpoint, private, ledger_path, out):
    ref,run,artifact,digest,batches=shared.request(checkpoint,mode="rtti")
    rows,targets=load_ledger(ledger_path,digest)
    pair=rtti.Pair(private)
    checked={}
    all_refs={}
    pending={}
    for batch_idx,(p,h) in enumerate(batches):
        with tempfile.TemporaryDirectory(prefix="cp25-rtti-") as tmp:
            work=Path(tmp)
            inputs=stock.stage_stock_batch(private/p,h,work,
                           retain=lambda sha:sha in targets and sha not in checked)
            for i,archive in enumerate(inputs):
                sha=stock.sha_file(archive)
                old=targets[sha]
                unit=stock.archive_package(archive,work,i,sha)
                stock.require(not unit.get("archiveError") and not unit["outside"] and
                              len(unit["lua"])==old["cet"]["files"] and
                              len(unit["red"])+len(unit["external"])==old["redscript"]["files"] and
                              unit["nativeCount"]==old["nativeFiles"],
                              "RTTI_CONTEXT_SOURCE_LAYOUT_"+sha[:16])
                expected=findings(old)
                recovered=set()
                sites=defaultdict(list)
                for path in unit["lua"]:
                    src=path.read_text(encoding="utf-8-sig")
                    found,_=rtti.references(src)
                    found.update(rtti.typed_references(src,pair))
                    path_id=hashlib.sha256(path.relative_to(unit["root"]).as_posix().encode()).hexdigest()[:16]
                    for symbol in found:
                        rid=ref_id(symbol)
                        if rid not in expected:
                            continue
                        stock.require(rtti.compare(pair.old,pair.new,symbol)==expected[rid]["state"],
                                      "RTTI_CONTEXT_DELTA_MISMATCH")
                        stock.require(rid not in all_refs or all_refs[rid]==symbol,
                                      "RTTI_CONTEXT_HASH_COLLISION")
                        recovered.add(rid)
                        all_refs[rid]=symbol
                        if symbol[0]=="hook":
                            for line,kind,arity in hook_sites(src,symbol):
                                sites[rid].append({"fileId":path_id,"line":line,"hookKind":kind,
                                                   "fixedCallbackParameters":arity})
                        elif symbol[0]=="method":
                            for line,count in method_sites(src,symbol[2]):
                                sites[rid].append({"fileId":path_id,"line":line,
                                                   "lexicalArgumentCount":count})
                        else:
                            sites[rid].append({"fileId":path_id})
                stock.require(recovered==set(expected),"RTTI_CONTEXT_REFERENCE_COVERAGE_"+sha[:16])
                checked[sha]={"archiveSha256":sha,"originalGroup":old["group"],
                              "candidateRules":old["candidateRules"],"nativeFiles":old["nativeFiles"],
                              "originalSourceCounts":{"lua":old["cet"]["files"],
                                                       "redscript":old["redscript"]["files"]},
                              "findings":[]}
                pending[sha]=sites
        print("RTTI context transport",batch_idx+1,"of",len(batches),
              "checked",len(checked),"of",len(targets),flush=True)
    stock.require(set(checked)==set(targets),"RTTI_CONTEXT_TARGET_COVERAGE")
    index=function_metadata(private,list(all_refs.values()))
    signatures={rid:prefix_evidence(pair,index,symbol) for rid,symbol in all_refs.items()}
    for sha,row in checked.items():
        for rid in sorted(findings(targets[sha])):
            sig=signatures[rid]
            symbol=all_refs[rid]
            sites=pending[sha].get(rid,[])
            for site in sites:
                site["assessment"]=(hook_classification(site["hookKind"],site["fixedCallbackParameters"],sig)
                     if symbol[0]=="hook" else "DIRECT_CALL_ARGUMENT_REVIEW"
                     if symbol[0]=="method" else "OTHER_API_REVIEW")
            safe=bool(sites) and all(s["assessment"]=="FIXED_OBSERVER_STABLE_PREFIX" for s in sites)
            row["findings"].append({"referenceId":rid,"kind":symbol[0],"sites":sites,
                                    "assessment":"OBSERVED_PREFIX_COMPATIBLE_CANDIDATE" if safe
                                                 else "SOURCE_CONTEXT_REVIEW"})
        row["assessment"]=("ALL_NON_ENUM_DELTAS_OBSERVED_PREFIX_CANDIDATE"
                if all(f["assessment"]=="OBSERVED_PREFIX_COMPATIBLE_CANDIDATE" for f in row["findings"])
                else "SOURCE_CONTEXT_REVIEW")
    report={"schema":"gco.cp25.semantic-rtti-context.v1","sourceRunId":int(run),
            "sourceLedgerSha256":digest,"privateRevision":ref,
            "scope":"Exact-source changed RTTI context for existing semantic rule candidates; not mod porting, generation, runtime admission or compatibility verdict changes",
            "activeRecords":len(rows),"targets":len(targets),"checked":len(checked),
            "symbols":signatures,"candidateRules":sorted({v for r in checked.values() for v in r["candidateRules"]}),
            "assessments":dict(Counter(r["assessment"] for r in checked.values())),
            "rows":[checked[h] for h in sorted(checked)]}
    out.mkdir(parents=True,exist_ok=True)
    (out/"semantic-rtti-context.json").write_text(json.dumps(report,indent=2),encoding="utf-8")
    print("RTTI source context verified",len(checked),"packages;",len(signatures),"symbols;",
          json.dumps(report["assessments"]),flush=True)


def main():
    parser=argparse.ArgumentParser()
    parser.add_argument("mode",choices=("request","preflight","audit"))
    parser.add_argument("checkpoint",type=Path)
    parser.add_argument("--private",type=Path)
    parser.add_argument("--ledger",type=Path)
    parser.add_argument("--out",type=Path)
    args=parser.parse_args()
    check_contract()
    if args.mode=="request":
        rtti.check_contract()
        ref,run,artifact,_,batches=shared.request(args.checkpoint,mode="rtti")
        with open(os.environ["GITHUB_OUTPUT"],"a",encoding="utf-8") as f:
            print("private_ref="+ref,"run_id="+run,"artifact_name="+artifact,sep="\n",file=f)
            print("batch_paths<<CP25_RTTI_PATHS",*[p for p,h in batches],
                  "CP25_RTTI_PATHS",sep="\n",file=f)
    elif args.mode=="preflight":
        _,_,_,digest,_=shared.request(args.checkpoint,mode="rtti")
        rows,targets=load_ledger(args.ledger,digest)
        print("Verified prior ledger:",len(rows),"active packages;",len(targets),
              "semantic-associated non-enum RTTI targets",flush=True)
    else:
        stock.require(args.private and args.ledger and args.out,"RTTI_CONTEXT_ARGUMENTS")
        audit(args.checkpoint,args.private,args.ledger,args.out)


if __name__=="__main__":
    main()
