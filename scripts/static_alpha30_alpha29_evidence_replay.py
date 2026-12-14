from pathlib import Path
import json, sys, math
R=Path(__file__).resolve().parents[1]
checks=[]
def ck(n,c,detail=''): checks.append((n,bool(c),detail))
def replay(snapshot):
    out=[]
    for ql,qg,g,eta,fc in zip(snapshot['HeatTransferCooling'],snapshot['HeatGainsCooling'],snapshot['GainLossRatioCooling'],snapshot['UtilizationFactorCooling'],snapshot['CoolingCorrectionFactor']):
        if abs(g) <= 1e-12 or 1.0/g > 2.0:
            out.append(0.0)
        else:
            out.append(fc*(qg-eta*ql))
    return out
def maxd(a,b): return max(abs(x-y) for x,y in zip(a,b))

r57=json.loads((R/'artifacts/h5057-2-alpha29-user-production-results.json').read_text())
r58=json.loads((R/'artifacts/h5058-2-alpha29-user-production-results.json').read_text())
t57=json.loads((R/'validation/H5057_2_2025/h5057-2-alpha12-targets.json').read_text())
bfix=json.loads((R/'validation/B8110_6_2_2025/B8110_6_2_NWG_V1.json').read_text())
target57={v['variant']:v for v in t57['variants']}

v1_58=next(x for x in r58['results'] if x['Variant']==1)
ref58=next(x for x in v1_58['Climates'] if x['Climate']=='reference')
pred=replay(ref58['B8110'])
expected=bfix['expected']['coolingDemand']['monthlyCoolingDemandKWh']
d=maxd(pred,expected)
ck('alpha29 snapshot replay closes B8110 NWG V1 reference cooling displayed values',d<=0.0050001,f'maxDelta={d:.12f} kWh')

v1_57=next(x for x in r57['results'] if x['Variant']==1)
for climate in ['reference','site']:
    row=next(x for x in v1_57['Climates'] if x['Climate']==climate)
    pred=replay(row['B8110'])
    exp=target57[1]['targets'][climate]['Qc']
    d=maxd(pred,exp)
    ck(f'alpha29 snapshot replay closes H5057 V1 {climate} Qc',d<=0.0050001,f'maxDelta={d:.12f} kWh')

# The critical shoulder-month values demonstrate that the correction is caused by
# branch eligibility, not by changing eta, gains, losses, correction factor or oracle.
refrow=next(x for x in v1_57['Climates'] if x['Climate']=='reference')
refpred=replay(refrow['B8110'])
ck('reference April replay rounds to 11944.95',round(refpred[3],2)==11944.95,f'actual={refpred[3]:.12f}')
ck('reference October replay rounds to 4583.73',round(refpred[9],2)==4583.73,f'actual={refpred[9]:.12f}')

failed=[x for x in checks if not x[1]]
for n,c,d in checks: print(('PASS | ' if c else 'FAIL | ')+n+((' | '+d) if d else ''))
print(f'alpha30 alpha29-evidence replay: {len(checks)-len(failed)}/{len(checks)} PASS')
if failed: print('FAILED:', ' || '.join(x[0] for x in failed))
sys.exit(1 if failed else 0)
