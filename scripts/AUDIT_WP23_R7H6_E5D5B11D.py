#!/usr/bin/env python3
"""Independent arithmetic replay of conditional reference. Oracle is comparison-only."""
import csv,json,sys,math,collections
from pathlib import Path
import numpy as np
root=Path(__file__).resolve().parents[1];ev,parent=map(Path,sys.argv[1:]);checks=[];intervals=[];months=[];cert=[]
def read(p):return list(csv.DictReader(p.open()))
def write(name,rows):
 with (ev/name).open('w',newline='') as f:w=csv.DictWriter(f,fieldnames=list(rows[0]));w.writeheader();w.writerows(rows)
def ck(group,case,name,act,exp,tol=1e-8):
 e=abs(act-exp);checks.append(dict(group=group,case=case,quantity=name,actual=act,expected=exp,abs_error=e,tolerance=tol,pass_=bool(e<=tol)));assert e<=tol,(group,case,name,act,exp)
def at(d,i):return list(d.values())[i]
def eta(g,a):
 if math.isinf(g):return 0.
 if abs(g-1)<1e-12:return a/(a+1)
 return (1-g**a)/(1-g**(a+1))
def binint(v):return math.floor(v+.5) if v>=0 else math.ceil(v-.5)
for mode in ('default','selected'):
 assert read(parent/mode/'H5056_2_MONTHLY_1356.csv')==read(ev/mode/'H5056_2_MONTHLY_1356.csv')
 rows=read(ev/mode/'H5056_2_FINAL_RECERTIFICATION_113.csv');assert len(rows)==113 and sum(bool(x['actual_annual_specific']) for x in rows)==98 and sum(x['monthly_pass']=='True' for x in rows)==(64 if mode=='selected' else 0)
