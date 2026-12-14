#!/usr/bin/env python3
"""Independent A5 arithmetic/receipt reconstruction; targets used only for comparison."""
import csv,json,math,sys
from pathlib import Path
from collections import defaultdict
root,ev,parent=map(Path,sys.argv[1:4]); data=json.loads((ev/'e5d5a5.json').read_text()); a3=json.loads((ev/'e5d5a3.json').read_text()); a4=json.loads((ev/'e5d5a4.json').read_text())
count=0

def check(ok,msg):
 global count
 count+=1
 if not ok: raise AssertionError(msg)
def near(a,b,msg,tol=1e-7):check(math.isclose(a,b,rel_tol=1e-11,abs_tol=tol),f'{msg}: {a} != {b}')
def factor(kind,h,d,days):
 x=h-12
 b,c,e={'H':(.006333,-.0002689,.000006940),'C':(-.01552,-.0008073,-.00001302),'S':(0,0,0)}[kind]
 return h/12*(1+b*x+c*x*x+e*x*x*x)*d/days
for f in ('e5d5a3.json','e5d5a4.json'):
 check((ev/f).read_bytes()==(parent/f).read_bytes(),f+' frozen control')
for mode in ('default','mode1'):
 for f in ('h5057-2-alpha32-production-results.json','h5058-2-alpha32-production-results.json'):
  check((ev/mode/f).read_bytes()==(parent/mode/f).read_bytes(),mode+'/'+f)
