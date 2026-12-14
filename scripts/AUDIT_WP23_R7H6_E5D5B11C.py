#!/usr/bin/env python3
"""Independent EFH geometry, climate, thermal balance and scoped heat-pump boundary audit.
Published outputs are comparison-only. No diagnostic alternative is admitted."""
import csv,json,math,sys,collections
from pathlib import Path
root=Path(__file__).resolve().parents[1];ev=Path(sys.argv[1]);parent=Path(sys.argv[2]);checks=[];efh=[];months=[];annual=[];ref=[]
def read(p):return list(csv.DictReader(p.open()))
def write(name,rows):
 with (ev/name).open('w',newline='') as f:w=csv.DictWriter(f,fieldnames=list(rows[0]));w.writeheader();w.writerows(rows)
def ck(group,case,name,act,exp,tol=1e-8):
 err=abs(act-exp);checks.append(dict(group=group,case=case,quantity=name,actual=act,expected=exp,abs_error=err,tolerance=tol,pass_=err<=tol));assert err<=tol,(group,case,name,act,exp)
N=[31,28,31,30,31,30,31,31,30,31,30,31];RK=[.47,2.73,6.81,11.62,16.2,19.33,21.12,20.56,17.03,11.64,6.16,2.19];SK=[-3.5515,-1.175,3.0325,7.5625,11.947,15.496,17.2965,16.6285,13.5835,8.4025,2.225,-2.546]
S=[39.63,60.16,78.4,78.97,87.41,77.61,81.9,87.26,82.15,70.14,41.85,34.4];EW=[19.66,32.39,52.54,67.69,88.95,88.48,93.14,81.72,60.37,41.18,20.14,14.74];NN=[13.11,21.08,28.36,39.48,55.21,58.99,59.42,44.32,35.63,23.81,13.22,9.60]
a2=[-2.6936e-7,-1.3374e-6,-1.8992e-6,-6.4411e-8,4.3317e-6,4.6386e-6,8.1073e-7,-4.3714e-6,-4.1709e-6,-5.533e-7,-2.6344e-6,2.0869e-6];a1=[.0085036,.015102,.024724,.019771,-.00026092,-.0050671,.0046983,.020806,.033039,.013838,.017721,.0043199];a0=[30.66,47.541,73.458,101.38,142.99,142.95,144.77,121.37,81.994,58.451,28.325,22.903];fac=[[1.54,.66,.39],[1.26,.63,.36],[.96,.63,.33],[.70,.60,.35],[.55,.58,.36],[.49,.57,.38],[.51,.58,.37],[.62,.60,.33],[.83,.62,.36],[1.15,.64,.34],[1.48,.65,.39],[1.70,.67,.40]]
BGF=12*8*2;BF=.8*BGF;VOL=12*8*6;A=2*12*8+2*(12+8)*6;BASE=(2*(12+8)*6-24)*.1+2*12*8*.1*.9+24*.7;BRIDGE=max(.1*BASE,.2*(.75-BASE/A)*BASE);LT=BASE+BRIDGE;VV=BGF*2.6*.8;LV=.34*VV*((.28-.07*.6)*(1-.75*.8)+.07*.6);LVREF=.34*VV*.28;C=10*VOL
# n50=.6 and mechanical air-renewal interpretation are prepared validation inputs, not newly inferred from oracle.
def eta(g,a):
 if math.isinf(g):return 0.
 if abs(g-1)<1e-12:return a/(a+1)
 return (1-g**a)/(1-g**(a+1))
def building(loss,g,a):
 if loss<=0:return 0.
 gamma=g/loss
 return 0. if gamma<=0 or gamma>2 else max(0,loss-eta(gamma,a)*g)
def state(i,site,lv,recovery):
 h=N[i]*24;t=(SK if site else RK)[i];z=a2[i]*750**2+a1[i]*750+a0[i];rad=[z*f for f in fac[i]] if site else [S[i],EW[i],NN[i]]
 qt=LT*(20-t)*h/1000;qv=lv*(20-t)*h/1000;qi=2.6875*BF*h/1000;qs=.882*.7*.46*.65*sum(w*r for w,r in zip([12,9.6,2.4],rad));g=qi+qs+min(0,qt);tau=C/(LT+lv);a=1+tau/15;return qt,qv,qi,qs,g,tau,a,building(qt+qv,g+recovery,a)
