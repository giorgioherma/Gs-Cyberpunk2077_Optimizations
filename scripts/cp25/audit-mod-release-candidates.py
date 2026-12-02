"""Read-only public release discovery from existing semantic rule metadata.

Name search produces candidates, never a proven historical identity or port.
Only public rule metadata goes to the public API, not private corpus names.
"""
import argparse
from collections import Counter
import json
from pathlib import Path
import re
import time
import urllib.error
import urllib.request

ROOT = Path(__file__).resolve().parents[2]
API = "https://api.nexusmods.com/v3"
# Public discovery hints for canonical REDscript stages; not generation rules,
# allowlists, mod identities, or claims of compatibility.
RED_HINTS = {
    "dvcore-footsteps":"Digital Vixen Core",
    "digitalvixen-ui-dormancy":"Digital Vixen Core",
    "dark-future":"Dark Future",
    "flushing-etiquette":"Flushing Etiquette",
    "custom-quickslots":"Custom Quickslots",
    "quickhack-direct-tags":"Quickhack Fixes",
    "redwindows":"RedWindows",
    "hologirl-material-event":"HoloGirl",
    "browser-extension":"Browser Extension",
    "evs-onaction-ps":"Enhanced Vehicle System",
    "gear-recovery":"Gear Recovery System",
    "drugdealer-input-hub":"Drug Dealer",
    "ncr-maintenance-scheduler":"Night City Remembers",
    "shattered-chrome":"Shattered Chrome",
    "vehicle-mileage-scheduler":"Vehicle Mileage",
    "stealth-runner-pickpocket-input":"Stealth Runner",
    "cyberware-ex-input-hub":"Cyberware-EX",
    "vehicle-call-quest-reuse":"Vehicle Call Plus",
    "pass4-reinforcements-geometry":"Reinforcements System",
    "pass5-holotravel-material":"Holo Travel",
    "pass6-virtual-atelier-pacing":"Virtual Atelier",
    "pass6-evs-camera-admission":"Enhanced Vehicle System",
    "pass7-chase-frame-floor":"Reinforcements System",
    "pass8-chipware":"Chipware Expansion",
    "pass8-immersive-cyberware":"Immersive Cyberware",
    "pass9-runningman-dormancy":"Running Man",
    "chipware-perk-result-memo":"Chipware Expansion",
    "apartment-choice-input-gate":"Apartment Choice",
    "negotiable-affection-action-gates":"Negotiable Affection",
}
def query_name(s):
    s = re.sub(r"(?<=[a-z0-9])(?=[A-Z])", " ", s)
    s = re.sub(r"[_]+", " ", s)
    return " ".join(s.split())[:100]

def normalized(s):
    return "".join(c for c in s.casefold() if c.isalnum())

def inventory(root=ROOT):
    data=json.loads((root/"components/cet/resolver-knowledge/semantic-library.json").read_text(encoding="utf-8-sig"))
    cet=[{"domain":"CET","id":e["id"],"hints":list(dict.fromkeys(query_name(h) for h in e["identityHints"] if isinstance(h,str) and len(query_name(h))>=2))}
         for e in data["entries"]]
    redroot=root/"src/GRedscript.Resolver"
    plan=(redroot/"RedscriptGenerationPlan.cs").read_text(encoding="utf-8-sig")
    module=(redroot/"Phase2/UnifiedRedscriptSemanticModule.cs").read_text(encoding="utf-8-sig")
    composer=(redroot/"Phase2/RedscriptSemanticStageComposer.cs").read_text(encoding="utf-8-sig")
    orders={}
    def add(order,rule):
        if order in orders and orders[order]!=rule: raise ValueError("RED_STAGE_ID_COLLISION")
        orders[order]=rule
    for order,rule in re.findall(r'results\.Add\(new\((\d+),\s*"([^"]+)"',plan): add(int(order),rule)
    for order,rule in re.findall(r'RedscriptSemanticStageComposer\.Run\((\d+),\s*"([^"]+)"',module): add(int(order),rule)
    first=int(re.search(r'firstOrder:\s*(\d+)',module).group(1))
    for offset,rule in re.findall(r'Run\(firstOrder(?:\s*\+\s*(\d+))?,\s*"([^"]+)"',composer): add(first+int(offset or 0),rule)
    end=int(re.search(r'LatestSemanticStageOrder\s*=\s*(\d+)',plan).group(1))
    if sorted(orders)!=list(range(11,end+1)): raise ValueError("RED_STAGE_INVENTORY_INCOMPLETE")
    red=[]
    for order,rule in sorted(orders.items()):
        h=next((v for k,v in sorted(RED_HINTS.items(),key=lambda x:-len(x[0])) if rule==k or rule.startswith(k+"-")),None)
        red.append({"domain":"REDscript","id":rule,"order":order,"hints":[h] if h else []})
    result=cet+red
    if len({(x["domain"],x["id"]) for x in result})!=len(result): raise ValueError("DUPLICATE_RULE_ID")
    return result

