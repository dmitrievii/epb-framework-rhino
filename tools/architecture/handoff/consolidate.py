#!/usr/bin/env python3
"""Replay reviewed source patches only after a fully qualified merged Master.
No pushes, no merges, no force updates. Review conflicts and finish mapped
source migrations in one isolated worktree; verify before a single PR.
"""
import argparse
import hashlib
import json
import os
import pathlib
import shutil
import subprocess
import sys
import tempfile

HERE=pathlib.Path(__file__).resolve().parent
M=json.loads((HERE/"handoff.json").read_text(encoding="utf-8"))
P=M["preservation"]

def need(value,message):
    if not value:
        raise RuntimeError(message)

def git(repo,*args,stdin=None,check=True):
    return subprocess.run(["git","-C",str(repo),*map(str,args)],input=stdin,
                          stdout=subprocess.PIPE,stderr=subprocess.PIPE,check=check)

def out(repo,*args):
    return git(repo,*args).stdout.decode("utf-8").strip()

def sha(repo,ref):
    return out(repo,"rev-parse","--verify",str(ref)+"^{commit}")

def read(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))

def save(path,data):
    path.parent.mkdir(parents=True,exist_ok=True)
    path.write_text(json.dumps(data,indent=2,sort_keys=True)+"\n",encoding="utf-8")

def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()

def clean(repo):
    need(not out(repo,"status","--porcelain","--untracked-files=no"),
         "Tracked working tree must be clean.")

def inside(child,parent):
    return child==parent or parent in child.parents

def patch_bytes(repo,spec):
    for ref in (spec["from"],spec["to"]):
        need(sha(repo,ref)==ref,"Pinned object missing or mismatched: "+ref)
    paths=set(out(repo,"diff","--name-only",spec["from"],spec["to"],"--",*spec["paths"]).splitlines())
    need(paths==set(spec["paths"]),"Patch source scope mismatch: "+spec["id"])
    return git(repo,"diff","--binary","--full-index",spec["from"],spec["to"],"--",*spec["paths"]).stdout

def replay(repo,specs,evidence):
    records=[]
    for spec in specs:
        patch=patch_bytes(repo,spec)
        path=evidence/"patches"/(spec["id"]+".patch")
        path.parent.mkdir(parents=True,exist_ok=True)
        path.write_bytes(patch)
        record={"id":spec["id"],"sha256":digest(path),"from":spec["from"],"to":spec["to"],
                "paths":spec["paths"],"originalStatus":spec["status"]}
        if git(repo,"apply","--reverse","--check","--index",stdin=patch,check=False).returncode==0:
            record["status"]="ALREADY_APPLIED_EXACT"
        else:
            result=git(repo,"apply","--3way","--index",stdin=patch,check=False)
            (evidence/"patches"/(spec["id"]+".log")).write_bytes(result.stdout+result.stderr)
            if result.returncode:
                record["status"]="REVIEW_CONFLICT"
                records.append(record)
                save(evidence/"PATCH_REPLAY.json",records)
                raise RuntimeError("Patch conflict: "+spec["id"]+
                    "; inspect the isolated worktree and saved patch. Never force or silently skip.")
            record["status"]="APPLIED_3WAY_REVIEW_REQUIRED"
        records.append(record)
        save(evidence/"PATCH_REPLAY.json",records)
    return records

def run(repo,args,log):
    print("+"," ".join(map(str,args)),flush=True)
    log.parent.mkdir(parents=True,exist_ok=True)
    with log.open("wb") as stream:
        r=subprocess.run(list(map(str,args)),cwd=repo,stdout=stream,stderr=subprocess.STDOUT)
    if r.returncode:
        print(log.read_text(encoding="utf-8",errors="replace")[-5000:],file=sys.stderr)
        raise RuntimeError("Command failed: "+str(log))

def new_run(repo,kind,old):
    root=repo/"runs"/kind
    dirs=set(p for p in root.glob("*") if p.is_dir())-old
    need(len(dirs)==1,"Expected one fresh "+kind+" evidence directory, got "+str(dirs))
    return dirs.pop()

def preserve_run(source,dest):
    dest.mkdir(parents=True,exist_ok=True)
    for p in source.rglob("*"):
        if not p.is_file() or "build" in p.relative_to(source).parts:
            continue
        if p.suffix.lower() not in (".json",".csv",".tsv",".txt",".log",".zip"):
            continue
        target=dest/p.relative_to(source)
        target.parent.mkdir(parents=True,exist_ok=True)
        shutil.copy2(p,target)

def restore_locks(repo):
    for p in P["generatedLocks"]:
        if git(repo,"ls-files","--error-unmatch",p,check=False).returncode==0:
            git(repo,"restore","--source=HEAD","--staged","--worktree","--",p)