fixture=json.load(open(root/'validation/B8110_6_2_2025/B8110_6_2_EFH_V2.json'))['expected']['heatingCases']
# H5056 Ausstattung 1: heated emission, branch and conditioned distribution/circulation riser terms.
pellet_w=.083*BF+.2*BF*2.42+2*.05*BF*.45*1.13*(55-20)
for case in json.load(open(ev/'EFH_EXECUTED.json'))['cases'][0]['heatingCases']:
 j=case['caseNumber'];p=case['pipeline'];o=fixture[j-1];tag=f'EFH-V2/F{j}';lv=LVREF if j==2 else LV;site=j==4
 for name,act,exp in [('BGF',p['geometry']['bgfM2'],BGF),('BF',p['geometry']['referenceFloorAreaM2'],BF),('volume',p['geometry']['volumeM3'],VOL),('envelope',p['geometry']['envelopeAreaM2'],A),('base LT',p['transmission']['baseHeatingWPerK'],BASE),('bridge',p['transmission']['bridgesHeatingWPerK'],BRIDGE),('LT',p['transmission']['totalHeatingWPerK'],LT),('VV',p['ventilation']['effectiveAirVolumeM3'],VV),('C',p['storage']['effectiveHeatCapacityWhPerK'],C)]:ck('EFH_GEOMETRY',tag,name,act,exp)
 total=0
 for i,n in enumerate(N):
  recovery=pellet_w*n*24/1000 if j>2 else 0;qt,qv,qi,qs,g,tau,a,q=state(i,site,lv,recovery);t=f'{tag}/{i+1}';actual=case['monthlyHeatingDemandKWh'][i];expected=o['monthlyHeatingDemandKWh'][i];total+=q
  for name,act,exp in [('LV',p['ventilation']['conductanceHeatingWPerK'][i],lv),('transmission',p['heatLoss']['transmissionHeatingKWh'][i],qt),('ventilation',p['heatLoss']['ventilationHeatingKWh'][i],qv),('internal',p['internalGains']['adjustedHeatingKWh'][i],qi+recovery),('solar',p['solar']['totalHeatingKWh'][i],qs),('total gains',p['totalGains']['totalHeatingKWh'][i],g+recovery),('tau',p['storage']['tauHeatingHours'][i],tau),('HWB',actual,q)]:ck('EFH_THERMAL',t,name,act,exp)
  if j>2:ck('EFH_PELLET_RECOVERY',t,'QTWbeh',case['rawUpstreamReplay']['h5056']['monthlyRecoverableDhwLossesKWh'][i],recovery)
  ck('PUBLISHED_MONTH',t,'HWB',q,expected,.005);efh.append(dict(case=j,month=i+1,climate='SK' if site else 'RK',transmission=qt,ventilation=qv,internal=qi,solar=qs,dhw_recovery=recovery,tau=tau,a=a,independent_hwb=q,compiled_hwb=actual,published_hwb=expected,delta=q-expected))
 ck('PUBLISHED_ANNUAL',tag,'HWB specific',total/BGF,o['annualSpecificHeatingDemandKWhPerM2A'],.005)
for mode in ('default','selected'):
 assert read(parent/mode/'H5056_2_MONTHLY_1356.csv')==read(ev/mode/'H5056_2_MONTHLY_1356.csv')
 rows=read(ev/mode/'H5056_2_FINAL_RECERTIFICATION_113.csv');assert len(rows)==113 and sum(bool(x['actual_annual_specific']) for x in rows)==98 and sum(x['monthly_pass']=='True' for x in rows)==(64 if mode=='selected' else 0)
 mx=next(x['data'] for x in json.load(open(ev/mode/'maximum-reference-trace.json')) if x['table']==46);assert mx['statutoryAdmission'] is False
 for s in mx['siblingStates']:
  assert not s['isComplete'] and 'H5056_GROUNDWATER_SOURCE_BOUNDARY_HOLD' in s['completenessNote'];sid=s['stateIdentity']['id'];ref.append(dict(mode=mode,state=sid,complete=s['isComplete'],LT=s['buildingDemand']['transmissionConductanceHeatingWattsPerKelvin'],LV=s['buildingDemand']['ventilationConductanceHeatingWattsPerKelvin'],hwb=s['buildingDemand']['rawHeatingDemandKilowattHoursPerSquareMetreYear'],heb=sum(s['heb'])/BGF,dhw_generator_final=sum(s['systemFlowMetrics']['SYS.DHW.GENERATOR_FINAL']),dhw_environmental_yield=sum(s['systemFlowMetrics']['SYS.DHW.ENVIRONMENTAL_YIELD']),reason=s['completenessNote']))
 assert 'OIB_REFERENCE_EQUIPMENT_ADMISSION_HOLD' in mx['completenessNote']
