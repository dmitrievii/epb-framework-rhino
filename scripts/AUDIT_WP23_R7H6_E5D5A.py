#!/usr/bin/env python3
"""Independent numerical reconstruction; does not call or import production C#."""
import csv, json, math, sys, calendar
from pathlib import Path
root, ev = map(Path, sys.argv[1:3]); checks=0

def load(p): return json.loads(p.read_text())
def ck(x, label):
    global checks
    checks+=1
    if not x: raise AssertionError(label)
def near(a,b,label,tol=1e-7): ck(math.isfinite(a) and math.isfinite(b) and abs(a-b)<=tol,label)
def maximum(a,b): return max(abs(x-y) for x,y in zip(a,b,strict=True))
def heating(loss,gain,a):
    g=gain/loss
    if g>2 or (g<=0 and gain>0):return 0.
    eta=a/(a+1) if abs(g-1)<=1e-12 else (1-g**a)/(1-g**(a+1)) if g>0 else 1.
    return loss-eta*gain

def cooling(loss,gain,a):
    g=gain/loss
    if abs(g)<=1e-12 or 1/g>2:return 0.
    eta=a/(a+1) if abs(g-1)<=1e-12 else (1-g**(-a))/(1-g**(-a-1)) if g>0 else 1.
    tau=15*(a-1); fc=1.4 if tau<=90 else 2.3-.01*tau if tau<=130 else 1.
    return fc*(gain-eta*loss)

direct=load(ev/'b8110.json'); monthly=annual=0; worst=0.; cases=[]
ck(direct['attemptedScenarioCount']==38 and direct['scenarioFailureCount']==0,'direct cardinality')
for case in direct['cases']:
    target=load(root/'validation/B8110_6_2_2025'/f"{case['caseId']}.json")['expected']
    pairs=[]
    for aa,bb in zip(case['heatingCases'],target['heatingCases'],strict=True):pairs.append((aa,bb,'monthlyHeatingDemandKWh','annualSpecificHeatingDemandKWhPerM2A'))
    if case.get('coolingDemand'):pairs.append((case['coolingDemand'],target['coolingDemand'],'monthlyCoolingDemandKWh','annualSpecificCoolingDemandKWhPerM2A'))
    for aa,bb in zip(case.get('externalCoolingDemand',[]),target.get('externalCoolingDemand',[]),strict=True):pairs.append((aa,bb,'monthlyExternalCoolingDemandKWh','annualSpecificExternalCoolingDemandKWhPerM3A'))
    for aa,bb,m,y in pairs:
        for v,t in zip(aa[m],bb[m],strict=True): near(v,t,'direct monthly display',.0050001);monthly+=1;worst=max(worst,abs(v-t))
        near(aa[y],bb[y],'direct annual display',.0050001);annual+=1
    if case.get('coolingDemand'):cases.append(dict(case=case['caseId'],maxDelta=maximum(case['coolingDemand']['monthlyCoolingDemandKWh'],target['coolingDemand']['monthlyCoolingDemandKWh'])))
