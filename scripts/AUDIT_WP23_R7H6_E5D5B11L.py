#!/usr/bin/env python3
"""Independent replay of published B8110-5 frequency coefficients, B8110-6-1
monthly demand and H5050 service indicators. Upstream building conductance,
solar and recovery receipts are compiled inputs; not a separate geometry solver.
No reference value enters forward dispatch or demand. Python stdlib only.
"""
import collections, csv, hashlib, json, math, sys
from pathlib import Path
root,ev=map(Path,sys.argv[1:3]); checks=collections.Counter(); maximum=0.
def ck(k,a,b,tol=1e-8):
 global maximum
 error=abs(a-b);assert math.isfinite(error) and error<=tol,(k,a,b,error);maximum=max(maximum,error);checks[k]+=1

def write(name,rows):
 with (ev/name).open('w',newline='') as f:w=csv.DictWriter(f,fieldnames=list(rows[0]));w.writeheader();w.writerows(rows)

def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
D=[31,28,31,30,31,30,31,31,30,31,30,31]
# Direct independent transcriptions: B8110-5 A.1, B.4 (h <= 750m), C.1/C.2 ZA.
RK=[.47,2.73,6.81,11.62,16.2,19.33,21.12,20.56,17.03,11.64,6.16,2.19]
A=[-.379,2.260,6.940,12.160,16.462,20.071,21.774,21.181,17.296,11.500,5.870,1.699]
B=[-.423,-.458,-.521,-.613,-.602,-.610,-.597,-.607,-.495,-.413,-.486,-.566]
SK=[a+7.5*b for a,b in zip(A,B)]
AD=[7.4,6.6,5.5,7.7,6.2,6.9,6.1,6.2,5.2,5.9,8.2,7.8]
AM=[3.2,6.3,6.7,6.1,6.4,5.8,6.1,6.0,6.6,5.4,4.8,3.8]
# Cyclic affine recurrence, independent of C# Gaussian elimination.
def climate(means):
 a,b=1.,0.
 for i,d in enumerate(D):
  a,b=-(d-15)/15*a,(means[(i+1)%12]-means[i]-(d-15)*b)/15
 k0=b/(1-a); slopes=[k0]
 for i in range(11):slopes.append((means[i+1]-means[i]-(D[i]-15)*slopes[-1])/15)
 result=[]
 for i,(mean,n,k) in enumerate(zip(means,D,slopes)):
  first=mean-14*k; amp=AM[i]-abs(mean-first)
  daily=[mean+(d-15)*k+amp*math.sin(2*math.pi*d/n) for d in range(1,n+1)]
  hourly=[t-AD[i]*math.cos(2*math.pi*h/24) for t in daily for h in range(1,25)]
  result.append((k,first,amp,daily,hourly))
 return result

def rounded(t):return int(math.copysign(math.floor(abs(t)+.5),t))
def demand(l,g,tau):
 gamma=g/l; a=1+tau/15
 if (gamma<=0 and g>0) or gamma>2:return 0.
 if gamma==1:eta=a/(1+a)
 elif gamma>0:eta=(1-gamma**a)/(1-gamma**(a+1))
 elif g<=0:eta=1.
 else:eta=1/gamma
 return l-eta*g
# Printed B8110-6-2 Table5, p8. This fixture uses equipment 1 in Cases3/4, NOT T48.
B5=[([745.59,470.09,241.24,35.77,0,0,0,0,0,59.45,383.50,663.66],13.54),([1027.31,694.10,421.26,103.33,0,0,0,0,0,145.69,575.41,920.54],20.25),([491.66,266.34,96.17,8.20,0,0,0,0,0,12.99,180.78,413.60],7.65),([681.82,424.21,224.20,59.03,5.91,0,0,0,0,58.94,332.26,655.65],12.72)]
# Printed H5056-2 Table48 p52. The table labels the site case 3 (the prose lists Fall4).
T48=[([952.91,588.87,348.80,142.14,74.63,64.52,62.50,63.76,70.68,150.10,431.60,772.46],19.39),([566.37,381.26,252.72,129.14,73.26,61.63,58.77,60.25,68.88,142.07,304.30,483.30],13.45),([1351,910.40,582.99,333.35,147.14,73.67,72.65,73.18,133.09,188.45,734.39,1257.19],30.51)]
fixture=json.loads((root/'validation/B8110_6_2_2025/B8110_6_2_EFH_V2.json').read_text())
for c,(q,h) in zip(fixture['expected']['heatingCases'],B5):
 for a,b in zip(c['monthlyHeatingDemandKWh'],q):ck('printed_B8110_table5_month',a,b,0)
 ck('printed_B8110_table5_annual',c['annualSpecificHeatingDemandKWhPerM2A'],h,0)