for mode in ('baseline','local-dhw'):
 assert read(ev/mode/'B11A_T46_TARGETED_MONTHLY_24.csv')==read(parent/mode/'B11A_T46_TARGETED_MONTHLY_24.csv')
 for rec in json.load(open(ev/mode/'service-balance-trace.json')):
  site=rec['semanticCase']=='REAL_SITE';tag=f'{mode}/{rec["id"]}';tot=collections.defaultdict(float)
  for i,n in enumerate(N):
   t=f'{tag}/{i+1}';m=rec['data']['months'][i];b=m['balance'];a=m['auxiliary'];c=m['circuit'];h=n*24;v=max(150,1.5*BF);store=((.29+.019*v**.8)/(24*45)+(.48+.06)/1000)*45*h;emit=.083*BF*h/1000;branch=.2*BF*1*h/1000;temp=23+37*(1-math.exp(-BF/1550));dist=(temp-20)*.17*((7+.013*BF)*1.5+.05*BF*1.25)*h/1000 if mode=='baseline' else 0.;recovery=store+emit+branch+dist;qt,qv,qi,qs,g,tau,ap,q=state(i,site,LV,recovery);f=b['heatingFraction'];loss=max(0,(qt+qv)*f);rh=m['heatingEmission']+c['conditionedDistributionLossKilowattHours']+m['conditionedHeatingStorage'];gain=max(0,g*f)+rh+recovery;u=eta(gain/loss if loss else math.inf if gain else 0,ap);gross=loss+m['heatingEmission']+m['heatingDistribution']+m['heatingStorage'];req=max(0,gross-u*gain);q22=.5*(a['heatingHydronicDistributionAuxiliaryKilowattHours']+a['heatingStorageAuxiliaryKilowattHours']);q23=0.;q24=q22+q23
   for name,act,exp in [('signed transfer',b['signedHeatTransfer'],qt+qv),('base gains',b['baseGains'],g),('tau',m['period']['timeConstantHeatingHours'],tau),('a',b['numericalParameter'],ap),('DHW emission',m['dhwEmission'],emit),('DHW branch',m['dhwBranch'],branch),('DHW storage',m['dhwStorage'],store),('DHW distribution conditioned',m['conditionedDhwDistribution'],dist),('DHW recovery',b['preBalanceDhwRecovery'],recovery),('final recovery',b['finalDhwRecovery'],recovery),('useful HWB',m['period']['usefulHeatingDemandForMonthStateKilowattHours'],q),('Eq20 recovery',m['recoverableHeating'],rh),('Eq19/17 eta',b['utilization'],u),('Eq127 required',b['requiredHeating'],req),('generator inlet',m['generatorInlet'],req),('HP energy closure',m['heatingComponent']+m['environmentHeating'],req),('Eq22 pump receipt',a['heatingPumpRecoveredHeatKilowattHours'],q22),('Eq23 zero DHW receipt',a['dhwPumpRecoveredHeatKilowattHours'],q23),('aux ownership',m['auxHeating'],a['heatingHydronicDistributionAuxiliaryKilowattHours']+a['heatPumpAuxiliaryKilowattHours']),('HEB',m['heb'],m['heatingComponent']+m['dhwComponent']+m['auxHeating']+m['auxDhw'])]:ck('T46_BOUNDARY',t,name,act,exp)
   # Explicitly prohibited counterfactual, with frozen COP and auxiliary input; no new model.
   gn=gain+q24;un=eta(gn/loss if loss else math.inf if gn else 0,ap);rn=max(0,gross-un*gn);drive_cf=m['heatingComponent']*rn/req if req else 0
   row=dict(mode=mode,id=rec['id'],month=i+1,heating_fraction=f,heating_days=b['heatingDays'],independent_hwb=q,required_heat=req,dhw_recovery=recovery,recoverable_heating=rh,eq22=q22,eq23=q23,eq24=q24,drive=m['heatingComponent'],aux=m['auxHeating'],dhw=m['dhwComponent'],heb=m['heb'],counterfactual_required_heat=rn,counterfactual_drive=drive_cf);months.append(row)
   for k in ('independent_hwb','required_heat','dhw_recovery','recoverable_heating','eq22','eq23','eq24','drive','aux','dhw','heb','counterfactual_required_heat','counterfactual_drive'):tot[k]+=row[k]
  annual.append(dict(mode=mode,id=rec['id'],**tot))
for name,rows in [('B11C_CHECKS.csv',checks),('B11C_EFH_MONTHLY.csv',efh),('B11C_T46_MONTHLY.csv',months),('B11C_ANNUAL.csv',annual),('B11C_REFERENCE_STATES.csv',ref)]:write(name,rows)
s=dict(checks=len(checks),groups=dict(collections.Counter(x['group'] for x in checks)),max_arithmetic_error=max(x['abs_error'] for x in checks if not x['group'].startswith('PUBLISHED')),max_published_month_error=max(x['abs_error'] for x in checks if x['group']=='PUBLISHED_MONTH'),efh_months=len(efh),t46_months=len(months),reference_gate_states=len(ref),unchanged_parent_monthly_records=2712,unchanged_targeted_records=48,executed=98,historical_matches=64,new_strict_cases=0,statutory_admission='HOLD')
(ev/'B11C_VERIFICATION_SUMMARY.json').write_text(json.dumps(s,indent=2));print(json.dumps(s,indent=2))
