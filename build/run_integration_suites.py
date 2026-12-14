#!/usr/bin/env python3
"""Run independently owned new suites after managed build. Baseline has none yet.
Each work package owns one directory and its suite.json; no shared manifest edits.
Executable suites must assert real outputs and return nonzero on any failure.
"""
import datetime, json, os, pathlib, re, shutil, subprocess, sys, zipfile
ROOT=pathlib.Path(__file__).resolve().parents[1]
SUITES=ROOT/'validation/suites/monthly-integration'; OWNERS={'ventilation','heating','cooling','model','master'}
REFS=ROOT/'src/IVANCALC.Eaw.Grasshopper/bin/amd64/Release/net8.0'; D=os.environ.get('DOTNET','dotnet')
OUT=ROOT/'runs/integration'/datetime.datetime.now(datetime.timezone.utc).strftime('%Y%m%dT%H%M%S_%fZ');OUT.mkdir(parents=True,exist_ok=False)
result={'status':'NO_NEW_SUITES_IMPLEMENTED','nativeRhino':'NOT_RUN','newStatutoryMultiAhuAdmission':'NOT_ESTABLISHED_BY_RUNNER','suites':{}}
def need(c,m):
    if not c:raise RuntimeError(m)
def run(argv,log):
    with log.open('wb') as f:r=subprocess.run([str(x) for x in argv],cwd=ROOT,stdout=f,stderr=subprocess.STDOUT)
    need(r.returncode==0,f'Command failed: {log}')
try:
    configs=sorted(SUITES.glob('*/suite.json'))
    for cfg in configs:
        owner=cfg.parent.name
        try:
            owner=cfg.parent.name;need(owner in OWNERS,'Unregistered suite owner '+owner)
            m=json.loads(cfg.read_text());need(set(m)=={'project','assembly'},'Invalid suite.json: '+str(cfg))
            project=(cfg.parent/m['project']).resolve();need(project.is_relative_to(cfg.parent.resolve()) and project.suffix=='.csproj' and project.is_file(),'Invalid suite project')
            dll=m['assembly'];need(isinstance(dll,str) and re.fullmatch(r'[A-Za-z0-9_.-]+\.dll',dll),'Invalid suite assembly')
            need((REFS/'IVANCALC.Eaw.Grasshopper.dll').is_file(),'Managed build required first')
            dest=OUT/owner;dest.mkdir();b=dest/'build';b.mkdir()
            run([D,'build',project,'-c','Release','-o',b,f'-p:ReferenceRoot={REFS}','-p:UseSharedCompilation=false'],dest/'build.log')
            for f in REFS.glob('*.dll'):shutil.copyfile(f,b/f.name)
            need((b/dll).is_file(),'Missing suite assembly')
            run([D,b/dll,ROOT,dest],dest/'test.log');result['suites'][owner]={'status':'PASS_EXECUTABLE','project':str(project.relative_to(ROOT))}
        except Exception as ex:
            result['suites'][owner]={'status':'FAIL','error':str(ex)}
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
    (OUT/'SUMMARY.json').write_text(json.dumps(result,indent=2)+'\n')
    with zipfile.ZipFile(OUT/'EVIDENCE.zip','w',zipfile.ZIP_DEFLATED) as z:
        z.write(OUT/'SUMMARY.json','SUMMARY.json')
        for path,rel in candidates:z.write(path,rel)
    print(json.dumps(result,indent=2))
sys.exit(1 if result['status']=='FAIL' else 0)
