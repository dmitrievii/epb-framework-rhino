#!/usr/bin/env python3
"""Independent arithmetic and receipt audit; no production C# calls or fitted inputs."""
import csv,json,math,sys
from pathlib import Path
from collections import defaultdict
root,ev,parent=map(Path,sys.argv[1:4]); x=json.loads((ev/'e5d5a4.json').read_text()); count=0

def check(ok,msg):
    global count
    count+=1
    if not ok: raise AssertionError(msg)
def near(a,b,msg,tol=1e-7): check(math.isclose(a,b,rel_tol=1e-11,abs_tol=tol),f'{msg}: {a} != {b}')
def residual(a,b): return max(abs(v-w) for v,w in zip(a,b))
check(len(x)==8 and len({(a['variant'],a['climate']) for a in x})==8,'branch coverage')
for mode in ['default','mode1']:
    for f in ['h5057-2-alpha32-production-results.json','h5058-2-alpha32-production-results.json']:
        check((ev/mode/f).read_bytes()==(parent/mode/f).read_bytes(),mode+f)
check((ev/'e5d5a3.json').read_bytes()==(parent/'e5d5a3.json').read_bytes(),'A3 full trace identical')
summary=[]; csvrows=[]; heatcells=0; kvshcells=0; v4ccells=0; frows=0; crows=0
for a in x:
    v=a['variant']; climate=a['climate']; t=a['target']; d=a['days']; use=a['usage']; avail=a['available']; qc=a['qc']; n=a['night']; vol=a['volume']; h=a['h']; phi=a['phi']; daily=a['daily']
    for m in range(12):
        check(abs(a['qh'][m]-t['QhStar'][m])<=.0050001,'A3 frozen heat');heatcells+=1
    annual=sum(qc); eligible=sum(q for q,z in zip(qc,avail) if z>0)
    near(n['AnnualCoolingEnergy'],annual,'Eq5 annual denominator');near(n['EligibleCoolingEnergy'],eligible,'Eq5 eligible denominator')
    for key,den,flag in [('EligiblePeriodDays',eligible,'EligibleCalendarFeasible'),('LiteralAnnualDenominatorDays',annual,'LiteralCalendarFeasible')]:
        calc=[55*q/den if den>0 and z>0 else 0 for q,z in zip(qc,avail)]
        for r,c in zip(n[key],calc):near(r,c,key)
        check(n[flag]==all(c<=z+1e-9 for c,z in zip(calc,avail)),'calendar guard')
    cooling=[]
    for r in a['coolingRows']:
        for m in range(12):
            nd=use[m] if r['basis'].startswith('usage') else d[m] if r['basis'].startswith('calendar') else n['EligiblePeriodDays'][m]
            near(r['nightDays'][m],nd,'night duty basis')
            f=(1-r['coolingPhi'])*(1-r['ground']);nightach=a['nightAch']*a['nightHours']*nd/(24*d[m]);
            near(r['conductance'][m],.34*vol*(h[m]*f+nightach*(1 if r['basis'].endswith('unrecovered') else f)),'cooling conductance')
            if v==4 and r['basis']=='usage-recovered' and r['coolingPhi']==phi and r['ground']==0:
                check(abs(r['qc'][m]-t['Qc'][m])<=.0050001,'V4 cooling validation');v4ccells+=1
            csvrows.append(dict(variant=v,climate=climate,mode=f"cooling:{r['basis']}:{r['coolingPhi']}:{r['ground']}",month=m+1,quantity='Qc',calculated=r['qc'][m],target=t['Qc'][m],residual=r['qc'][m]-t['Qc'][m]))
            crows+=1
        cooling.append(dict(basis=r['basis'],phi=r['coolingPhi'],ground=r['ground'],maxResidual=residual(r['qc'],t['Qc'])))
    kvs=defaultdict(list)
    for r in a['kvsRows']:
        m=r['month']-1;tr=r['tr'];site=r['siteLe'];g=(20-a['outdoor'][m])*24*d[m]
        near(site['HeatingDegreeHours'],g,'Eq102');
        if g>=0:
            gc=0 if g>8000 else max(0,-5.25e-9*g**3+1.214e-4*g*g-.9496*g+2529);near(site['CoolingDegreeHours'],gc,'Eq103')
            bh=[17046,12338,10093,7682,3589,1489,197,1035,3885,7102,11627,15447][m];bc=[0,0,0,75,200,1620,1954,2223,321,19,0,0][m]
            near(site['SiteHeatingEnergy'],r['leH']*g/bh,'Eq74 LE site')
            if bc>0:near(site['SiteCoolingEnergy'],r['leC']*gc/bc,'Eq75 LE site')
        leH=r['leH'] if r['siteMode']=='table-unscaled' else site['SiteHeatingEnergy'] or 0
        leC=r['leC'] if r['siteMode']=='table-unscaled' or site['SiteCoolingEnergy'] is None else site['SiteCoolingEnergy']
        rh=20+1000*(a['qh'][m]-leH)/(24*d[m]*.34*r['ordinary']);rc=26-1000*(qc[m]-leC)/(24*d[m]*.34*r['ordinary']);zh=min(35,max(17,rh));zc=min(28,max(17,rc));dh=1000*r['fh']/(24*d[m]*.34*(r['ordinary']+r['nightMean']));dc=1000*r['fc']/(24*d[m]*.34*(r['ordinary']+r['nightMean']))
        for key,val in [('RawZoneHeating',rh),('RawZoneCooling',rc),('ZoneHeating',zh),('ZoneCooling',zc),('HeatingFanRise',dh),('CoolingFanRise',dc),('HeatingAhuOutlet',zh-dh),('CoolingAhuOutlet',zc-dc)]:near(tr[key],val,key)
        rr=r['row'];th=zh-dh;tc=zc-dc;hg=next(rr['HeatingGradient'+str(z)] for b,z in [(14,10),(20,14),(28,28),(35,35),(42,42),(math.inf,50)] if th<=b);cg=next(rr['CoolingGradient'+str(z)] for b,z in [(14,10),(20,14),(math.inf,28)] if tc<=b);dt=daily-12;hf=1+.006333*dt-.0002689*dt**2+.00000694*dt**3;cf=1-.01552*dt-.0008073*dt**2-.00001302*dt**3
        ch=max(0,rr['HeatingAt20CWhPerCubicMetrePerHour']+hg*(th-20))*daily/12*hf*r['hdays']/d[m]*2*vol/1000
        cc=max(0,rr['CoolingAt20CWhPerCubicMetrePerHour']-cg*(20-tc))*daily/12*cf*r['cdays']/d[m]*2*vol/1000 if v==3 else 0
        if r['siteMode']=='site-LE-and-coil' and r['ch'] is not None and r['cc'] is not None and g>=0:ch*=g/bh;cc*=gc/bc if bc>0 else 0
        if r['ch'] is not None and (r['siteMode']!='site-LE-and-coil' or r['cc'] is not None):near(r['ch'],ch,'KVS heating characteristic')
        if r['cc'] is not None and (r['siteMode']!='site-LE-and-coil' or r['ch'] is not None):near(r['cc'],cc,'KVS cooling characteristic')
        if r['siteMode']=='site-LE-only' and r['ch'] is not None:check(abs(r['ch']-t['QHrlt'][m])<=.0050001,'KVS heat discriminator');kvshcells+=1
        kvs[r['siteMode']].append(r)
        for key,quantity in [('ch','QHrlt'),('cc','QCrlt')]:
            if r[key] is not None:csvrows.append(dict(variant=v,climate=climate,mode='kvs:'+r['siteMode'],month=m+1,quantity=quantity,calculated=r[key],target=t[quantity][m],residual=r[key]-t[quantity][m]))
    for r in a['corrRows']:
        m=r['month']-1;c=r['corr']; recovery=.5 if v==2 else .67;factor=.34/1000*max(0,20-a['outdoor'][m])*(1-recovery);mean=(r['ordinary']-r['hygienicMean'])*daily*r['hdays']*factor;oper=(r['processOperating']-r['hygienicOperating'])*daily*r['hdays']*factor;integ=(r['ordinary']-r['hygienicMean'])*24*d[m]*factor
        for k,val in [('LiteralMonthlyMean',mean),('OperatingFlowInterpretation',oper),('IntegratedExcessHeat',integ),('Eq179TotalLoss',mean),('Eq187Direct',.5*(r['useful']+2*mean)),('Eq188Indirect',.5*r['useful']-mean),('LiteralCombined',r['useful']),('SingleCountCandidate',r['useful']+mean)]:near(c[k],val,k)
        check(not c['DirectAllocationClosed'],'direct guard')
    fans=defaultdict(list)
    for r in a['fanRows']:
        m=r['month']-1
        if v==2:
            n0=n['LiteralAnnualDenominatorDays'][m] if r['calendar']=='annual' else n['EligiblePeriodDays'][m];nn=min(n0,avail[m]) if r['calendar']=='eligible-explicit-cap' else n0
            near(r['n'],nn,'KVS night schedule');near(r['power'],2*vol*7500/3.6e6,'KVS fan power');near(r['heat'],r['power']*daily*r['hdays'],'KVS Eq52/53');near(r['cool'],r['power']*(daily*r['cdays']+a['nightHours']*nn),'KVS Eq55/56');check(r['feasible']==(nn<=avail[m]+1e-9),'KVS calendar guard');key=r['calendar'];eh=r['heat'];ec=r['cool']
        else:
            z=r['input'];f=r['fan'];hours=z['DailyRltHours']*z['UsageDays'];ha=1000*max(0,z['HeatingDemand']-z['HeatingLeEnergy'])/(hours*.34*(z['ZoneInletHeatingTemperature']-z['RoomHeatingTemperature'])*vol);ca=1000*max(0,z['CoolingDemand']-z['CoolingLeEnergy'])/(hours*.34*(z['RoomCoolingTemperature']-z['ZoneInletCoolingTemperature'])*vol)
            H=(max(z['HygienicAch'],ha) if r['floor'] else ha)*vol;C=(max(z['HygienicAch'],ca) if r['floor'] else ca)*vol;N=z['NightFlow'];cap=z['DesignFlow'];feasible=(z['HeatingUsageDays']==0 or H<=cap) and (z['CoolingUsageDays']==0 or C<=cap) and (z['NightHours']==0 or N<=cap)
            if r['cap']:H=min(cap,H);C=min(cap,C);N=min(cap,N)
            V=max(z['DailyRltHours']*(H*z['HeatingUsageDays']+C*z['CoolingUsageDays']),z['HygienicAch']*vol*z['DailyUsageHours']*z['UsageDays'])+N*z['NightHours'];mean=V/(24*d[m]);moment=V*(.8*mean+.2*cap)**2;den=mean if r['literal'] else cap
            sf=lambda sfp,fp:sfp*(fp*V+(1-fp)*moment/den**2)/3.6e6 if V else 0
            se=sf(z['SupplySfp'],z['SupplyConstantPressureFraction']);ee=sf(z['ExtractSfp'],z['ExtractConstantPressureFraction']);frac=z['HeatingUsageDays']/z['UsageDays'];eh=(se+ee)*frac;ec=(se+ee)*(1-frac)
            for k,val in [('TransportedVolume',V),('MeanFlow',mean),('CubicMoment',moment),('SupplyEnergy',se),('ExtractEnergy',ee),('HeatingEnergy',eh),('CoolingEnergy',ec),('HeatingSupplyEnergy',se*frac),('CoolingSupplyEnergy',se*(1-frac))]:near(f[k],val,k)
            check(f['RequestedOperatingCapMet']==feasible,'operating cap flag');check(f['MonthlyCapMet']==(mean<=cap+1e-9),'monthly cap flag');key=':'.join(str(r[k]) for k in ['qcBasis','floor','cap','literal','nightBasis','leBasis']);frows+=1
        fans[key].append((m,eh,ec))
        for q,value in [('QLFh',eh),('QLFc',ec)]:csvrows.append(dict(variant=v,climate=climate,mode='fan:'+key,month=m+1,quantity=q,calculated=value,target=t[q][m],residual=value-t[q][m]))
    s=dict(variant=v,climate=climate,nightEligible=sum(n['EligiblePeriodDays']),nightLiteral=sum(n['LiteralAnnualDenominatorDays']),nightEligibleFeasible=n['EligibleCalendarFeasible'],cooling=cooling,kvs=[dict(mode=k,heatingCells=sum(r['ch'] is not None for r in rr),coolingCells=sum(r['cc'] is not None for r in rr),heatingMax=max((abs(r['ch']-t['QHrlt'][r['month']-1]) for r in rr if r['ch'] is not None),default=None),coolingMax=max((abs(r['cc']-t['QCrlt'][r['month']-1]) for r in rr if r['cc'] is not None),default=None)) for k,rr in kvs.items()],fans=[dict(mode=k,heating=sum(h for m,h,c in rr),cooling=sum(c for m,h,c in rr),heatingMax=max(abs(h-t['QLFh'][m]) for m,h,c in rr),coolingMax=max(abs(c-t['QLFc'][m]) for m,h,c in rr)) for k,rr in fans.items()]);summary.append(s)
check(heatcells==96 and v4ccells==24 and kvshcells>=44,'reference coverage')
with (ev/'monthly_comparison.csv').open('w',newline='') as f:
    w=csv.DictWriter(f,fieldnames=list(csvrows[0]));w.writeheader();w.writerows(csvrows)
report=dict(checks=count,passed=count,heatingCells=heatcells,v4CoolingCells=v4ccells,kvsHeatingCells=kvshcells,fanReceipts=frows,coolingReceipts=crows,comparisonRows=len(csvrows),summary=summary,admission='HOLD')
(ev/'independent_audit.json').write_text(json.dumps(report,indent=2));print('PASS',count,'independent checks',heatcells,'Qh',v4ccells,'V4 Qc',kvshcells,'KVS heat',frows,'VVS fan receipts',len(csvrows),'comparison rows')