oracle=json.loads((root/'validation/AT2025_IMMUTABLE_ORACLE/H5056_2_2025/oracle.json').read_text());o=next(t for t in oracle['resultTables'] if t['tableNumber']==48)
for c,(q,h) in zip(o['vectors'],T48):
 for a,b in zip(c['monthlyHEBKWh'],q):ck('printed_H5056_table48_month',a,b,0)
 ck('printed_H5056_table48_annual',c['annualSpecificHEBKWhM2a'],h,0)
# Published B8110 demand pipeline executed with raw equipment-1 transfers. Independent
# reconstruction from temperature, compiled conductances and gains (no published Qh input).
b=json.loads((ev/'b8110.json').read_text()); assert b['scenarioFailureCount']==0
case=next(c for c in b['cases'] if c['caseId']=='B8110_6_2_EFH_V2');monthly=[];annualB=[]
for c,(qref,href) in zip(case['heatingCases'],B5):
 p=c['pipeline']; n=c['caseNumber'];means=SK if n==4 else RK
 ck('fixture_volume',p['geometry']['volumeM3'],576);ck('fixture_area',p['geometry']['bgfM2'],192);ck('fixture_capacity',p['storage']['effectiveHeatCapacityWhPerK'],5760)
 rows=[]
 for i,mean in enumerate(means):
  LT=p['transmission']['totalHeatingWPerK'];LV=p['ventilation']['conductanceHeatingWPerK'][i];h=D[i]*24
  lT=LT*(20-mean)*h/1000;lV=LV*(20-mean)*h/1000;l=lT+lV
  ck('B8110_month_hours',p['heatLoss']['monthHours'][i],h);ck('B8110_transmission_heat',lT,p['heatLoss']['transmissionHeatingKWh'][i]);ck('B8110_ventilation_heat',lV,p['heatLoss']['ventilationHeatingKWh'][i]);ck('B8110_total_heat_loss',l,p['heatLoss']['totalHeatingKWh'][i]);
  tau=5760/(LT+LV);ck('B8110_time_constant',tau,p['storage']['tauHeatingHours'][i]);
  # Eq62 signed transmission posting retained as admitted upstream policy (negative outside heating).
  g=p['totalGains']['internalHeatingKWh'][i]+p['totalGains']['solarHeatingKWh'][i]+p['totalGains']['appliedTransmissionGainHeatingKWh'][i];ck('B8110_gain_sum',g,p['totalGains']['totalHeatingKWh'][i]);v=demand(l,g,tau);actual=c['monthlyHeatingDemandKWh'][i];ck('B8110_independent_demand',v,actual)
  r=dict(case=n,month=i+1,climate='site' if n==4 else 'reference',temperature=mean,heat_loss=l,gains=g,tau=tau,independent_demand=v,compiled_demand=actual,printed=qref[i],delta=actual-qref[i],display_pass=abs(actual-qref[i])<=.0050001);monthly.append(r);rows.append(r)
 annual=sum(r['independent_demand'] for r in rows)/192;ck('B8110_annual',annual,c['annualSpecificHeatingDemandKWhPerM2A']);annualB.append(dict(case=n,calculated=annual,printed=href,annual_pass=abs(annual-href)<=.0050001,monthly_matches=sum(r['display_pass'] for r in rows),max_monthly_error=max(abs(r['delta']) for r in rows)))
# H5050 service indicators from source Tables112/113 as in B11K (forward inputs never use these).
printed={'reference':[[9.04,.19,13.04,2.30],[2.17,.06,1.95,.69],[6.87,.13,11.09,1.61],[.35,.01,.27,.12]],'site':[[10.89,.19,23.28,3.02],[2.29,.06,2.99,.91],[8.60,.13,20.29,2.11],[.36,.01,.38,.16]]}
fac={r['carrier']:r for r in json.loads((root/'validation/H5050_2_2025/oib-rl6-2025-conversion-factors.json').read_text())['rows']};fkeys=['primaryTotal','primaryNonRenewable','primaryRenewable','co2eq_g_per_kWh'];coef=[tuple(fac[c][k]/(1000 if k=='co2eq_g_per_kWh' else 1) for c in ('Electricity','SolidBiogenic')) for k in fkeys]
old=json.loads((root/'validation/AT2025_IMMUTABLE_ORACLE/H5050_2_2025/oracle.json').read_text());rs=next(x for x in old['resultSets'] if x['tables']['reference']['tableNumber']==112);keys=['PEB_total','PEB_nonrenewable','PEB_renewable','CO2eq'];cols=['HEB_TW','HEB_TW_HE','HEB_RH','HEB_RH_HE']
for cl in printed:
 for ri,k in enumerate(keys):
  for ci,col in enumerate(cols):ck('H5050_service_oracle',printed[cl][ri][ci],rs['tables'][cl]['rows'][k][col],0)
