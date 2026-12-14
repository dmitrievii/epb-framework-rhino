#!/usr/bin/env python3
"""Source contracts only. Does not claim a compiled, numerically executed H5056 test."""
from pathlib import Path
import json, re
root=Path(__file__).resolve().parents[1]
std=root/'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025'
gh=root/'src/IVANCALC.Eaw.Grasshopper/Runtime/Host/BuildingModelComponentRuntime.cs'
checks=[]
def check(label,yes):
    checks.append((label,bool(yes)))
    if not yes: print('FAIL', label)
def source(f):return (std/f).read_text()
physical=source('H5056DhwLossCatalog.cs')
pre=source('H5056HeatingDhwCalculator.cs')
post=source('H5056FullSystemCalculator.cs')
loss=source('H5056DhwLossCalculator.cs')
hp=source('H5056HeatPumpGenerationCalculator.cs')
sem=source('H5056HeatPumpSourceSemantics.cs')
bridge=gh.read_text()
record=source('H5056HeatingDhwContracts.cs')
check('typed DHW topology declaration','record H5056DhwPhysicalTopology(' in physical)
check('generator owner required','EAW-H5056-DHW-OWNER-001' in physical)
check('exactly one attached DHW topology per definition','public H5056DhwPhysicalTopology? DhwTopology' in record)
check('circulation length requires circulation','EAW-H5056-DHW-CIRC-001' in physical)
for dim in ['DistributionLengthMetres','RiserLengthMetres','BranchLengthMetres','CirculationDistributionLengthMetres','CirculationRiserLengthMetres','StorageVolumeLitres']:
 check('actual DHW dimension '+dim, ('public double? '+dim) in physical and ('row.'+dim) in loss)
check('pre-solver consumes typed DHW row', 'definition.DhwTopology?.Validate().LossInput' in pre)
check('post-solver consumes typed DHW row', 'definition.DhwTopology?.Validate().LossInput' in post)
check('advanced without StageD selections participates', 'systems.StageDSelections ?? new EawStageDSystemsSelectionSet' in bridge)
check('only one DHW owner for exact zone set', 'EAW-STAGED-H5056-007' in bridge)
check('fail closed unsupported twin generators', 'EAW-STAGED-H5056-008' in bridge)
check('fail closed orphan DHW', 'EAW-STAGED-H5056-011' in bridge)
check('shared generator linked to same physical equipment', 'StageDGeneratorIdentity(dd.Generator)' in bridge)
check('bridge materializes typed DHW system', 'StorageTopology = topology, DhwTopology = physicalDhw' in bridge)
check('independent electric DHW explicitly distinguished', 'H5056DhwGeneratorConnection.IndependentDirectElectric' in bridge)
check('historical electric DHW tank replaced on shared HP', 'OIB RL6:2025 §8.2 shared HP indirect' in bridge)
check('generic gas heat pump not invented as absorption', 'EAW-H5056-HP-GAS-TECH-001' in hp)
check('reference f0 kept separate from project', 'OIB reference f0=0.36 is NOT applied' in post)
check('source-specific Table41 year', 'PeriodFromConstructionYear' in sem and 'PeriodFromConstructionYear(year)' in post)
check('one compressor interval model', 'ResolveJoint(' in hp and 'ResolveJoint(' in sem)
check('two different sink temperatures', 'heatingFlowTemperatureCelsius' in hp and 'dhwSinkTemperatureCelsius' in hp)
check('joint cumulative compressor capacity errors surfaced', 'EAW-H5056-HP-SHARED-CAPACITY-001' in sem)
check('joint runtime source status not certified', 'source closure remains pending' in hp or 'NOT claimed source-closed' in hp)
check('no generic electric DHW generated for shared HP', 'if (sharedHeatingDhwGenerator)' in hp and 'electricTw[month] = hp.ElectricityDhw' in hp)
check('repair9 dotnet runtime tests present', (root/'tools/IVANCALC.Eaw.H5056.Repair9Regression/Program.cs').is_file())
check('repair9 Windows release gate present', (root/'scripts/RUN_H5056_REPAIR9_GATE.ps1').is_file())
check('coldload census includes same 133 components', len(json.loads((root/'specification/phase7_23/phase7_23_12_repair9_dhw_joint_hp_monolithic_component_snapshot.json').read_text())['concreteComponentTypes'])==133)
check('existing GH ComponentGuid unchanged', 'ComponentGuid' in (root/'src/IVANCALC.Eaw.Grasshopper/Components/Systems/ZoneManagerAndAssignmentComponents.cs').read_text())
check('coldload runner sees repair9 census','phase72312Repair9Census' in (root/'tests/IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests/Program.cs').read_text())
for f in [*std.glob('H5056*.cs'),gh]:
 if f.name not in {'H5056HeatPumpGenerationCalculator.cs','H5056HeatPumpSourceSemantics.cs','H5056DhwLossCatalog.cs','H5056HeatingDhwCalculator.cs','H5056FullSystemCalculator.cs','H5056HeatingDhwContracts.cs','H5056DhwLossCalculator.cs','BuildingModelComponentRuntime.cs'}: continue
 s=f.read_text()
 # approximate delimiter sanity, not C# compilation
 body=re.sub(r'//[^\n]*','',s); body=re.sub(r'@?"(?:\\.|[^"\\])*"','""',body)
 for a,b in [('(',')'),('{','}'),('[',']')]:
  check(f'{f.name}: {a}{b} lexical counts',body.count(a)==body.count(b))
payload={'scope':'source_only_uncompiled','passed':sum(ok for _,ok in checks),'failed':sum(not ok for _,ok in checks),'checks': [{'name':n,'pass':ok} for n,ok in checks]}
(root/'docs/REPAIR9_STATIC_REGRESSION.json').write_text(json.dumps(payload,ensure_ascii=False,indent=2)+'\n')
print(f"Repair9 static source checks {payload['passed']}/{len(checks)} PASS; failed={payload['failed']} (not a compiled/numerical test)")
if payload['failed']: raise SystemExit(1)
