#!/usr/bin/env python3
"""Run independently owned new suites after managed build. Baseline has none yet.
Each work package owns one directory and its suite.json; no shared manifest edits.
Executable suites must assert real outputs and return nonzero on any failure.
"""
import concurrent.futures, datetime, json, os, pathlib, re, shutil, subprocess, sys, time, zipfile
ROOT=pathlib.Path(__file__).resolve().parents[1]
SUITES=ROOT/'validation/suites/monthly-integration'; OWNERS={'ventilation','heating','cooling','model','master'}
REFS=ROOT/'src/IVANCALC.Eaw.Grasshopper/bin/amd64/Release/net8.0'; D=str(ROOT/'build/local_dotnet.cmd') if os.environ.get('EPB_LOCAL_SDK')=='1' else os.environ.get('DOTNET','dotnet')
OUT=ROOT/'runs/integration'/datetime.datetime.now(datetime.timezone.utc).strftime('%Y%m%dT%H%M%S_%fZ');OUT.mkdir(parents=True,exist_ok=False)
result={'status':'NO_NEW_SUITES_IMPLEMENTED','nativeRhino':'NOT_RUN','newStatutoryMultiAhuAdmission':'NOT_ESTABLISHED_BY_RUNNER','suites':{}}
def need(c,m):
    if not c:raise RuntimeError(m)
def valid_assembly_name(name):
    # A DLL is a local file basename, never a path. Avoid nested escaping
    # of the extension in a regular expression when generating patches.
    return (isinstance(name,str) and name.endswith('.dll') and
            re.fullmatch('[A-Za-z0-9_.-]+',name[:-4]) is not None)

def run(argv,log):
    with log.open('wb') as f:r=subprocess.run([str(x) for x in argv],cwd=ROOT,stdout=f,stderr=subprocess.STDOUT)
    need(r.returncode==0,f'Command failed: {log}')
# The five suites reference one already built, read-only managed assembly
# set. Each project has its own obj and private output/evidence directory.
# Do not make a failing suite suppress any other independent suite.
def execute(cfg):
    owner=cfg.parent.name
    start=time.monotonic()
    stage='configuration'
    try:
        need(owner in OWNERS,'Unregistered suite owner '+owner)
        m=json.loads(cfg.read_text());need(set(m)=={'project','assembly'},'Invalid suite.json: '+str(cfg))
        project=(cfg.parent/m['project']).resolve();need(project.is_relative_to(cfg.parent.resolve()) and project.suffix=='.csproj' and project.is_file(),'Invalid suite project')
        dll=m['assembly'];need(valid_assembly_name(dll),'Invalid suite assembly: '+repr(dll))
        need((REFS/'IVANCALC.Eaw.Grasshopper.dll').is_file(),'Managed build required first')
        dest=OUT/owner;dest.mkdir();b=dest/'build';b.mkdir()
        stage='build'
        run([D,'build',project,'-c','Release','-o',b,f'-p:ReferenceRoot={REFS}','-p:UseSharedCompilation=false','-m:1'],dest/'build.log')
        for f in REFS.glob('*.dll'):shutil.copyfile(f,b/f.name)
        need((b/dll).is_file(),'Missing suite assembly')
        stage='execution'
        run([D,b/dll,ROOT,dest],dest/'test.log')
        return owner,{'status':'PASS_EXECUTABLE','project':str(project.relative_to(ROOT)),'elapsedSeconds':round(time.monotonic()-start,3)}
    except Exception as ex:
        return owner,{'status':'FAIL','stage':stage,'error':str(ex),'elapsedSeconds':round(time.monotonic()-start,3)}
try:
    configs=sorted(SUITES.glob('*/suite.json'))
    need({c.parent.name for c in configs}==OWNERS,'Missing or unexpected integration suite owner')
    # Bounded concurrent processes; never oversubscribe a small runner.
    workers=max(1,min(len(configs),os.cpu_count() or 1,int(os.environ.get('EPB_INTEGRATION_WORKERS','2'))))
    result['workers']=workers
    with concurrent.futures.ThreadPoolExecutor(max_workers=workers) as pool:
        for future in concurrent.futures.as_completed([pool.submit(execute,c) for c in configs]):
            owner,row=future.result()
            result['suites'][owner]=row
            print(owner,row['status'],row.get('stage','complete'),flush=True)
    result['suites']=dict(sorted(result['suites'].items()))
    failures=[owner for owner,row in result['suites'].items() if row['status']=='FAIL']
    if failures:raise RuntimeError('Failed integration suites: '+', '.join(failures))
    if configs:result['status']='PASS_EXECUTABLE_SUITES'
except Exception as ex:
    result['status']='FAIL';result['error']=str(ex)
finally:
    # Keep compact numerical reports, never binary build products or raw annual dumps.
    candidates=[]; omitted=[]
    for path in sorted(OUT.rglob('*')):
        if not path.is_file() or 'build' in path.relative_to(OUT).parts:continue
        rel=path.relative_to(OUT).as_posix()
        if path.suffix.lower() not in ('.json','.csv','.tsv','.log','.txt'):continue
        if path.stat().st_size>4*1024*1024:omitted.append(rel)
        else:candidates.append((path,rel))
    result['omittedOversizedReports']=omitted
    # Consolidate independently reported root findings and downstream checks.
    # A missing report is a blocked dependency, never an implicit PASS.
    matrix=OUT/'master'/'m01'/'M01-check-matrix.json'
    result['masterCheckMatrix']=json.loads(matrix.read_text()) if matrix.is_file() else {'status':'NOT_AVAILABLE','reason':'Master did not reach independent checks'}
    finding=OUT/'master'/'m01'/'M01-closure-findings.json'
    if finding.is_file():
        f=json.loads(finding.read_text())
        result['masterSourceBlockers']=[x for x in f.get('Findings',[]) if x.get('BlocksSourceClosure')]
    else:result['masterSourceBlockers']=None
    (OUT/'SUMMARY.json').write_text(json.dumps(result,indent=2)+'\n')
    with zipfile.ZipFile(OUT/'EVIDENCE.zip','w',zipfile.ZIP_DEFLATED) as z:
        z.write(OUT/'SUMMARY.json','SUMMARY.json')
        for path,rel in candidates:z.write(path,rel)
    print(json.dumps(result,indent=2))
sys.exit(1 if result['status']=='FAIL' else 0)