# Independent climate-series and class-margin checks; check complete building-state invariance.
climaterows=[];tm=[];annual=[];indicators=[];states={};frequency_rows=0
for f in (0,1):
 data=json.loads((ev/f'freq-{f}'/'service-balance-trace.json').read_text());assert len(data)==2
 for t in data:
  d=t['data'];z=d['zone'];l=z['ledger'];cid=t['id'];cl='reference' if cid.endswith('REAL_REFERENCE') else 'site';means=RK if cl=='reference' else SK;freq=SK if f==1 or cl=='site' else RK;compiled=d['b11lFrequency']['months'];expected=climate(freq);assert not d['statutoryAdmission'] and not z['validationCaseNumericallyAccepted']
  assert d['b11lSiteFrequency']==bool(f)
  building=d['b11lBuilding'];services=z['finalBalance']['serviceBalanceMonths'];
  if f==0:states[cl]=(building,services)
  else:assert building==states[cl][0] and services==states[cl][1],('building or required service heat drift',cl)
  rows=[]
  for i,(m,(k,first,amp,daily,hourly)) in enumerate(zip(compiled,expected)):
   ck('building_climate',d['outdoor'][i],means[i]);ck('frequency_slope',m['linearSlopeKelvinPerDay'],k);ck('frequency_first',m['firstDayLinearBaseTemperatureCelsius'],first);ck('frequency_amplitude',m['modifiedMonthlyAmplitudeKelvin'],amp)
   assert len(m['daily'])==len(daily) and len(m['hourly'])==len(hourly)
   for a,b in zip(m['daily'],daily):ck('daily_temperature',a,b)
   for a,b in zip(m['hourly'],hourly):ck('hourly_temperature',a,b)
   cells=[c for c in z['bivalentJointCells'] if c['month']==i+1];joint=collections.Counter((rounded(day),rounded(hourly[j*24+h])) for j,day in enumerate(daily) for h in range(24));actual={(c['dailyClass'],c['hourlyClass']):c['calendarHours'] for c in cells};assert actual==joint,(f,cl,i,'joint margin drift');frequency_rows+=len(joint)
   daycounts=collections.Counter(map(rounded,daily));hourcounts=collections.Counter(map(rounded,hourly));heatdays=services[i]['heatingDays'];den=sum(max(0,20-j)*n for j,n in daycounts.items());cold=sum(max(0,20-j)*n for j,n in daycounts.items() if j<-2);share=cold/den if den else 0;req=services[i]['requiredHeating'];hp=sum(c['heatingHeat'] for c in cells);wood=req-hp;tw=sum(c['dhwHeat'] for c in cells);ck('heating_dispatch',wood,req*share);ck('dhw_heat',tw,services[i]['requiredDhw']);
   assert all(c['heatingRuntime']+c['dhwRuntime']<=c['calendarHours']+1e-8 for c in cells)
   # B8110 heating demand arithmetic for the T48 fixture, using upstream compiled building receipts.
   L=list(building['heatTransferHeating'].values())[i];G=list(building['heatGainsHeating'].values())[i];tau=list(building['timeConstantHeatingHours'].values())[i];q=demand(L,G,tau);ck('T48_B8110_demand',q,list(building['heatingDemand'].values())[i]);
   cr=dict(frequency_policy='site' if f else 'mixed',climate=cl,month=i+1,building_mean=means[i],frequency_mean_input=freq[i],generated_mean=sum(daily)/len(daily),minimum_daily=min(daily),minimum_hourly=min(hourly),strict_cold_days=sum(n for j,n in daycounts.items() if j<-2),exact_bivalence_days=daycounts[-2],strict_cold_hours=sum(n for j,n in hourcounts.items() if j<-2),rounded_cold_degree_share=share,heating_days=heatdays);climaterows.append(cr)
   val=lambda key:list(l[key].values())[i];row=dict(frequency_policy=cr['frequency_policy'],climate=cl,month=i+1,building_demand=q,required_heating=req,hp_heating=hp,boiler_heating=wood,required_dhw=services[i]['requiredDhw'],hp_dhw=tw,electricityH=val('generationFinalEnergyElectricityHeating'),woodH=val('generationFinalEnergySolidBiogenicHeating'),electricityDhw=val('generationFinalEnergyElectricityDhw'),woodDhw=val('generationFinalEnergySolidBiogenicDhw'),auxH=val('auxiliaryEnergyHeating'),auxDhw=val('auxiliaryEnergyDhw'))
   ck('hp_heating_electricity',row['electricityH'],sum(c['heatingElectricity'] for c in cells));ck('hp_dhw_electricity',row['electricityDhw'],sum(c['dhwElectricity'] for c in cells));row['HEB']=sum(row[k] for k in ('electricityH','woodH','electricityDhw','woodDhw','auxH','auxDhw'));ck('monthly_HEB',row['HEB'],list(z['heatingEnergyDemandKilowattHours'].values())[i]);ref=T48[0 if cl=='reference' else 2][0][i];row['printed_HEB']=ref;row['delta']=row['HEB']-ref;tm.append(row);rows.append(row)
  total=lambda k:sum(r[k] for r in rows);ar=dict(frequency_policy=rows[0]['frequency_policy'],climate=cl,**{k:total(k) for k in ('building_demand','required_heating','hp_heating','boiler_heating','required_dhw','hp_dhw','electricityH','woodH','electricityDhw','woodDhw','auxH','auxDhw','HEB')});ar['HEB_specific']=ar['HEB']/192;ar['printed_HEB_specific']=T48[0 if cl=='reference' else 2][1];ar['monthly_matches']=sum(abs(r['delta'])<=.0050001 for r in rows);ar['max_monthly_error']=max(abs(r['delta']) for r in rows);ck('annual_HEB',ar['HEB'],z['annualHeatingEnergyDemandKilowattHours']);
  passed=0
  for service,idx,x,y in [('Heating',2,ar['electricityH'],ar['woodH']),('DHW',0,ar['electricityDhw'],ar['woodDhw']),('Heating_aux',3,ar['auxH'],0),('DHW_aux',1,ar['auxDhw'],0)]:
   pr=[(a*x+b*y)/192 for a,b in coef];r=[v[idx] for v in printed[cl]];delta=max(abs(a-b) for a,b in zip(pr,r));match=delta<=.0050001;passed+=match;indicators.append(dict(frequency_policy=ar['frequency_policy'],climate=cl,service=service,electricity=x,wood=y,PEB_total=pr[0],PEB_nonrenewable=pr[1],PEB_renewable=pr[2],CO2eq=pr[3],reference_total=r[0],reference_nonrenewable=r[1],reference_renewable=r[2],reference_CO2eq=r[3],all_four_indicator_pass=match,max_indicator_delta=delta))
  ar['service_indicator_groups_pass']=passed;annual.append(ar)