def qualify(repo,evidence,baseline=None):
    clean(repo)
    evidence.mkdir(parents=True,exist_ok=False)
    identity=sha(repo,"HEAD")
    previous={k:set(p for p in (repo/"runs"/k).glob("*") if p.is_dir())
              for k in ("validation","integration")}
    save(evidence/"RUN_IDENTITY.json",{"commit":identity,"status":"RUNNING"})
    try:
        if baseline:
            run(repo,[sys.executable,"build/git_guard.py","--base",baseline],evidence/"frozen-guard.log")
        run(repo,[sys.executable,"build/package.py","--refresh"],evidence/"package-refresh.log")
        run(repo,[sys.executable,"validation/compact/validate.py","--full"],evidence/"full-validation.log")
        run(repo,[sys.executable,"build/run_integration_suites.py"],evidence/"integration.log")
        if (repo/"tools/architecture/CanonicalReceiptChecks/CanonicalReceiptChecks.csproj").is_file():
            run(repo,["dotnet","run","--project","tools/architecture/CanonicalReceiptChecks/CanonicalReceiptChecks.csproj","-c","Release"],evidence/"receipt-checks.log")
    finally:
        for k in previous:
            dirs=set(p for p in (repo/"runs"/k).glob("*") if p.is_dir())-previous[k]
            if len(dirs)==1:
                preserve_run(dirs.pop(),evidence/k)
            elif dirs:
                for d in sorted(dirs):
                    preserve_run(d,evidence/k/d.name)
        restore_locks(repo)
    clean(repo)
    validate_evidence(evidence)
    hashes={p.relative_to(evidence).as_posix():digest(p) for p in sorted(evidence.rglob("*"))
            if p.is_file() and p.name not in ("RUN_IDENTITY.json","EVIDENCE_HASHES.json")}
    save(evidence/"EVIDENCE_HASHES.json",hashes)
    save(evidence/"RUN_IDENTITY.json",{"commit":identity,"status":"MANAGED_BASELINE_QUALIFIED",
                                       "nativeRhino":"NOT_RUN"})
    return identity

def validate_evidence(evidence):
    v=read(evidence/"validation/SUMMARY.json")
    h=v.get("stages",{}).get("monthly_historical",{})
    need(v.get("status") in ("PASS","PASS_MANAGED"),"Full historical validation not passed")
    need(v.get("scope")=="full","Full qualification required")
    need(h.get("status")=="PASS" and h.get("managed_configurations")==P["historicalConfigurations"],
         "Missing full 44-configuration qualification")
    need(h.get("exact_full_receipts")==88 and h.get("exact_state_records_both_paths")==528,
         "Historical receipt parity missing")
    i=read(evidence/"integration/SUMMARY.json")
    need(i.get("status")=="PASS_EXECUTABLE_SUITES","Integrated suites not passed")
    need(set(P["requiredIntegratedOwners"])<=set(i.get("suites",{})),"Missing integration owner")
    need(all(i["suites"][k]["status"]=="PASS_EXECUTABLE" for k in P["requiredIntegratedOwners"]),
         "At least one integration owner failed")
    m=evidence/"integration/master/m01"
    need(read(m/"execution-status.json").get("Status")==P["m01Status"],"M01 not passed")
    a=read(m/"M01-acceptance.json")
    need(a.get("Status")==P["m01Acceptance"] and a.get("AllSixPublished") is True
         and a.get("AllSixSourceClosed") is True,"M01 six-state source settlement not qualified")
    r=read(m/"M01-result.json")
    receipt=r.get("Receipt") or r.get("receipt")
    need(isinstance(receipt,dict),"M01 result lacks six-state receipt")
    states=receipt.get("States",receipt.get("states",[]))
    need(len(states)==P["expectedStateCount"],"M01 state roster incomplete")
    expected={"RealReferenceClimate","RealSiteClimate","ReferenceVentilationReferenceClimate",
              "ReferenceVentilationSiteClimate","AllowableReferenceClimate","AllowableSiteClimate"}
    need({str(s.get("Scenario",s.get("scenario"))) for s in states}==expected,"M01 exact state roster mismatch")
    need(r.get("IsComplete") is True and receipt.get("AllSixPublished",receipt.get("allSixPublished")) is True
         and receipt.get("AllSixSourceClosed",receipt.get("allSixSourceClosed")) is True,
         "M01 receipt is not fully source closed")
    need(all(s.get("PublishedEnergy",s.get("publishedEnergy")) is not None for s in states),
         "M01 state lacks its published ledger")
    return v,i

