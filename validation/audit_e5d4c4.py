"""Independent arithmetic reconstruction; no C# or production module imports."""
import calendar
import datetime as dt
import json
import math
import sys
from collections import Counter

j = json.load(open(sys.argv[1], encoding='utf-8'))
checks = Counter()
def equal(a, b, group):
    if isinstance(b, bool) or b is None or isinstance(b, str):
        assert a == b, (group, a, b)
    else:
        assert math.isfinite(a) and math.isclose(a, b, rel_tol=1e-9, abs_tol=1e-8), (group, a, b)
    checks[group] += 1

x_values = [.140,.130,.115,.105,.100,.095,.090,.090,.095,.110,.125,.140]
for case in j['solar']:
    p, months, result = case['plant'], case['months'], case['result']
    eta0, a1, storage_base = [(0.8,4.1,40),(0.8,3.5,50),(.77,1.9,70)][p['Type']]
    coverage = p['StorageDesignCoveragePercent']
    liters_per_m2 = storage_base + coverage - 20
    combined = p['Service'] in (2,3)
    cap_frac = ([[.20,.50],[.05,.30]][p['Building']][p['Tank']]) if combined else None
    cap = cap_frac*sum(m['HeatingNeed']+m['DhwNeed'] for m in months if m['InHeatingPeriod']) if combined else None
    raw=[]
    for m in months:
        a = p['ApertureM2'] if combined and m['InHeatingPeriod'] else min(p['ApertureM2'], p['ConnectedLitres']/liters_per_m2)
        eta = eta0-a1*x_values[m['Month']-1]
        gross = a*m['PlaneKWhM2']*m['Horizon']*eta
        applied = min(.95*gross,m['PipeLossKWh'])
        net = max(0,.95*gross-m['PipeLossKWh'])
        heat, dhw = m['HeatingNeed'] if p['Service'] != 1 else 0, m['DhwNeed'] if p['Service'] != 0 else 0
        if p['Service'] == 3:
            h = min(net,heat); d = min(net-h,dhw)
        else:
            d = min(net,dhw); h = min(net-d,heat)
        raw.append(dict(Month=m['Month'],AreaM2=a,Efficiency=eta,Gross=gross,ControlLoss=.05*gross,RequestedPipeLoss=m['PipeLossKWh'],AppliedPipeLoss=applied,Net=net,Heating=h,Dhw=d,Unused=net-h-d,CapCurtailment=0))
    total=sum(r['Heating']+r['Dhw'] for r,m in zip(raw,months) if m['InHeatingPeriod'])
    scale=min(1,cap/total) if combined and total>0 else 1
    for r,m,actual in zip(raw,months,result['Months']):
        if m['InHeatingPeriod']:
            r['CapCurtailment']=(r['Heating']+r['Dhw'])*(1-scale)
            r['Heating']*=scale; r['Dhw']*=scale
        for k,v in r.items(): equal(actual[k],v,'solar_month')
    equal(result['HeatingPeriodCap'],cap,'solar_cap')
    equal(result['CapScale'],scale,'solar_cap')
    equal(result['MonthlyCapAllocationSourceClosed'],scale==1,'solar_cap')

for case in j['pv']:
    for a,r in zip(case['arrays'],case['result']):
        pr=[.76,.80,.82][a['Mounting']]; factor=pr*a['Horizon']*a['PlaneKWhM2']
        for suffix in ['SolG','Komp','Opt']: equal(r['Gross'+suffix],factor*a['Peak'+suffix],'pv_generation')
        equal(r['Gross'],factor*sum(a['Peak'+s] for s in ['SolG','Komp','Opt']),'pv_generation')
        equal(r['DeviceId'],a['DeviceId'],'pv_generation')
for c in j['legal']:
    cap=[[.60,.70],[.70,.80]][c['usage']][int(c['battery'])]
    demand=c['demand']; gross=c['sol']+c['komp']+c['opt']; max_yield=demand*cap; komp=min(c['komp'],max_yield); total=min(gross,max_yield)
    equal(c['xmax'],cap,'legal')
    for k,v in dict(Demand=demand,Coverable=max_yield,CompensationNet=komp,TotalNet=total,DemandAfterCompensation=demand-komp,DemandAfterTotal=demand-total,LegalExport=.8*(gross-total)).items(): equal(c['result'][k],v,'legal')
    equal(c['technicalImport'],max(0,demand*.4-gross),'legal')
for c in j['dispatch']:
    bat=c['battery']; year=c['year']; timing=c['timing']; chp=c['chpOn']; soc=3 if bat else 0
    equal(c['InitialBatteryKilowattHours'],soc,'dispatch')
    for m,actual in enumerate(c['storage'],1):
        opening=soc; totals=Counter()
        for day in range(calendar.monthrange(year,m)[1]):
            for hour in range(24):
                demand=2 if (8<=hour<16 if timing==0 else 16<=hour<24) else 0
                pv=2 if 8<=hour<16 else 0; cog=1 if chp and 10<=hour<14 else 0
                surplus=pv+cog-demand; charge=discharge=loss=0
                if surplus>=0:
                    if bat:
                        charge=min(surplus,3,max(0,(10-soc)/.9)); soc+=.9*charge; loss=charge*.1
                    export=surplus-charge; imp=0
                else:
                    if bat:
                        discharge=min(-surplus,3,soc*.85); soc-=discharge/.85; loss=discharge*(1/.85-1)
                    export=0; imp=-surplus-discharge
                for key,val in dict(Charge=charge,Discharge=discharge,Loss=loss,GridImport=imp,GridExport=export,PvExportLower=max(0,export-cog),PvExportUpper=min(export,pv)).items(): totals[key]+=val
        equal(actual['YearMonth'],f'{year}-{m:02d}','dispatch')
        equal(actual['OpeningSoc'],opening,'dispatch'); equal(actual['ClosingSoc'],soc,'dispatch')
        for key,val in totals.items(): equal(actual[key],val,'dispatch')
        equal(actual['Residual'],0,'dispatch')
    equal(c['FinalBatteryKilowattHours'],soc,'dispatch')
summary=dict(checks=sum(checks.values()),groups=dict(checks),status='PASS')
print(json.dumps(summary,indent=2))
if len(sys.argv)>2:
    with open(sys.argv[2],'w') as f: json.dump(summary,f,indent=2)