# Default regression must preserve prior production census and mixed-frequency T48 numerical results.
reg=json.loads((root/'validation/H5056_2_2025/b11l-parent-regression-hashes.json').read_text());nreg=0
for name,item in reg.items():
 for fname,meta in item.items():
  assert sha(ev/name/fname)==meta['sha256'],(name,fname,'regression drift');nreg+=meta['rows']
write('B11L_CLIMATE.csv',climaterows);write('B11L_B8110_MONTHLY.csv',monthly);write('B11L_B8110_ANNUAL.csv',annualB);write('B11L_T48_MONTHLY.csv',tm);write('B11L_T48_ANNUAL.csv',annual);write('B11L_SERVICE_INDICATORS.csv',indicators)
summary=dict(independent_checks=sum(checks.values()),max_arithmetic_error=maximum,check_counts=dict(checks),compiled_T48_months=len(tm),joint_frequency_cells=frequency_rows,compiled_B8110_scenarios=json.loads((ev/'b8110.json').read_text())['attemptedScenarioCount'],B8110_V2_monthly_matches=sum(r['display_pass'] for r in monthly),B8110_V2_annual_matches=sum(r['annual_pass'] for r in annualB),T48_complete_service_matches=sum(r['service_indicator_groups_pass']==4 for r in annual),T48_monthly_matches=sum(r['monthly_matches'] for r in annual),parent_regression_rows=nreg,statutory_admission='HOLD')
(ev/'B11L_SUMMARY.json').write_text(json.dumps(summary,indent=2)+'\n');print(json.dumps(summary,indent=2))
