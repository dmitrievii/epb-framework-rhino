#!/usr/bin/env python3
"""Run seven deterministic negative mutations against the fail-closed Batch D source gate."""
from pathlib import Path
import shutil,tempfile,sys,json
from static_gate import verify
if len(sys.argv)!=4:raise SystemExit('negative_gate.py <batch_c_zip> <candidate_root> <proof.json>')
base=Path(sys.argv[1]);src=Path(sys.argv[2]);out=Path(sys.argv[3]);r='src/IVANCALC.Eaw.Grasshopper/'
mutations=[
 ('legacy_api_signature',r+'Runtime/Standards/EN15316/En15316Part4BoilerPhysicalRuntime.cs','public static double InterpolatedPower','public static int InterpolatedPower'),
 ('canonical_physical_body',r+'Runtime/Generation/En15316BoilerPhysicalCalculator.cs','?atZero+loadFraction','?atZero+0+loadFraction'),
 ('nested_dto',r+'Runtime/Standards/EN15316/En15316Part42HeatPumpNumericalRuntime.cs','record PointResult(','record PointResultAltered('),
 ('gh_component_guid_or_port',r+'Components/Systems/ZoneManagerAndAssignmentComponents.cs','public','public /*unsafe mutation*/'),
 ('goo_serialization_contract',r+'Goo/EawEn15316Part42HeatPumpContracts.cs','public sealed record','public /*invalid DTO change*/ sealed record'),
 ('internal_caller_unreviewed_change',r+'Runtime/Coupling/BuildingEnergyCalculationCoordinator.cs','var en4Physical=','var en4Physical= /*unreviewed mutation*/'),
 ('existing_project_metadata',r+'IVANCALC.Eaw.Grasshopper.csproj','<Project Sdk=', '<Project /*mutated*/ Sdk=')
]
with tempfile.TemporaryDirectory(prefix='r4d_faults_') as td:
    root=Path(td)/'candidate';shutil.copytree(src,root,ignore=shutil.ignore_patterns('bin','obj','__pycache__','*.pyc'))
    records=[]
    for label,rel,find,replacement in mutations:
        p=root/rel;old=p.read_text()
        if find not in old:raise AssertionError('fault anchor missing '+label)
        p.write_text(old.replace(find,replacement,1))
        try:
            verify(base,root)
        except AssertionError as ex:
            records.append({'fault':label,'rejected':True,'reason':str(ex)})
        else:raise AssertionError('SOURCE GATE ACCEPTED CORRUPTION: '+label)
        finally:p.write_text(old)
    out.write_text(json.dumps({'status':'PASS','negative_tests':len(records),'records':records},indent=2)+'\n')
    print('WP23 R4D negative gate',len(records),'/',len(mutations),'PASS')