def request(path, payload=None):
    data=json.dumps(payload).encode() if payload is not None else None
    headers={"Accept":"application/json","User-Agent":"GCO-CP25-private-development-audit/1","Content-Type":"application/json"}
    req=urllib.request.Request(API+path, data=data, headers=headers)
    with urllib.request.urlopen(req,timeout=20) as response:
        return json.load(response)

def candidates(query, body):
    rows=body["data"]["mods"]
    if not isinstance(rows,list): raise ValueError("NEXUS_RESPONSE_SCHEMA")
    result=[]
    for row in rows:
        if row.get("game",{}).get("domain_name")!="cyberpunk2077": continue
        mid=str(row.get("game_scoped_id",""))
        if not mid.isdecimal(): continue
        result.append({"modId":mid,"name":str(row["name"])[:180],"version":row.get("version"),
                       "updatedAt":row.get("updated_at"),"exactNameCandidate":normalized(row["name"])==normalized(query),
                       "url":"https://www.nexusmods.com/cyberpunk2077/mods/"+mid})
    return result

def search(query):
    return candidates(query,request("/mods/search",{"query":query,"filters":{"games":["cyberpunk2077"],"adult":"exclude"},"pagination":{"type":"page","page":1,"page_size":10}}))

def detail_evidence(candidate, mod, file=None):
    if str(mod.get("game_scoped_id",""))!=candidate["modId"]:
        raise ValueError("DETAIL_MOD_ID_MISMATCH")
    main=mod.get("main_file_version") or {}
    file_id=str(main.get("game_scoped_id",""))
    if file is not None and (not file_id.isdecimal() or str(file.get("game_scoped_id"))!=file_id):
        raise ValueError("DETAIL_FILE_ID_MISMATCH")
    # Mention != claim. Do not equate mod version 2.5 with a game support statement.
    text=mod.get("description") or ""
    mentions=bool(re.search(r"\b(?:game|patch|cyberpunk(?:\s+2077)?|update)\s*(?:version\s*)?v?2[.]5(?:0)?\b|\b2[.]5(?:0)?\s*(?:game|patch|compatib|support)",text,re.I))
    result={"modId":candidate["modId"],"name":mod.get("name"),"author":mod.get("author"),
            "version":mod.get("version"),"status":mod.get("status"),"game25MentionInDescription":mentions,
            "source":candidate["url"],"mainFileId":file_id if file_id.isdecimal() else None,
            "identityConfirmed":False,"portVerified":False}
    if file is not None:
        result["mainFile"]={"name":file.get("name"),"version":file.get("version"),"uploadedAt":file.get("uploaded_at"),
                            "category":file.get("category"),"sizeBytes":file.get("size_in_bytes"),
                            "securityScanStatus":file.get("security_scan_status"),
                            "publicManifestAvailable":bool(file.get("manifest_url"))}
    return result

def fetch_detail(candidate):
    mod=request("/games/cyberpunk2077/mods/"+candidate["modId"])["data"]
    main=mod.get("main_file_version") or {}
    fid=str(main.get("game_scoped_id",""))
    file=None
    file_error=None
    if fid.isdecimal():
        try:
            file=request("/games/cyberpunk2077/mod-file-versions/"+fid)["data"]
        except urllib.error.HTTPError as ex:
            file_error="HTTP_"+str(ex.code)
    result=detail_evidence(candidate,mod,file)
    if file_error: result["fileMetadataError"]=file_error
    return result

