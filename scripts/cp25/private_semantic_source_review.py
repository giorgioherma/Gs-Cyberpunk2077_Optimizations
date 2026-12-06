"""Materialize only the three unresolved owner script trees into the existing
PRIVATE source repository, not a public CI artifact. Exact verified archives
are input identities only. No generator, mod execution or release claim.
"""
import base64
import hashlib
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys
import tempfile
import urllib.request

import stock_mod_compatibility as stock

REPO = "giorgioherma/original_cet_source"
BRANCH = "gco/cp25-semantic-review-20261206"
PREFIX = Path(".gco-cp25-semantic-review")
OWNERS = {"reinforcements", "nca-missions", "straight-edged-controls"}
TRANSPORTS = {
    "mods_to_check_2.5_compatibility/CP25-batch9/batch9.zip",
    "mods_to_check_2.5_compatibility/CP25-batch11/batch11.zip"
}
ROOT = Path(__file__).resolve().parents[2]

def require(ok, code):
    if not ok: raise RuntimeError(code)

def git(root, *args, env=None):
    p = subprocess.run(["git", "-C", str(root), *args], env=env,
        stdout=subprocess.PIPE, stderr=subprocess.PIPE, timeout=180)
    require(p.returncode == 0, "REVIEW_GIT_" + args[0].upper().replace("-","_"))
    return p.stdout

def verify_private(token):
    request = urllib.request.Request("https://api.github.com/repos/"+REPO,
        headers={"Authorization":"Bearer "+token, "Accept":"application/vnd.github+json",
                 "User-Agent":"GCO-private-source-review"})
    with urllib.request.urlopen(request, timeout=30) as reply:
        data=json.load(reply)
    require(data["full_name"].casefold()==REPO.casefold() and data["private"] is True,
            "REVIEW_PRIVATE_DESTINATION_REQUIRED")

def run(private, work):
    token=os.environ.pop("GCO_REVIEW_SOURCE_TOKEN", "")
    require(bool(token),"REVIEW_PRIVATE_TOKEN_REQUIRED")
    verify_private(token)
    manifest=json.loads((ROOT/"tests/cp25/semantic-replacement-fixtures.json").read_text())
    require(git(private,"rev-parse","HEAD").decode().strip()==manifest["privateRef"],
            "REVIEW_PRIVATE_BASE_IDENTITY")
    origin=git(private,"remote","get-url","origin").decode().strip().removesuffix(".git")
    require(origin.casefold()==("https://github.com/"+REPO).casefold(),
            "REVIEW_PRIVATE_REMOTE_IDENTITY")
    dest=private/PREFIX
    require(not dest.exists(),"REVIEW_EXISTING_SOURCE_TREE")
    work.mkdir(parents=True,exist_ok=False)
    targets={r["replacementSha256"]:r for r in manifest["rows"] if r["key"] in OWNERS}
    require(len(targets)==3,"REVIEW_TARGET_COUNT")
    transports=[b for b in manifest["transports"] if b["path"] in TRANSPORTS]
    require(len(transports)==2,"REVIEW_TRANSPORT_COUNT")
    found=set()
    recorded=[]
    for batch in transports:
        with tempfile.TemporaryDirectory(dir=work) as tmp:
            stage=Path(tmp)
            archives=stock.stage_stock_batch(private/batch["path"],batch["sha256"],
                stage,retain=lambda h:h in targets and h not in found)
            for i,archive in enumerate(archives):
                digest=stock.sha_file(archive)
                row=targets[digest]
                unit=stock.archive_package(archive,stage,i,digest)
                require(not unit.get("archiveError") and not unit["outside"],
                        "REVIEW_ARCHIVE_LAYOUT")
                scripts=unit["lua"]+unit["red"]
                require(bool(scripts),"REVIEW_NO_SCRIPT_SOURCE")
                files=[]
                for src in scripts:
                    rel=src.relative_to(unit["root"])
                    target=dest/row["key"]/rel
                    require(target.resolve().is_relative_to(dest.resolve()) and not target.exists(),
                        "REVIEW_SCRIPT_PATH_COLLISION")
                    target.parent.mkdir(parents=True,exist_ok=True)
                    shutil.copyfile(src,target)
                    require(stock.sha_file(src)==stock.sha_file(target),"REVIEW_SCRIPT_COPY_HASH")
                    files.append({"path":target.relative_to(private).as_posix(),
                        "sha256":stock.sha_file(target),"bytes":target.stat().st_size})
                recorded.append({"key":row["key"],"archiveSha256":digest,
                    "transportSha256":batch["sha256"],"rules":row["rules"],
                    "files":files})
                found.add(digest)
    require(found==set(targets),"REVIEW_MISSING_EXACT_ARCHIVE")
    index=dest/"index.json"
    index.write_text(json.dumps({"schema":"gco.cp25.private-semantic-review.v1",
        "sourceRef":manifest["privateRef"],"rows":recorded},indent=2),encoding="utf-8")
    expected={f["path"] for row in recorded for f in row["files"]}|{index.relative_to(private).as_posix()}
    # Stage only our review tree; sparse checkout must never move other mod
    # files or archive transports into the new commit.
    git(private,"add","--sparse","--force","--",PREFIX.as_posix())
    actual=set(git(private,"diff","--cached","--name-only","-z").decode("utf-8").split("\0"))-{""}
    require(actual==expected,"REVIEW_PRIVATE_COMMIT_SCOPE")
    git(private,"-c","user.name=GCO CI","-c","user.email=gco-ci@users.noreply.github.com",
        "-c","core.hooksPath=NUL","commit","-qm","Materialize exact unresolved CP2.5 script sources for private review")
    commit=git(private,"rev-parse","HEAD").decode().strip()
    require(re.fullmatch(r"[a-f0-9]{40}",commit) is not None,"REVIEW_COMMIT_IDENTITY")
    # Only the existing verified private repo is a destination. The source
    # token is used in the subprocess environment, never command-line logs.
    credentials=base64.b64encode(("x-access-token:"+token).encode()).decode()
    env=dict(os.environ,GIT_TERMINAL_PROMPT="0",GIT_CONFIG_COUNT="1",
        GIT_CONFIG_KEY_0="http.https://github.com/.extraheader",
        GIT_CONFIG_VALUE_0="AUTHORIZATION: basic "+credentials)
    ref="refs/heads/"+BRANCH
    require(not git(private,"ls-remote","--heads","origin",ref,env=env).strip(),
            "REVIEW_BRANCH_ALREADY_EXISTS")
    git(private,"push","--porcelain","--force-with-lease="+ref+":","origin","HEAD:"+ref,env=env)
    remote=git(private,"ls-remote","--heads","origin",ref,env=env).decode().split()
    require(len(remote)==2 and remote[0]==commit and remote[1]==ref,"REVIEW_REMOTE_COMMIT_MISMATCH")
    print(json.dumps({"privateReviewCommit":commit,"privateBranch":BRANCH,
        "owners":{row["key"]:len(row["files"]) for row in recorded},
        "sourceHashesVerified":True,"publicSourceArtifact":False}),flush=True)

if __name__=="__main__":
    try: run(Path(sys.argv[1]).resolve(),Path(sys.argv[2]).resolve())
    except Exception as exc:
        # Never output private source or credential-bearing diagnostics.
        code=str(exc)
        print(code if re.fullmatch(r"(?:REVIEW|STOCK)_[A-Z0-9_]+",code) else
              "REVIEW_FAILED_"+type(exc).__name__,flush=True)
        sys.exit(1)
