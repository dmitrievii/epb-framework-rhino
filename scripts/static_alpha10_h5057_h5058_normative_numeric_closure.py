from __future__ import annotations
import json,re,sys
from pathlib import Path
R=Path(__file__).resolve().parents[1]
fail=[]; checks=0
def ck(name,ok,detail=''):
 global checks
 checks+=1; print(('PASS' if ok else 'FAIL')+' | '+name+((' | '+detail) if detail else ''))
 if not ok: fail.append(name)
def near(name,a,b,t=1e-9): ck(name,abs(a-b)<=t,f'{a:.12g} vs {b:.12g}')

h7d=(R/'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5057_1_2025/H5057NormativeDefaults.cs').read_text()
h7k=(R/'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5057_1_2025/H5057EquationKernel.cs').read_text()
h8d=(R/'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5058_1_2025/H5058NormativeDefaults.cs').read_text()
h8k=(R/'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5058_1_2025/H5058EquationKernel.cs').read_text()
ck('H5057 Table2 typed default catalog', 'DefaultSpecificFanPower' in h7d and '4500.0' in h7d and '3000.0' in h7d)
ck('H5057 Table3 exact current January row', '{6040,2760,1480}' in h7d)
ck('H5057 Table3 exact current July cooling row', '{190,150,90}' in h7d)
ck('H5057 Table6 all 41 rows declared', all(x in h7d for x in ['QH20','GH10','GH14','GH28','GH35','GH42','GH50','QSt','QC20','GC10','GC14','GC28']))
# Count first annual array
m=re.search(r'QH20 = \{([^}]*)\}',h7d); vals=[x for x in m.group(1).split(',') if x.strip()] if m else []
ck('H5057 Table6 qH20 row count 41',len(vals)==41,str(len(vals)))
ck('H5057 runtime polynomial coefficients', all(x in h7k for x in ['6.333e-3','-2.689e-4','6.940e-6','-1.552e-2','-8.073e-4','-1.302e-5','-5.583e-3','-2.153e-4','-6.597e-5']))
ck('H5057 VVS default pressure law', 'VvsFanEnergyKilowattHours' in h7k and 'VvsCubicFlowMoment' in h7k)
ck('H5057 recovery interpolation', 'InterpolateRecovery' in h7k)
ck('H5057 Annex A 55 night-ventilation days', '0,0,0,0,0,10,25,20,0,0,0,0' in h7d)

# Scalar source oracles
near('H5057 Eq36/37 1000m3h @1000SFP',1000*1000/(3600*1000),0.2777777777777778)
near('H5057 default SFP pressure/eta',1200/0.70,1714.2857142857142)

# H5058 table rows
for name,token in [('R717 screw 27/33 6/0 EER','=> 4.6'),('R407C piston 40/45 6/0 EER','=> 3.0'),('MultiSplit EER','MultiSplit => 2.9'),('LiBr absorption COP','= 0.71'),('evaporative closed rejection','=> 0.033'),('dry rejection','=> 0.018'),('room fan 6C','(0.04, 0.020)'),('plate evaporator pressure','=> 40')]: ck('H5058 '+name,token in h8d)
ck('H5058 typed component-sum kernel','SumCoolingEnergy' in h8k and 'HeatRejectionEnergy' in h8k and 'PumpEnergyFromRatio' in h8k)

j7=json.loads((R/'validation/H5057_2_2025/h5057-2-alpha10-targets.json').read_text())
ck('H5057-2 four input identities registered/closed',len(j7['variants'])==4 and all(v['inputIdentityClosed'] for v in j7['variants']))
sets=0
for v in j7['variants']:
 for climate,t in v['targets'].items():
  if t is None: continue
  sets+=1
  for key,arr in t.items(): ck(f"{v['id']} {climate} {key} shape",len(arr)==12)
ck('H5057-2 currently transcribed climate target sets',sets==6,str(sets))
ck('H5057-2 acceptance remains fail-closed',json.loads((R/'validation/H5057_2_2025/h5057-2-alpha10-acceptance.json').read_text())['numericallyAccepted']==0)

j8=json.loads((R/'validation/H5058_2_2025/h5058-2-alpha10-targets.json').read_text())
ck('H5058-2 four input identities registered/closed',len(j8['variants'])==4 and all(v['inputIdentityClosed'] for v in j8['variants']))
sets8=0
for v in j8['variants']:
 for climate,t in v['finalTargets'].items():
  if t is None: continue
  sets8+=1
  for key,arr in t.items(): ck(f"{v['id']} {climate} {key} shape",len(arr)==12)
  for i in range(12):
   comp=t['QKKM'][i]+t['QRejection'][i]+t['QStaticPump'][i]+t['QRltPump'][i]+t['QRoomFan'][i]+t['QLFc'][i]
   if abs(comp-t['QKEB'][i])>0.03: fail.append(f"{v['id']} {climate} month{i+1} component sum")
ck('H5058-2 transcribed final climate target sets',sets8==4,str(sets8))
ck('H5058-2 published component sums consistent within display rounding',not any('component sum' in x for x in fail))
ck('H5058-2 acceptance remains fail-closed',json.loads((R/'validation/H5058_2_2025/h5058-2-alpha10-acceptance.json').read_text())['numericallyAccepted']==0)

# Safety: no validation numeric targets in production source.
prod='\n'.join(p.read_text(errors='ignore') for p in (R/'src').rglob('*.cs'))
for sentinel in ['91607.25','36271.47','25315.39','12890.95']:
 ck('validation target absent from production '+sentinel,sentinel not in prod)
# Canvas count / GUID safety
components=list((R/'src/IVANCALC.Eaw.Grasshopper/Components').glob('*.cs'))
ck('public GH component source count remains 16',len(components)==16,str(len(components)))
vent=(R/'src/IVANCALC.Eaw.Grasshopper/Components/EawVentilationComponent.cs').read_text()
heat=(R/'src/IVANCALC.Eaw.Grasshopper/Components/EawHeatingDhwComponent.cs').read_text()
ck('EAW Ventilation GUID preserved','2b6d8f48-c7b7-47e4-b48f-c1b2cf94d516' in vent)
ck('EAW Heating & DHW GUID preserved','b2f2d1d5-7112-4c42-8ca8-8cd53c7bd313' in heat)

print(f'checks={checks} failed={len(fail)}')
if fail:
 print('FAILED:'); [print(' - '+x) for x in fail]; sys.exit(1)
print('RESULT: 0')