def check_hashes(evidence):
    expected=read(evidence/"EVIDENCE_HASHES.json")
    for path,hash in expected.items():
        p=evidence/path
        need(p.is_file() and digest(p)==hash,"Frozen evidence changed: "+path)

def comparable(evidence):
    master=evidence/"integration/master"
    required=["control-six-state.json","control-states.csv","m01/M01-input.json",
              "m01/M01-native-request.json","m01/M01-result.json",
              "m01/M01-states.csv","m01/M01-acceptance.json","m01/execution-status.json"]
    for path in required:
        need((master/path).is_file(),"Required baseline output missing: "+path)
    selected={p.relative_to(master).as_posix():p for p in (master/"m01").rglob("*")
              if p.is_file() and p.suffix.lower() in (".json",".csv") and
              (p.name.startswith("M01-") or p.name=="execution-status.json")}
    selected.update({p:master/p for p in required})
    return selected

def first_difference(a,b,path="$"):
    if type(a)!=type(b):
        return path+": type mismatch"
    if isinstance(a,dict):
        if a.keys()!=b.keys():
            return path+": key mismatch"
        for k in sorted(a):
            d=first_difference(a[k],b[k],path+"."+k)
            if d:return d
        return None
    if isinstance(a,list):
        if len(a)!=len(b):return path+": array length mismatch"
        for i,(x,y) in enumerate(zip(a,b)):
            d=first_difference(x,y,path+"["+str(i)+"]")
            if d:return d
        return None
    return None if a==b else path+": value mismatch"

def compare(before,after):
    check_hashes(before);check_hashes(after)
    v0,_=validate_evidence(before);v1,_=validate_evidence(after)
    a,b=comparable(before),comparable(after)
    diffs=[]
    if a.keys()!=b.keys():
        diffs.append({"file":"<M01 roster>","difference":str(sorted(a.keys()^b.keys()))})
    for name in sorted(a.keys()&b.keys()):
        if a[name].suffix==".json":
            diff=first_difference(read(a[name]),read(b[name]))
        else:
            diff=None if a[name].read_bytes()==b[name].read_bytes() else "CSV bytes differ"
        if diff:diffs.append({"file":name,"difference":diff})
    for k in ("monthly_historical","hourly_reference"):
        diff=first_difference(v0["stages"][k],v1["stages"][k],k)
        if diff:diffs.append({"file":"validation/SUMMARY.json","difference":diff})
    return {"status":"MANAGED_PARITY_PASS_NATIVE_REQUIRED" if not diffs else "PARITY_HOLD",
            "comparedM01AndControlFiles":len(a.keys()&b.keys()),"differences":diffs,
            "nativeRhino":"NOT_RUN","productionMergeAuthorized":False}

def protect(repo,baseline):
    # Existing frozen test/evidence contracts are not rewritten to make refactoring pass.
    # An approved migration of a public source identifier requires explicit review,
    # separate mapping and a re-run, never a silent exception to this guard.
    changed=out(repo,"diff","--name-status","--no-renames",baseline,"HEAD").splitlines()
    bad=[]
    for row in changed:
        status,path=row.split("\t",1)
        if path in P["protectedFiles"] or path in P["generatedLocks"]:
            bad.append(row)
        elif status!="A" and any(path.startswith(prefix) for prefix in P["protectedExistingPrefixes"]):
            bad.append(row)
    need(not bad,"Protected source/evidence changed:\n"+"\n".join(bad))

def prepare(args):
    repo=args.repo.resolve();worktree=args.worktree.resolve();evidence=args.evidence.resolve()
    need(not inside(evidence,worktree) and not inside(evidence,repo),"Evidence must be outside repository and worktree")
    need(not worktree.exists() and not evidence.exists(),"Worktree and evidence paths must not exist")
    baseline=sha(repo,args.baseline);master=sha(repo,args.master_head)
    need(git(repo,"merge-base","--is-ancestor",master,baseline,check=False).returncode==0,
         "Master head is not included in the proposed baseline. For squash merge obtain a reviewed ancestry mapping first.")
    target=sha(repo,"refs/remotes/origin/integration/monthly")
    need(target==baseline,"Baseline must be the fetched integration/monthly tip")
    for spec in M["sourcePatches"]:patch_bytes(repo,spec)
    git(repo,"worktree","add","-b",args.branch,worktree,baseline)
    evidence.mkdir(parents=True)
    save(evidence/"HANDOFF.json",{"schema":M["schema"],"baseline":baseline,"masterHead":master,
                                  "branch":args.branch,"worktree":str(worktree)})
    qualify(worktree,evidence/"baseline")
    replay(worktree,M["sourcePatches"],evidence)
    print("SOURCE_REPLAY_READY_FOR_SINGLE_REVIEW; finish the owner migration map, commit, then verify.")