def main():
    p=argparse.ArgumentParser()
    p.add_argument("--out",type=Path,required=True)
    p.add_argument("--cache",type=Path,required=True)
    p.add_argument("--max-queries",type=int,default=30)
    p.add_argument("--offline",action="store_true")
    p.add_argument("--max-details",type=int,default=30)
    args=p.parse_args()
    rules=inventory()
    queries=sorted({h for r in rules for h in r["hints"] if len(h)>=2},key=str.casefold)
    now=int(time.time())
    cache=json.loads(args.cache.read_text(encoding="utf-8")) if args.cache.is_file() else {}
    if not isinstance(cache,dict): raise ValueError("CACHE_SCHEMA")
    results={}
    attempts=0
    api_error=None
    for q in queries:
        old=cache.get(q)
        if isinstance(old,dict) and isinstance(old.get("checkedAt"),int) and 0<=now-old["checkedAt"]<=7*86400 and isinstance(old.get("candidates"),list):
            results[q]=old
            continue
        if args.offline or attempts>=args.max_queries or api_error: continue
        attempts+=1
        try:
            rows=search(q)
            results[q]=cache[q]={"checkedAt":now,"candidates":rows}
        except urllib.error.HTTPError as ex:
            api_error="HTTP_"+str(ex.code)
        except (urllib.error.URLError,TimeoutError,ValueError,KeyError) as ex:
            api_error=type(ex).__name__
        time.sleep(0.75)
    # Fetch details for distinct exact-name candidates. Never promote them to
    # historical identities without independent source/package evidence.
    details_path=args.cache.with_name("details.json")
    details_cache=json.loads(details_path.read_text(encoding="utf-8")) if details_path.is_file() else {}
    selected={c["modId"]:c for v in results.values() for c in v["candidates"] if c["exactNameCandidate"]}
    details={}
    detail_attempts=0
    detail_error=None
    for mid,c in sorted(selected.items()):
        old=details_cache.get(mid)
        fingerprint=[c.get("version"),c.get("updatedAt")]
        if isinstance(old,dict) and old.get("fingerprint")==fingerprint and 0<=now-old.get("checkedAt",0)<=7*86400:
            details[mid]=old["evidence"]
            continue
        if args.offline or detail_attempts>=args.max_details or detail_error: continue
        detail_attempts+=1
        try:
            e=fetch_detail(c)
            details[mid]=e
            details_cache[mid]={"checkedAt":now,"fingerprint":fingerprint,"evidence":e}
        except urllib.error.HTTPError as ex:
            # Individual unavailable/withheld records are not a mod verdict.
            if ex.code in (403,404,451): continue
            detail_error="HTTP_"+str(ex.code)
        except (urllib.error.URLError,TimeoutError,ValueError,KeyError) as ex:
            detail_error=type(ex).__name__
        time.sleep(0.75)
    # Query result names and IDs are public candidate metadata only.
    report={"schema":"gco.cp25.release-candidates.v1","rules":rules,
            "queries":results,"candidateDetails":details,"detailApiError":detail_error,"totalQueries":len(queries),"queriesAttempted":attempts,
            "apiError":api_error,"searchStatus":"OFFLINE" if args.offline else "PARTIAL" if len(results)<len(queries) else "COMPLETE",
            "identityConfirmed":False,"portVerified":False,"gameplayVerified":False}
    args.out.parent.mkdir(parents=True,exist_ok=True)
    args.out.write_text(json.dumps(report,indent=2),encoding="utf-8")
    args.cache.parent.mkdir(parents=True,exist_ok=True)
    args.cache.write_text(json.dumps({q:v for q,v in cache.items() if q in queries},indent=2),encoding="utf-8")
    details_path.write_text(json.dumps({mid:v for mid,v in details_cache.items() if mid in selected},indent=2),encoding="utf-8")
    print(json.dumps({"rules":dict(Counter(r["domain"] for r in rules)),"uniqueQueries":len(queries),
                      "queriesWithEvidence":len(results),"queriesWithCandidates":sum(bool(v["candidates"]) for v in results.values()),
                      "queriesWithExactNameCandidate":sum(any(c["exactNameCandidate"] for c in v["candidates"]) for v in results.values()),
                      "queriesAttempted":attempts,"apiError":api_error,"searchStatus":report["searchStatus"],"distinctExactCandidates":len(selected),"detailsRetrieved":len(details),"fileMetadataRetrieved":sum("mainFile" in e for e in details.values()),"publicManifestsAvailable":sum(e.get("mainFile",{}).get("publicManifestAvailable",False) for e in details.values()),"detailApiError":detail_error,"confirmedModIdentities":0}))
if __name__=="__main__":
    main()