r=read(ev/'reference/B11D_T46_REFERENCE_1.csv')[0];assert r['execution_state']=='BLOCKED_OR_EXCEPTION' and 'EAW-H5056-HP-SHARED-CAPACITY-001' in r['diagnostic_codes']
assert 'month=1; class=-2;' in (ev/'reference.log').read_text() and 'dailyHeatingHours=216; hourlyIntervalHours=38; nominal=12' in (ev/'reference.log').read_text()
x=json.load(open(ev/'capacity-control/maximum-reference-trace.json'))[0]['data'];p=x['b11D'];z=p['heating']['zones'][0];L=z['ledger'];d=z['dhwLosses'];a=z['auxiliaryEnergy'];f=z['finalBalance'];bench=p['allowableBenchmark'];assert not x['statutoryAdmission'] and not p['statutoryAdmission'] and not p['scenario']['isComplete'] and not d['sourceClosed'] and not a['sourceClosed']
N=[31,28,31,30,31,30,31,31,30,31,30,31];RK=[.47,2.73,6.81,11.62,16.2,19.33,21.12,20.56,17.03,11.64,6.16,2.19];AD=[7.4,6.6,5.5,7.7,6.2,6.9,6.1,6.2,5.2,5.9,8.2,7.8];AM=[3.2,6.3,6.7,6.1,6.4,5.8,6.1,6.,6.6,5.4,4.8,3.8];BF=153.6;BGF=192;P=24
matrix=np.zeros((12,12));rhs=np.zeros(12)
for i,n in enumerate(N):matrix[i,i]=n-15;matrix[i,(i+1)%12]=15;rhs[i]=RK[(i+1)%12]-RK[i]
slopes=np.linalg.solve(matrix,rhs)
v=max(250,2.5*BF);test=.4+.2*v**.4;conn=.66;pipe=23+37*(1-math.exp(-BF/1550));
for name,act,exp in [('tank volume',d['storageVolumePerSystemLitres'],v),('tank standby conditional Table12',d['storageDailyStandbyLossPerSystemKilowattHours'],test),('connections',d['storageConnectionLossPerSystemWattsPerKelvin'],conn),('tank temperature',d['storageMeanTemperatureCelsius'],45)]:ck('STORAGE','annual',name,act,exp)
expected=read(ev/'capacity-control/B11D_T46_REFERENCE_MONTHLY_12.csv'); tot=collections.defaultdict(float);max_rating=0;bad=[];ar=1+bench['capacityWhPerK']/(bench['iteration']['transmissionConductanceWattsPerKelvin']+bench['lv'])/15;hwb=0
for i,n in enumerate(N):
 m=i+1;t=RK[i];h=n*24;tag=str(m);b=f['serviceBalanceMonths'][i];aa=a['months'][i];dist=z['heatingDistribution']['months'][i];ambient=(20+t)/2;store=(test/(24*45)+conn/1000)*(45-ambient)*h;emit=.083*BF*h/1000;branch=.2*BF*h/1000;ris=.05*BF*.24*1.25*(pipe-20)*h/1000;main=(7+.013*BF)*.24*1.5*(pipe-ambient)*h/1000;rec=ris+branch+emit;useful=BGF*.021*n;qt=bench['transmissionLossAtInitialLt'][i]*bench['iteration']['transmissionConductanceWattsPerKelvin']/bench['initialLt'];qv=bench['ventilationLoss'][i];g=bench['baseGainsWithoutDhw'][i];loss0=qt+qv;qhwb=0 if loss0<=0 or g/loss0>2 else max(0,loss0-eta(g/loss0,ar)*g);hwb+=qhwb
 for name,act,exp in [('storage',at(d['storageLosses'],i),store),('emission',at(d['emissionLosses'],i),emit),('branch',at(d['branchTemperatureChangeLosses'],i),branch),('riser',at(d['conditionedDistributionLosses'],i),ris),('main',at(d['unconditionedDistributionLosses'],i),main),('recovered',b['finalDhwRecovery'],rec),('useful TW',b['usefulDhw'],useful),('required TW',b['requiredDhw'],useful+store+emit+branch+ris+main)]:ck('DHW',tag,name,act,exp)
 ck('BENCHMARK',tag,'monthly HWB',bench['monthlyUsefulHeating'][i],qhwb)
 loss=max(0,b['signedHeatTransfer']*b['heatingFraction']);gain=max(0,b['baseGains']*b['heatingFraction'])+at(f['recoverableHeatingLossesKilowattHours'],i)+rec;u=eta(gain/loss if loss else math.inf if gain else 0,b['numericalParameter']);qh=max(0,loss+at(L['heatingEmissionLosses'],i)+at(L['heatingDistributionLosses'],i)+at(L['heatingStorageLosses'],i)-u*gain);tw=useful+store+emit+branch+ris+main;ck('REQUIRED',tag,'Eq127',b['requiredHeating'],qh)
 daily=[t+(j-15)*slopes[i]+(AM[i]-abs(14*slopes[i]))*math.sin(2*math.pi*j/n) for j in range(1,n+1)];hour=[v-AD[i]*math.cos(2*math.pi*j/24) for v in daily for j in range(1,25)];dc=collections.Counter(map(binint,daily));hc=collections.Counter(map(binint,hour));hd=b['heatingDays'];assert hd in (0,n);hgt=sum(max(0,20-k)*c for k,c in dc.items()) if hd else 0
 it=[r for r in z['referenceHeatPumpIntervals'] if r['month']==m];s=collections.defaultdict(float)
 for r in it:
  k=r['interval'];name=f'{m}/{k}';hours=hc[k];hh=dc[k]*24 if hd else 0;heat=qh*max(0,20-k)*dc[k]/hgt if hgt else 0;water=tw*hours/h;sh=dist['flowTemperatureCelsius'];st=45.;ph=P*(1-.00318*(sh-35)+.0233*(k-7)) if heat else 0;pt=P*(1-.00318*(st-35)+.0233*(k-7)) if water else 0;rh=heat/ph if heat else 0;rt=water/pt if water else 0;fc=(rh+rt)/hours;pl=.974 if fc<.5 else .974+.05*(fc-.5);eh=heat/(.36*(273.15+sh)/(sh-k)*pl) if heat else 0;et=water/(.36*(273.15+st)/(st-k)*pl) if water else 0
  for field,val in [('hours',hours),('heatingHours',hh),('heatingHeat',heat),('dhwHeat',water),('heatingCapacity',ph),('dhwCapacity',pt),('heatingRuntime',rh),('dhwRuntime',rt),('commonLoadFactor',fc),('heatingSink',sh),('dhwSink',st),('source',k),('heatingPartLoad',pl if heat else 0),('dhwPartLoad',pl if water else 0),('heatingDrive',eh),('dhwDrive',et)]:ck('INTERVAL',name,field,r[field],val)
  minp=P*max(fc,rh/hh if hh else 0);max_rating=max(max_rating,minp)
  if minp>12:bad.append((m,k,minp))
  row=dict(month=m,interval=k,hourly_class_hours=hours,daily_heating_class_hours=hh,heat=heat,dhw=water,heating_runtime=rh,dhw_runtime=rt,common_load_factor=fc,heating_drive=eh,dhw_drive=et,conditional_minimum_kw=minp,conditional_runtime_12kw=2*(rh+rt));intervals.append(row)
  for key in ('heat','dhw','heating_runtime','dhw_runtime','heating_drive','dhw_drive'):s[key]+=row[key]
 for name,act,exp in [('H allocation',s['heat'],qh),('TW allocation',s['dhw'],tw),('H drive',at(L['generationFinalEnergyElectricityHeating'],i),s['heating_drive']),('TW drive',at(L['generationFinalEnergyElectricityDhw'],i),s['dhw_drive']),('H environment',at(L['heatPumpEnvironmentalYieldHeating'],i),qh-s['heating_drive']),('TW environment',at(L['heatPumpEnvironmentalYieldDhw'],i),tw-s['dhw_drive'])]:ck('LEDGER',tag,name,act,exp)
 auxh=(45+.110*BF)/1000*qh/P;auxt=(44+.076*BF)/1000*2.5*useful/(.1*(BF*21/36)**.7);heb=s['heating_drive']+s['dhw_drive']+auxh+auxt;hh=BGF*13.890075*n/365
 for name,act,exp in [('hydronic conditional',at(L['auxiliaryEnergyHeating'],i),auxh),('charging conditional',at(L['auxiliaryEnergyDhw'],i),auxt),('no groundwater source pump',aa['heatPumpAuxiliaryKilowattHours'],0),('HEB',at(z['heatingEnergyDemandKilowattHours'],i),heb),('HEB published receipt',float(expected[i]['actual_heb_kwh']),heb),('HHSB',at(p['scenario']['householdOrOperationalElectricity'],i),hh),('EEB',at(p['scenario']['finalEnergyDemand'],i),heb+hh)]:ck('AUX_AND_REPORT',tag,name,act,exp)
 flow={q['use']:at(q['energyKilowattHours'],i) for q in p['carrierLedger']['flows']};assert all(q['carrier']==5 for q in p['carrierLedger']['flows'])
 for key,exp in [(0,s['heating_drive']),(1,s['dhw_drive']),(2,auxh+auxt),(7,hh)]:ck('CARRIER',tag,str(key),flow[key],exp)
 row=dict(month=m,required_heat=qh,required_dhw=tw,storage_loss=store,heating_drive=s['heating_drive'],dhw_drive=s['dhw_drive'],environment_heating=qh-s['heating_drive'],environment_dhw=tw-s['dhw_drive'],heating_runtime=s['heating_runtime'],dhw_runtime=s['dhw_runtime'],aux_heating=auxh,aux_dhw=auxt,heb=heb,hhsb=hh,eeb=heb+hh,published_heb=float(expected[i]['expected_heb_kwh']),delta=heb-float(expected[i]['expected_heb_kwh']));months.append(row)
 for key in row:
  if key!='month':tot[key]+=row[key]
