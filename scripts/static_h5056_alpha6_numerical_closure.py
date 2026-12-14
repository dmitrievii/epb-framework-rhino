#!/usr/bin/env python3
import json,re,sys,hashlib
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1]
checks=[]
def ck(name,ok,detail=''):
 checks.append((name,bool(ok),detail))

kernel=(ROOT/'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056NormativeEquationKernel.cs').read_text()
full=(ROOT/'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056FullSystemCalculator.cs').read_text()
defs=(ROOT/'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056NormativeDefaults.cs').read_text()
coverage=(ROOT/'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056NormativeCoverage.cs').read_text()
tests=(ROOT/'tests/IVANCALC.Eaw.H5056.Validation.Tests/Program.cs').read_text()
corpus=json.loads((ROOT/'validation/H5056_2_2025/full/h5056-2-numerical-closure-corpus.json').read_text())
accept=json.loads((ROOT/'validation/H5056_2_2025/full/h5056-2-alpha6-acceptance.json').read_text())

ck('Eq.19 kernel exists','Eq19HeatingGainLossRatio' in kernel)
ck('Eq.14 split kernel exists','Eq14MonthlyHeatingEnergyDemand' in kernel)
ck('full solver uses Eq.19','Eq19HeatingGainLossRatio' in full)
ck('full solver uses Eq.15','Eq15MonthlyHeatingEnergyDemand' in full)
ck('full solver uses Eq.16','Eq16MonthlyDhwHeatingEnergyDemand' in full)
ck('full solver uses Eq.14','Eq14MonthlyHeatingEnergyDemand' in full)
ck('former additive HEB shortcut removed','requiredH + requiredTw + genH[i] + genTw[i]' not in full)
ck('DHW recoverable double-count guard present','building.HeatGainsHeating[i] - pre.RecoverableDhwLossesKilowattHours[i]' in full)
ck('full-system candidate defaults not source-closed',',true,"H 5056-2' not in defs)
ck('coverage full flag still requires numerical acceptance','H5056HeatingDhwCatalog.All.All(x => x.H5056_2NumericallyAccepted)' in coverage)
ck('compiled production runner wired','H5056_NUMERICAL_CLOSURE' in tests and 'At2025EawCalculationOrchestrator' in tests)
ck('validation corpus has 35 current full-HEB cases',len(corpus['cases'])==35,str(len(corpus['cases'])))
ck('20 Fall1/Fall3 cases materialized for compiled execution',sum(x['upstreamStatus'].startswith('READY_') for x in corpus['cases'])==20)
ck('10 Fall2 cases correctly blocked on reference scenario',sum(x['upstreamStatus']=='BLOCKED_REFERENCE_SCENARIO' for x in corpus['cases'])==10)
ck('acceptance remains false in packaging environment',accept['closure']['IsFullNormativeCoverage'] is False)
ck('no compiled production result falsely claimed',accept['runtime']['compiledProductionResultsPresent'] is False)
# target leakage guard
src='\n'.join(p.read_text(errors='ignore') for p in (ROOT/'src').rglob('*.cs'))
leaks=[x['id'] for x in corpus['cases'] if x['id'] in src]
ck('validation case IDs absent from production source',not leaks,','.join(leaks))
# compact GH API: component implementation files should remain identical to alpha5 baseline if baseline tree exists
old=Path('/mnt/data/eaw_alpha5_work/IVANCALC_Eaw_v0_6_0_alpha_5_h5056_normative_closure/src/IVANCALC.Eaw.Grasshopper/Components')
new=ROOT/'src/IVANCALC.Eaw.Grasshopper/Components'
if old.exists():
 names=sorted(p.name for p in new.glob('*.cs'))
 dif=[]
 for n in names:
  if (old/n).exists() and hashlib.sha256((old/n).read_bytes()).digest()!=hashlib.sha256((new/n).read_bytes()).digest(): dif.append(n)
 ck('public GH component source files unchanged from alpha5',not dif,','.join(dif))

failed=[x for x in checks if not x[1]]
lines=[('PASS' if not failed else 'FAIL')+' — IVANCALC EAW v0.6.0-alpha.6 H 5056 numerical-closure static audit']
for n,ok,d in checks: lines.append(('PASS' if ok else 'FAIL')+' | '+n+((' | '+d) if d else ''))
out=ROOT/'artifacts/h5056-alpha6-static-audit.txt'; out.write_text('\n'.join(lines)+'\n')
print('\n'.join(lines))
sys.exit(1 if failed else 0)
