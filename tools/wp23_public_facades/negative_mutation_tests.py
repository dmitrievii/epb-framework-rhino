#!/usr/bin/env python3
"""Prove that source gates reject 4 independent compatibility regressions."""
import argparse, json, pathlib, shutil, subprocess, sys, tempfile
p=argparse.ArgumentParser();p.add_argument('--source',required=True);p.add_argument('--baseline',required=True);p.add_argument('--output');a=p.parse_args()
src=pathlib.Path(a.source)
mutations=[
 ('redirect-changed', 'src/IVANCALC.Eaw.Grasshopper/Runtime/Identity/SystemSetIdentityFacade.cs',
     'Identity.SystemSetIdentity.FromLegacyName(name)', 'Identity.SystemSetIdentity.CreateProjectId()'),
 ('data-transfer-name-changed','src/IVANCALC.Eaw.Grasshopper/Runtime/Heating/HeatGenerationCapacityResolver.cs',
     'EawGenerationCapacityEnvelope Resolve', 'EawGenerationCapacityEnvelope ResolveAltered'),
 ('grasshopper-guid-source-changed','src/IVANCALC.Eaw.Grasshopper/Components/Systems/ZoneManagerAndAssignmentComponents.cs',
     'ComponentGuid','ComponentGuidBroken'),
 ('internal-callsite-changed','src/IVANCALC.Eaw.Grasshopper/Runtime/Coupling/BuildingEnergyCalculationCoordinator.cs',
     'En15316Part48HourlyGenerationAdapter.FromCalculate', 'En15316Part48HourlyGenerationAdapter.FromElsewhere')]
results=[]
with tempfile.TemporaryDirectory(prefix='r4b-mut-') as t:
  temp=pathlib.Path(t)
  # Copy changed source candidate once; mutate each target and restore it.
  shutil.copytree(src,temp/'candidate')
  work=temp/'candidate';gate=work/'tools/wp23_public_facades/verify_batch.py'
  for label,relative,old,new in mutations:
    target=work/relative;content=target.read_bytes();original=content.decode('utf-8')
    if old not in original:raise SystemExit('missing mutation target '+label)
    target.write_text(original.replace(old,new,1),encoding='utf-8')
    proc=subprocess.run([sys.executable,str(gate),'--source',str(work),'--baseline',a.baseline],capture_output=True,text=True,timeout=30)
    target.write_bytes(content)
    ok=proc.returncode != 0 and 'STATIC GATE FAIL' in proc.stderr
    results.append({'fault':label,'expected':'REJECT','result':'PASS' if ok else 'FAIL','reason':proc.stderr.strip()[-220:]})
    if not ok:raise SystemExit('fault not rejected '+label)
    print('PASS',label)
if a.output:pathlib.Path(a.output).write_text(json.dumps(results,indent=2)+'\n')
print('FAULTS',len(results),'/',len(results),'REJECTED')