def verify(args):
    repo=args.worktree.resolve();evidence=args.evidence.resolve()
    handoff=read(evidence/"HANDOFF.json");baseline=handoff["baseline"]
    clean(repo)
    need(git(repo,"merge-base","--is-ancestor",baseline,"HEAD",check=False).returncode==0,
         "Candidate is not based on qualified baseline")
    check_hashes(evidence/"baseline")
    need(read(evidence/"baseline/RUN_IDENTITY.json")["commit"]==baseline,"Baseline evidence identity mismatch")
    validate_evidence(evidence/"baseline");protect(repo,baseline)
    qualify(repo,evidence/"candidate",baseline)
    result=compare(evidence/"baseline",evidence/"candidate")
    result.update(baseline=baseline,candidate=sha(repo,"HEAD"))
    save(evidence/"PARITY_RESULT.json",result)
    print(json.dumps(result,indent=2))
    need(result["status"]=="MANAGED_PARITY_PASS_NATIVE_REQUIRED","Numerical or publication parity hold")

def selftest(repo):
    # Real pinned source manifests; no build, no master writes, no admission.
    for spec in M["sourcePatches"]:
        need(len(patch_bytes(repo,spec))>0,"Empty pinned patch")
    need(first_difference({"a":[1,2]},{"a":[1,2]}) is None,"equal JSON")
    need(first_difference({"a":[1,2]},{"a":[1,3]})=="$.a[1]: value mismatch","numeric difference")
    need(first_difference({"a":1},{"a":True}) is not None,"boolean/numeric distinction")
    need(first_difference({"a":1},{"b":1}) is not None,"key difference")
    with tempfile.TemporaryDirectory() as tmp:
        tmp=pathlib.Path(tmp)
        local=tmp/"repo";local.mkdir()
        git(local,"init","-q");git(local,"config","user.email","handoff-test@example.invalid")
        git(local,"config","user.name","Handoff self-test")
        (local/"fixture").write_text("a\nb\nc\n")
        git(local,"add","fixture");git(local,"commit","-qm","base")
        old=sha(local,"HEAD")
        (local/"fixture").write_text("a\nB\nc\n")
        git(local,"commit","-qam","patch");new=sha(local,"HEAD")
        spec={"id":"self-test","from":old,"to":new,"paths":["fixture"],"status":"test"}
        git(local,"checkout","-q","--detach",old)
        rows=replay(local,[spec],tmp/"evidence")
        need(rows[0]["status"]=="APPLIED_3WAY_REVIEW_REQUIRED","replay failed")
        need((local/"fixture").read_text()=="a\nB\nc\n","patch content mismatch")
        rows=replay(local,[spec],tmp/"evidence-repeat")
        need(rows[0]["status"]=="ALREADY_APPLIED_EXACT","repeat patch not detected")
        git(local,"reset","--hard",old)
        (local/"fixture").write_text("a\nOTHER\nc\n")
        git(local,"commit","-qam","conflict")
        try:
            replay(local,[spec],tmp/"conflict")
        except RuntimeError as e:
            need("Patch conflict" in str(e),"unexpected conflict error")
            need(read(tmp/"conflict/PATCH_REPLAY.json")[0]["status"]=="REVIEW_CONFLICT","conflict evidence missing")
        else:raise RuntimeError("Conflict was silently applied")
    print("PASS handoff manifests, exact comparison, patch application, idempotency, conflict hold")

def main():
    parser=argparse.ArgumentParser(description=__doc__)
    sub=parser.add_subparsers(dest="command",required=True)
    p=sub.add_parser("prepare")
    p.add_argument("--repo",type=pathlib.Path,required=True)
    p.add_argument("--baseline",required=True);p.add_argument("--master-head",required=True)
    p.add_argument("--worktree",type=pathlib.Path,required=True)
    p.add_argument("--evidence",type=pathlib.Path,required=True)
    p.add_argument("--branch",default="audit/consolidation-candidate")
    p=sub.add_parser("verify")
    p.add_argument("--worktree",type=pathlib.Path,required=True)
    p.add_argument("--evidence",type=pathlib.Path,required=True)
    p=sub.add_parser("self-test")
    p.add_argument("--repo",type=pathlib.Path,required=True)
    a=parser.parse_args()
    if a.command=="prepare":prepare(a)
    elif a.command=="verify":verify(a)
    else:selftest(a.repo.resolve())

if __name__=="__main__":
    try:main()
    except (RuntimeError,subprocess.CalledProcessError,FileNotFoundError,KeyError,ValueError) as e:
        print("HANDOFF HOLD:",e,file=sys.stderr)
        sys.exit(1)