ck((monthly,annual)==(456,38),'direct coverage')
rows=[load(ev/f'mode{i}/e5d5a-upstream.json') for i in (0,1)]
summary=[]; mismatches=[]; detail=[]
targets=load(root/'validation/H5057_2_2025/h5057-2-alpha12-targets.json')['variants']
for a,b in zip(*rows,strict=True):
    ident=(a['module'],a['variant'],a['climate']);ck(ident==(b['module'],b['variant'],b['climate']),'matched identity')
    for m in range(12):
        d=calendar.monthrange(2025,m+1)[1]; near(b['monthHours'][m],24*d,'calendar duration')
        for k in ('HeatTransferHeating','HeatTransferCooling','NumericalParameterHeating','NumericalParameterCooling'):near(a['demand'][k][m],b['demand'][k][m],k)
        for k in ('lightingHeating','lightingCooling','solarHeating','solarCooling'):near(a[k][m],b[k][m],k)
        for k in ('baseHeating','baseCooling','transmissionGainHeating'):near(a[k][m]*b['monthHours'][m],b[k][m]*a['monthHours'][m],k,1e-5)
        for x in (a,b):
            q=x['demand']; r=x['receipts'][m]; gh=x['baseHeating'][m]+x['lightingHeating'][m]+x['solarHeating'][m]+x['transmissionGainHeating'][m];gc=x['baseCooling'][m]+x['lightingCooling'][m]+x['solarCooling'][m]
            near(gh,r['BaseGainsKWh'],'base gains');near(gh+r['DhwGainKWh'],q['HeatGainsHeating'][m],'single gain');near(gc,q['HeatGainsCooling'][m],'cooling gains');
            near(heating(q['HeatTransferHeating'][m],gh,q['NumericalParameterHeating'][m]),r['BaseUsefulHeatingKWh'],'base heating')
            near(heating(q['HeatTransferHeating'][m],gh+r['DhwGainKWh'],q['NumericalParameterHeating'][m]),q['HeatingDemand'][m],'adjusted heating')
            near(cooling(q['HeatTransferCooling'][m],gc,q['NumericalParameterCooling'][m]),q['CoolingDemand'][m],'cooling')
            near(r['BaseUsefulHeatingKWh']-r['AdjustedUsefulHeatingKWh'],r['UsefulHeatingReductionKWh'],'gain reduction');ck(r['GainOwnershipClosed'] and r['AdjustedDemandClosed'],'ownership status')
            near(r['DhwExcludedDaysCandidate'],d if r['BaseUsefulHeatingKWh']>1e-12 else 0,'DHW excluded month');ck(r['HeatingMonthDisagreement']==(r['DhwExcludedDaysCandidate']!=r['ExistingDays']),'period disagreement')
        r=b['receipts'][m]
        if r['HeatingMonthDisagreement']:mismatches.append(dict(module=ident[0],variant=ident[1],climate=ident[2],month=m+1,baseUsefulHeating=r['BaseUsefulHeatingKWh'],adjustedUsefulHeating=r['AdjustedUsefulHeatingKWh'],existingDays=r['ExistingDays'],dhwExcludedCandidate=r['DhwExcludedDaysCandidate']))
        detail.append(dict(module=ident[0],variant=ident[1],climate=ident[2],month=m+1,legacyHours=a['monthHours'][m],candidateHours=b['monthHours'][m],legacyBaseCooling=a['baseCooling'][m],candidateBaseCooling=b['baseCooling'][m],legacyCooling=a['demand']['CoolingDemand'][m],candidateCooling=b['demand']['CoolingDemand'][m],legacyHeating=a['demand']['HeatingDemand'][m],candidateHeating=b['demand']['HeatingDemand'][m],dhwGain=r['DhwGainKWh']))
    entry=dict(module=ident[0],variant=ident[1],climate=ident[2],firstDivergence='InternalGainTimeBasis',annualCoolingLegacy=sum(a['demand']['CoolingDemand']),annualCoolingCandidate=sum(b['demand']['CoolingDemand']),daysLegacy=sum(r['ExistingDays'] for r in a['receipts']),daysCandidate=sum(r['ExistingDays'] for r in b['receipts']))
    if ident[0]=='H5057':
        t=targets[ident[1]-1]['targets'][ident[2].lower()];entry.update(qhStarLegacy=maximum(a['demand']['HeatingDemand'],t['QhStar']),qhStarCandidate=maximum(b['demand']['HeatingDemand'],t['QhStar']),qcLegacy=maximum(a['demand']['CoolingDemand'],t['Qc']),qcCandidate=maximum(b['demand']['CoolingDemand'],t['Qc']))
    summary.append(entry)
ck(len(summary)==16 and len(detail)==192,'matched branch coverage');ck(len(mismatches)==4,'candidate period discriminator')
for f in ('h5057-2-alpha32-production-results.json','h5058-2-alpha32-production-results.json'):
    for i in (0,1):ck(load(ev/f'mode{i}'/f)['passedVariants']==0,'no false admission')
census=[list(csv.DictReader((ev/f'census{i}/h5050-phase3.33-branch-comparison.csv').open())) for i in (0,1)]
changes=[]
for a,b in zip(*census,strict=True):
    ck((a['Id'],a['Climate'])==(b['Id'],b['Climate']),'H5050 paired identity')
    for k in ('EEB','PEB','NonRen','Ren','CO2'):near(float(a['Target'+k]),float(b['Target'+k]),'unchanged target')
    if a!=b:changes.append(dict(id=a['Id'],climate=a['Climate'],maxDeltaLegacy=float(a['MaxDelta']),maxDeltaCandidate=float(b['MaxDelta'])))
ck(len(census[0])==72 and len(changes)==10,'H5050 coverage and differences')
for i in (0,1):
    cr=list(csv.DictReader((ev/f'census{i}/h5050-phase3.33-case-census.csv').open()));ck(len(cr)==44 and all(x['StrictPart2Accepted']=='false' for x in cr),'H5050 no false admission')
with (ev/'first_divergence_monthly.csv').open('w') as f:
    w=csv.DictWriter(f,fieldnames=detail[0]);w.writeheader();w.writerows(detail)
out=dict(independentChecks=checks,monthlyReferencePassed=monthly,annualReferencePassed=annual,maxDirectMonthlyDeltaKWh=worst,directCooling=cases,pairedBranches=summary,dhwExcludedMonthDisagreements=mismatches,h5050ChangedBranches=changes,admission='HOLD')
(ev/'independent_audit.json').write_text(json.dumps(out,indent=2)+'\n');print(f'PASS {checks} independent checks; {monthly} monthly and {annual} annual direct cells; {len(summary)} matched branch pairs; statutory HOLD')
