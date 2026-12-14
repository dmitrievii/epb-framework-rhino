#!/usr/bin/env python3
"""Reconstruct non-posting process boundary receipts without importing C# code."""
import csv,json,math,sys
from pathlib import Path
root,ev=map(Path,sys.argv[1:3]); old=Path(sys.argv[3]) if len(sys.argv)>3 else None
j=json.loads((ev/'e5d5a3.json').read_text()); count=0

def check(ok,label):
    global count
    count+=1
    if not ok: raise AssertionError(label)

def near(x,y,label,tol=1e-7):
    check(x is not None and y is not None and math.isclose(x,y,rel_tol=1e-11,abs_tol=tol),f'{label}: {x} != {y}')

def maxres(x,y): return max(abs(a-b) for a,b in zip(x,y))
check(len(j)==8 and len({(a['variant'],a['climate']) for a in j})==8,'branch identity')
rows=[]; summaries=[]; v1=0; heat_cells=0; v3_cool=0
for a in j:
    v=a['variant']; t=a['target']; vol=a['volume']; phi=a['phi']; gH=a['groundH']; gC=a['groundC']; base=a['rows'][0]
    check(base['mode']=='baseline','baseline first')
    for m,r in enumerate(a['rec']):
        days=a['day'][m]; use=a['usage'][m]; hours=24*days; le=a['hygienic']*a['dailyUsage']*use/hours; ca=max(a['hygienic'],a['process']); pa=ca*a['daily']*use/hours; na=a['nightAch']*a['nightHours']*a['nightDays'][m]/hours
        eh=1-(1-phi)*(1-gH); ec=1-(1-(0 if a['SummerBypassAvailable'] else phi))*(1-gC)
        for k,x in [('HygienicMonthlyAch',le),('ProcessMonthlyAch',pa),('NightMonthlyAch',na),('TotalProcessMeanFlow',vol*(pa+na)),('ConditioningAch',ca),('HeatingRecovery',eh),('CoolingRecovery',ec),('HeatingConductance',.34*vol*pa*(1-eh)),('CoolingConductance',.34*vol*pa*(1-ec)),('NightUnrecoveredConductance',.34*vol*na)]: near(r[k],x,k)
    for r in a['rows']:
        mode=r['mode']; d=r['demand']; p=r['phi']; eh=1-(1-p)*(1-gH); ec=1-(1-(0 if a['SummerBypassAvailable'] else p))*(1-gC)
        near(p,.81 if mode=='hygienic-moisture' else phi,'recovery policy')
        for m,x in enumerate(a['rec']):
            if mode!='baseline':
                h=x['HygienicMonthlyAch'] if mode.startswith('hygienic') else x['ProcessMonthlyAch']; c=x['HygienicMonthlyAch'] if mode.startswith('hygienic') or v==2 else x['ProcessMonthlyAch']
                if mode.endswith('plus-night'): c+=x['NightMonthlyAch']
                if mode=='hygienic-usage-night': c+=a['nightAch']*a['nightHours']*a['usage'][m]/(24*a['day'][m])
                near(r['h'][m],h,'candidate heating ACH');near(r['c'][m],c,'candidate cooling ACH')
            near(r['lh'][m],.34*vol*r['h'][m]*(1-eh),'Eq42');near(r['lc'][m],.34*vol*r['c'][m]*(1-ec),'Eq43')
            for k in ['fanH','fanC','coilH','coilC','steam']: near(r[k][m],base[k][m],'frozen '+k)
            rows.append(dict(variant=v,climate=a['climate'],mode=mode,month=m+1,heatingAch=r['h'][m],coolingAch=r['c'][m],recovery=p,heatingConductance=r['lh'][m],coolingConductance=r['lc'][m],Qh=d['HeatingDemand'][m],Qc=d['CoolingDemand'][m],targetQh=t['QhStar'][m],targetQc=t['Qc'][m],QhResidual=d['HeatingDemand'][m]-t['QhStar'][m],QcResidual=d['CoolingDemand'][m]-t['Qc'][m]))
            if (v==1 and mode=='baseline') or (v in (2,3) and mode=='hygienic') or (v==4 and mode=='hygienic-moisture'):
                check(abs(d['HeatingDemand'][m]-t['QhStar'][m])<=.0050001,'qualified heating discriminator');heat_cells+=1
            if v==3 and mode=='hygienic': check(abs(d['CoolingDemand'][m]-t['Qc'][m])<=.0050001,'V3 cooling discriminator');v3_cool+=1
            if v==1:
                for k,z in [('QhStar',d['HeatingDemand']),('Qc',d['CoolingDemand']),('QLFh',r['fanH']),('QLFc',r['fanC']),('QHrlt',r['coilH']),('QCrlt',r['coilC']),('QStrlt',r['steam'])]:
                    check(abs(z[m]-t[k][m])<=.0050001,'V1 frozen '+k);v1+=1
        res={'variant':v,'climate':a['climate'],'mode':mode,'QhMax':maxres(d['HeatingDemand'],t['QhStar']),'QcMax':maxres(d['CoolingDemand'],t['Qc'])}
        if r['kvs']:
            for m,k in enumerate(r['kvs']):
                tr=k['tr'];den=24*a['day'][m]*.34*k['ordinary']; rh=k['roomH']+1000*(d['HeatingDemand'][m]-k['leH'])/den;rc=k['roomC']-1000*(d['CoolingDemand'][m]-k['leC'])/den;zh=min(k['maxH'],max(17,rh));zc=min(28,max(k['minC'],rc));dh=1000*k['fh']/den;dc=1000*k['fc']/den
                for key,x in [('RawZoneHeating',rh),('RawZoneCooling',rc),('ZoneHeating',zh),('ZoneCooling',zc),('HeatingFanRise',dh),('CoolingFanRise',dc),('HeatingAhuOutlet',zh-dh),('CoolingAhuOutlet',zc-dc)]: near(tr[key],x,key)
                row=k['row']; h=tr['HeatingAhuOutlet'];c=tr['CoolingAhuOutlet']; hg=next(row['HeatingGradient'+str(b)] for a0,b in [(14,10),(20,14),(28,28),(35,35),(42,42),(math.inf,50)] if h<=a0);cg=next(row['CoolingGradient'+str(b)] for a0,b in [(14,10),(20,14),(math.inf,28)] if c<=a0);dx=a['daily']-12
                hf=1+.006333*dx-.0002689*dx*dx+.00000694*dx**3; cf=1-.01552*dx-.0008073*dx*dx-.00001302*dx**3
                eh=max(0,row['HeatingAt20CWhPerCubicMetrePerHour']+hg*(h-20))*a['daily']/12*hf*k['hdays']/a['day'][m]*a['process']*vol/1000
                ec=max(0,row['CoolingAt20CWhPerCubicMetrePerHour']-cg*(20-c))*a['daily']/12*cf*k['cdays']/a['day'][m]*a['process']*vol/1000 if v==3 else 0
                if k['coilH'] is not None: near(k['coilH'],eh,'KVS H characteristic')
                if k['coilC'] is not None: near(k['coilC'],ec,'KVS C characteristic')
            res['coilHMax']=max(abs(k['coilH']-t['QHrlt'][m]) for m,k in enumerate(r['kvs']) if k['coilH'] is not None);res['coilCMax']=max(abs(k['coilC']-t['QCrlt'][m]) for m,k in enumerate(r['kvs']) if k['coilC'] is not None)
        summaries.append(res)
    if a['vvs']:
        z=a['vvs'];coupled=z['coupled'];check(coupled['Converged'] and coupled['Admission'].endswith('HOLD'),'non-admitted convergence');check(coupled['Iterations'][-1]['MaxAchResidual']<=1e-8,'converged tolerance')
        for x,r in zip(z['fixedInputs'],z['fixedMonths']):
            hours=x['UsageDays']*x['DailyRltHours'];hneed=max(0,x['HeatingDemand']-x['HeatingLeEnergy']);cneed=max(0,x['CoolingDemand']-x['CoolingLeEnergy']);ha=1000*hneed/(hours*.34*(x['ZoneInletHeatingTemperature']-x['RoomHeatingTemperature'])*x['ZoneVolume']);ca=1000*cneed/(hours*.34*(x['RoomCoolingTemperature']-x['ZoneInletCoolingTemperature'])*x['ZoneVolume']);hf=min(x['DesignFlow'],max(x['HygienicAch'],ha)*x['ZoneVolume']);cf=min(x['DesignFlow'],max(x['HygienicAch'],ca)*x['ZoneVolume']);hv=hf*x['HeatingUsageDays']*x['DailyRltHours'];cv=cf*x['CoolingUsageDays']*x['DailyRltHours'];volume=max(hv+cv,x['HygienicAch']*x['ZoneVolume']*x['DailyUsageHours']*x['UsageDays']);
            for key,val in [('RequiredHeatingAch',ha),('RequiredCoolingAch',ca),('OperatingHeatingFlow',hf),('OperatingCoolingFlow',cf),('HeatingMonthlyAch',hv/(24*x['CalendarDays']*x['ZoneVolume'])),('CoolingMonthlyAch',cv/(24*x['CalendarDays']*x['ZoneVolume'])),('IntegratedVolume',volume),('MeanFlow',volume/(24*x['CalendarDays']))]: near(r[key],val,'VVS '+key)
            near(r['HeatingFanEnergy']+r['CoolingFanEnergy'],r['SupplyEnergy']+r['ExtractEnergy'],'VVS fan conservation')
            check(hf<=x['DesignFlow'] and cf<=x['DesignFlow'],'VVS cap')
check(v1==168 and heat_cells==96 and v3_cool==24,'coverage')
if old:
    for mode in ['default','mode1']:
        for f in ['h5057-2-alpha32-production-results.json','h5058-2-alpha32-production-results.json']: check((ev/mode/f).read_bytes()==(old/mode/f).read_bytes(),'parent replay '+mode+f)
with (ev/'monthly_comparison.csv').open('w',newline='') as f:
    w=csv.DictWriter(f,fieldnames=list(rows[0]));w.writeheader();w.writerows(rows)
report=dict(checks=count,passed=count,monthlyRecords=len(rows),v1Cells=v1,heatingCells=heat_cells,v3CoolingCells=v3_cool,strictAdmission='HOLD',summary=summaries)
(ev/'independent_audit.json').write_text(json.dumps(report,indent=2)); print(f'PASS {count} independent checks; {len(rows)} monthly records; {v1} V1 reference cells; {heat_cells} Qh cells; {v3_cool} V3 Qc cells')