check(len(data)==8 and len({(a['variant'],a['climate']) for a in data})==8,'branch coverage')
summary=[];rows=[];capacity=[];allcells=0
for a,b,c in zip(data,a3,a4):
 v=a['variant'];cl=a['climate'];target=a['target'];days=a['days'];usage=a['usage'];vol=a['volume'];phi=a['phi'];h=a['h'];daily=a['daily'];out=a['outdoor'];selected=a['selected'];stats={}
 check((v,cl)==(b['variant'],b['climate'])==(c['variant'],c['climate']),'matched controls')
 for k,vals in selected.items():
  check(len(vals)==12,k+' length');err=[abs(x-y) for x,y in zip(vals,target[k])];stats[k]={'max_abs_monthly_kwh':max(err),'annual_calculated_kwh':sum(vals),'annual_sum_displayed_target_kwh':sum(target[k])}
  for m,(x,y) in enumerate(zip(vals,target[k])):
   check(abs(x-y)<=.0050001,'selected '+k);allcells+=1;rows.append(dict(variant=v,climate=cl,month=m+1,quantity=k,calculated=x,target=y,residual=x-y))
 for r in a['cooling']:
  for m in range(12):
   n=c['nightAch']*c['nightHours']*(usage[m] if r['basis']=='usage' else days[m])/(24*days[m]);near(n,r['n'][m],'night ACH')
   f=(1-phi)*(1-r['signed']);near(r['l'][m],.34*vol*(h[m]*f+n*(f if r['recovered'] else 1)),'signed EWT conductance')
   if r['signed']==-.15 and r['basis']=='usage' and r['recovered']:near(selected['Qc'][m],r['qc'][m],'selected signed cooling')
 for r in a['nightFans']:
  m=r['month']-1;elig=sum(q for q,z in zip(selected['Qc'],c['available']) if z>0);raw=55*selected['Qc'][m]/elig if c['available'][m]>0 else 0;near(r['rawDays'],raw,'Eq5 raw');near(r['nd'],min(raw,r['available']),'explicit cap');near(r['fh'],r['power']*daily*r['hdays'],'KVS H fan');near(r['fc'],r['power']*(daily*r['cdays']+r['nd']*c['nightHours']),'KVS C fan');near(selected['QLFc'][m],r['fc'],'selected night fan')
 for r in a['coils']:
  m=r['month']-1;t=r['t'];z=r['row'];g=z['CoolingGradient10' if t<=14 else 'CoolingGradient14' if t<=20 else 'CoolingGradient28'];q=z['CoolingAt20CWhPerCubicMetrePerHour'];literal=q-g*(20-t);sensible=q+g*(20-t);near(r['rec']['LiteralRaw'],literal,'printed cooling gradient');near(r['rec']['SensibleSignRaw'],sensible,'opposite cooling gradient');f=factor('C',daily,r['cdays'],days[m])*b['process']*vol/1000;near(r['f'],f,'cooling duty');near(r['literal'],max(0,literal)*f,'printed cooling energy');near(r['sensible'],max(0,sensible)*f,'alternative cooling energy');near(selected['QCrlt'][m],r['sensible'],'selected cooling')
 for r in a['fans']:
  m=r['month']-1;x=r['input'];f=r['fan'];base=b['vvs']['fixedInputs'][m];fac=(1-phi)/(1-b['phi']) if r['effective'] else 1;near(r['factor'],fac,'LE effective correction');gh=(x['RoomHeatingTemperature']-out[m])*days[m]*24;gc=0 if gh>8000 else -5.25e-9*gh**3+1.214e-4*gh**2-.9496*gh+2529;near(r['site']['HeatingDegreeHours'],gh,'signed heating degree hours');near(r['site']['SignedPolynomialCoolingDegreeHours'],gc,'Eq103 signed polynomial');bh=[17046,12338,10093,7682,3589,1489,197,1035,3885,7102,11627,15447][m];bc=[0,0,0,75,200,1620,1954,2223,321,19,0,0][m];leH=base['HeatingLeEnergy']*fac*(gh/bh if gh>=0 else 1);near(x['HeatingLeEnergy'],leH,'LE H');leC=base['CoolingLeEnergy']*fac*(max(0,gc)/bc if bc and (gh>=0 or r['signedSite']) else 1);near(x['CoolingLeEnergy'],leC,'LE C');uh=x['UsageDays']*x['DailyRltHours'];hf=max(0,x['HeatingDemand']-leH)*1000/(uh*.34*(x['ZoneInletHeatingTemperature']-x['RoomHeatingTemperature']));cf=max(0,x['CoolingDemand']-leC)*1000/(uh*.34*(x['RoomCoolingTemperature']-x['ZoneInletCoolingTemperature']));nf=x['NightFlow'];cap=x['DesignFlow'];ok=(x['HeatingUsageDays']==0 or hf<=cap) and (x['CoolingUsageDays']==0 or cf<=cap) and (x['NightHours']==0 or nf<=cap);check(f['RequestedOperatingCapMet']==ok,'request cap');
  if r['cap']:hf=min(hf,cap);cf=min(cf,cap);nf=min(nf,cap)
  V=max(x['DailyRltHours']*(hf*x['HeatingUsageDays']+cf*x['CoolingUsageDays']),x['HygienicAch']*vol*x['DailyUsageHours']*x['UsageDays'])+nf*x['NightHours'];mean=V/(24*days[m]);moment=V*(.8*mean+.2*cap)**2;near(f['TransportedVolume'],V,'Eq66');near(f['MeanFlow'],mean,'mean flow');near(f['CubicMoment'],moment,'Eq67');
  for tag in ['Supply','Extract']:
   fp=x[tag+'ConstantPressureFraction'];e=x[tag+'Sfp']*(fp*V+(1-fp)*moment/mean**2)/3.6e6;near(f[tag+'Energy'],e,'Eq63/64 '+tag)
  frac=x['HeatingUsageDays']/x['UsageDays'];near(f['HeatingEnergy'],(f['SupplyEnergy']+f['ExtractEnergy'])*frac,'Eq59');near(f['CoolingEnergy'],(f['SupplyEnergy']+f['ExtractEnergy'])*(1-frac),'Eq60');near(f['HeatingSupplyEnergy'],f['SupplyEnergy']*frac,'Eq61');near(f['CoolingSupplyEnergy'],f['SupplyEnergy']*(1-frac),'Eq62');
  if r['effective'] and r['signedSite'] and not r['cap']:
   near(selected['QLFh'][m],f['HeatingEnergy'],'selected fan H');near(selected['QLFc'][m],f['CoolingEnergy'],'selected fan C');check(f['MonthlyCapMet'],'mean cap');capacity.append(dict(climate=cl,month=m+1,request_cap_met=ok,mean_flow=mean,heating_request=hf,cooling_request=cf,night_flow=nf,design_flow=cap))
 for r in a['vvsCoils']:
  m=r['month']-1;fan=next(z for z in a['fans'] if z['month']==m+1 and z['effective'] and z['signedSite'] and not z['cap']);x=fan['input'];f=fan['fan'];th=35-1000*f['HeatingSupplyEnergy']/(.34*f['TransportedVolume']);tc=17-1000*f['CoolingSupplyEnergy']/(.34*f['TransportedVolume']);near(r['th'],th,'Eq29');near(r['tc'],tc,'Eq30');uh=x['UsageDays']*x['DailyRltHours'];hf=max(x['HygienicAch']*vol,max(0,x['HeatingDemand']-x['HeatingLeEnergy'])*1000/(uh*.34*15));cf=max(x['HygienicAch']*vol,max(0,x['CoolingDemand']-x['CoolingLeEnergy'])*1000/(uh*.34*9));
  if r['limit']:hf=min(hf,x['DesignFlow']);cf=min(cf,x['DesignFlow'])
  near(r['hFlow'],hf,'conditioning H flow');near(r['cFlow'],cf,'conditioning C flow');z=r['row'];gh=z['HeatingGradient10' if th<=14 else 'HeatingGradient14' if th<=20 else 'HeatingGradient28' if th<=28 else 'HeatingGradient35' if th<=35 else 'HeatingGradient42' if th<=42 else 'HeatingGradient50'];gc=z['CoolingGradient10' if tc<=14 else 'CoolingGradient14' if tc<=20 else 'CoolingGradient28'];qh=max(0,z['HeatingAt20CWhPerCubicMetrePerHour']+gh*(th-20))*factor('H',daily,x['HeatingUsageDays'],days[m])*hf/1000;qc=max(0,z['CoolingAt20CWhPerCubicMetrePerHour']+gc*(20-tc))*factor('C',daily,x['CoolingUsageDays'],days[m])*cf/1000;qs=z['SteamHumidificationWhPerCubicMetrePerHour']*factor('S',daily,x['HeatingUsageDays'],days[m])*hf/1000;near(r['qh'],qh,'proxy heat');near(r['qc'],qc,'proxy cool');near(r['qs'],qs,'proxy steam');
  if r['proxy']==.81 and r['limit']:
   for k,y in [('QHrlt',qh),('QCrlt',qc),('QStrlt',qs)]:near(selected[k][m],y,'selected proxy '+k)
 for r in a['allocation']:
  near(r['loss'],r['corr'],'Eq179');near(r['direct'],r['share']*(r['useful']+2*r['corr']),'Eq187');near(r['indirect'],r['useful']-r['direct'],'Eq188');near(r['total'],r['useful'],'Eq189 cancellation')
 gate=a['gate'];check(gate['NumericalPass'] and not gate['SourceClosed'] and not gate['Admitted'],'HOLD gate');check(gate['OperatingCapacityMet']==(v!=4),'capacity gate');summary.append(dict(variant=v,climate=cl,quantities=stats,gate=gate))
check(allcells==672,'complete monthly cells');check(sum(not r['request_cap_met'] for r in capacity)==11,'capacity conflict months')
for fn,rs in [('monthly_comparison.csv',rows),('capacity_comparison.csv',capacity)]:
 with (ev/fn).open('w',newline='') as f:w=csv.DictWriter(f,fieldnames=rs[0].keys());w.writeheader();w.writerows(rs)
result=dict(checks=count,monthly_cells=allcells,capacity_conflict_months=11,branches=summary,strict_admission='HOLD')
(ev/'independent_audit.json').write_text(json.dumps(result,indent=2));print(f'PASS {count} independent checks; {allcells} selected monthly cells; 11 capacity conflicts; statutory HOLD')