ck('BENCHMARK','annual','HWB',hwb/BGF,bench['iteration']['achievedAnnualHeatingDemand']);assert abs(hwb/BGF-26)<=.01
assert len(bad)==1 and bad[0][:2]==(1,-2);assert len(intervals)==len(z['referenceHeatPumpIntervals']);assert all(abs(m['delta'])>.005 for m in months)
# Values independently transcribed from user-supplied H5050-2:2026 Table111, comparison only.
new=[20.25,29.62,47.69,13.54,20.10,26,22.36,51.84,7.67,1.85,15.59,13.89,.28,36.25,33.35,.60,2.68,27.34,36.25,0]
old=next(r for r in json.load(open(root/'validation/AT2025_IMMUTABLE_ORACLE/H5050_2_2025/oracle.json'))['resultSets'] if r['combination']=='32')['tables']['certificate']['metrics']
for r,v in zip(old,new):ck('CERTIFICATE_2026','Table111',r['quantity'],v,r['value'],0);cert.append(dict(quantity=r['quantity'],edition_2025=r['value'],edition_2026=v))
for name,rows in [('B11D_CHECKS.csv',checks),('B11D_INTERVALS.csv',intervals),('B11D_MONTHLY.csv',months),('B11D_ANNUAL.csv',[dict(mode='24kW_capacity_control',**tot,heb_specific=tot['heb']/BGF,eeb_specific=tot['eeb']/BGF)]),('B11D_2026_CERTIFICATE.csv',cert)]:write(name,rows)
s=dict(checks=len(checks),groups=dict(collections.Counter(r['group'] for r in checks)),max_arithmetic_error=max(r['abs_error'] for r in checks),intervals=len(intervals),months=len(months),conditional_minimum_rating_kw=max_rating,conditional_overload_12kw_classes=bad,annual=dict(tot),heb_specific=tot['heb']/BGF,eeb_specific=tot['eeb']/BGF,official_heb_specific=13.45,official_eeb_specific=27.34,conditional_monthly_matches=0,unchanged_parent_monthly_records=2712,executed=98,historical_matches=64,new_strict_cases=0,statutory_admission='HOLD')
(ev/'B11D_VERIFICATION_SUMMARY.json').write_text(json.dumps(s,indent=2));print(json.dumps(s,indent=2))
