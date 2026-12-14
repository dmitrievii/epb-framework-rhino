#!/usr/bin/env python3
from pathlib import Path
import json, re, sys, math

root=Path(__file__).resolve().parents[1]
checks=[]
def check(name, ok, detail=''):
    checks.append((name,bool(ok),detail))
    print(('PASS' if ok else 'FAIL')+' | '+name+((' | '+detail) if detail else ''))

def nums(block):
    return [float(x) for x in re.findall(r'(?<![A-Za-z_])[-+]?\d+(?:\.\d+)?(?:[Ee][-+]?\d+)?', block)]

# H5057 Tables 7-18 exact source matrix.
cat=(root/'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5057_1_2025/H5057MonthlyProcessCharacteristicCatalog.cs').read_text()
m=re.search(r'private static readonly double\[\] Values\s*=\s*\{(.*?)\n\s*\};',cat,re.S)
vals=nums(m.group(1)) if m else []
check('H5057 Tables 7-18 source values',len(vals)==5904,f'values={len(vals)}')
check('H5057 monthly dimensions', all(x in cat for x in ['MonthCount = 12','FieldCount = 12','VariantCount = 41','SourceValueCount = MonthCount * FieldCount * VariantCount']))
# Selected anti-shift anchors.
def raw(month, field, variant): return vals[(month*12+field)*41+(variant-1)]
if len(vals)==5904:
    anchors={(0,0,1):2807,(0,7,24):1180,(2,9,1):7,(7,8,1):355,(11,7,33):1817}
    for k,v in anchors.items(): check(f'H5057 anchor m{1+k[0]} f{1+k[1]} v{k[2]}',raw(*k)==v,f'{raw(*k):g}')

# Annual Table 6 residual audit; monthly tables are printed integer rows and differ only by rounding.
defaults=(root/'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5057_1_2025/H5057NormativeDefaults.cs').read_text()
annual_names=['QH20','GH10','GH14','GH28','GH35','GH42','GH50','QSt','QC20']
annual=[]
for name in annual_names:
    mm=re.search(rf'private static readonly double\[\] {name}\s*=\s*\{{(.*?)\}};',defaults,re.S)
    annual.append(nums(mm.group(1)) if mm else [])
# GC arrays are constant blocks in source.
annual += [
    [523]*5+[489]*9+[108]*9+[489]*9+[108]*9,
    [410]*5+[393]*9+[179]*9+[393]*9+[179]*9,
    [123]*5+[153]*9+[471]*9+[153]*9+[471]*9,
]
if len(vals)==5904 and all(len(a)==41 for a in annual):
    maxima=[]
    for f in range(12):
        diffs=[]
        for v in range(41):
            s=sum(vals[(mo*12+f)*41+v] for mo in range(12))
            diffs.append(abs(s-annual[f][v]))
        maxima.append(max(diffs))
    check('H5057 Tables 7-18 vs annual Table 6 rounding residual',max(maxima)<=3,f'field-max={maxima}')
else:
    check('H5057 annual residual inputs',False)

rlt=(root/'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5057_1_2025/H5057RltCalculator.cs').read_text()
check('H5057 production uses monthly catalog','H5057MonthlyProcessCharacteristicCatalog.GetYear' in rlt)
check('H5057 heat-recovery support interpolation','InterpolateHeatRecoveryCharacteristics' in rlt and 'InterpolateRecovery' in rlt)
check('H5057 validation lookup absent','validation/H5057_2_2025' not in rlt and 'H5057-V' not in rlt)

# H5058 section 5.5 and full curve surface.
pl=(root/'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5058_1_2025/H5058PartLoadCatalog.cs').read_text()
curves={}
for key,arr in re.findall(r'\["([A-Z]+|I|II|III|IV|V|VI|VII)"\]\s*=\s*new\[\]\s*\{([^}]*)\}',pl):
    curves[key]=nums(arr)
check('H5058 part-load curves A-G + I-VII',set(curves)==set(list('ABCDEFG')+['I','II','III','IV','V','VI','VII']),f'curves={len(curves)}')
check('H5058 10 bins per curve',len(curves)==14 and all(len(v)==10 for v in curves.values()))
if curves:
    check('H5058 curve D 10% anchor',abs(curves['D'][0]-1.34)<1e-12)
    check('H5058 curve II 40% anchor',abs(curves['II'][3]-1.20)<1e-12)
    check('H5058 curve V 70% anchor',abs(curves['V'][6]-1.05)<1e-12)
    check('H5058 curve VII 30% anchor',abs(curves['VII'][2]-1.00)<1e-12)
contracts=(root/'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5058_1_2025/H5058Contracts.cs').read_text()
for token in ['AirCooledA','AirCooledB','AirCooledC','OnOffSingleZoneD','AirCooledE','AirCooledF','AirCooledG','WaterCooledI','PistonScrollMultistageII','WaterCooledIII','WaterCooledIV','ScrewSlideSingleStageV','WaterCooledVI','LibrAbsorptionVII']:
    check('H5058 executable part-load '+token,token in contracts and token in pl)
kernel=(root/'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5058_1_2025/H5058EquationKernel.cs').read_text()
for token in ['CoolingPeriodFractions','(a+1.0)/a','NearestPositiveCyclic','CoolingDays']:
    check('H5058 §5.5 '+token,token in kernel)
calc=(root/'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5058_1_2025/H5058CoolingCalculator.cs').read_text()
check('H5058 PLVav requires 10-bin histogram','PartLoadHistogram' in calc and 'WeightedMean' in calc and 'hasNormativeHistogram' in calc)
check('H5058 validation lookup absent','validation/H5058_2_2025' not in calc and 'H5058-V' not in calc)

# Validation-only target completeness. Exact missing tables remain fail-closed.
h57=json.loads((root/'validation/H5057_2_2025/h5057-2-alpha11-targets.json').read_text())
h58=json.loads((root/'validation/H5058_2_2025/h5058-2-alpha11-targets.json').read_text())
def target_count(doc,key):
    return sum(1 for v in doc['variants'] for climate in ('reference','site') if v[key][climate] is not None)
check('H5057 validation identities 4/4',sum(v['inputIdentityClosed'] for v in h57['variants'])==4)
check('H5057 exact target sets transcribed',target_count(h57,'targets')==7,'7/8; V3 site remains unavailable')
check('H5057 acceptance fail-closed',h57['summary']['numericallyAcceptedVariants']==0)
check('H5058 validation identities 4/4',sum(v['inputIdentityClosed'] for v in h58['variants'])==4)
check('H5058 exact final target sets transcribed',target_count(h58,'finalTargets')==4,'4/8; revised 2025 tables unavailable in current extraction')
check('H5058 acceptance fail-closed',h58['summary']['numericallyAcceptedVariants']==0)

failed=[x for x in checks if not x[1]]
print(f'checks={len(checks)} failed={len(failed)}')
if failed:
    print('FAILED: '+', '.join(x[0] for x in failed),file=sys.stderr)
    sys.exit(1)
