#!/usr/bin/env python3
"""Independent audit of H5056-2 receipts; no oracle target enters production.
Eq114 floor sensitivity holds all other inputs fixed. Inverse residual is a
conditional energy budget, NOT an inferred normative intermediate value.
"""
import argparse,csv,json,math,statistics
from pathlib import Path
p=argparse.ArgumentParser();p.add_argument('census',type=Path);p.add_argument('output',type=Path);p.add_argument('--parent-scoped',type=Path,required=True);a=p.parse_args()
a.output.mkdir(parents=True,exist_ok=True)
def read(d,f):return json.loads((d/f).read_text())
def cells(d):
 with (d/'H5056_2_MONTHLY_1356.csv').open() as f:return {(r['id'],int(r['month'])):r for r in csv.DictReader(f)}
C=read(a.census,'H5056_2_FINAL_RECERTIFICATION_113.json');old=read(a.parent_scoped,'H5056_2_FINAL_RECERTIFICATION_113.json');cc=cells(a.census);oc=cells(a.parent_scoped)
assert len(cc)==len(oc)==1356 and cc.keys()==oc.keys()
assert len(C['cases'])==len(old['cases'])==113
assert {r['id']:r['actualAnnualSpecificKWhM2a'] for r in C['cases']}=={r['id']:r['actualAnnualSpecificKWhM2a'] for r in old['cases']}
for k in cc:
 assert cc[k]['actual_heb_kwh']==oc[k]['actual_heb_kwh'] and cc[k]['expected_heb_kwh']==oc[k]['expected_heb_kwh']
checks={};maxerr={}
def close(group,x,y):
 assert math.isfinite(x) and math.isfinite(y) and abs(x-y)<=1e-8*max(1,abs(y)),(group,x,y)
 checks[group]=checks.get(group,0)+1;maxerr[group]=max(maxerr.get(group,0),abs(x-y))
monthly=[];annual=[]
for row in read(a.census,'gas-equation-trace.json'):
 d=row['data'];area=d['area'];units=d['systemUnitCount'];part=[]
 for m in d['months']:
  g=m['generation'];expected=float(cc[row['id'],m['month']]['expected_heb_kwh']);observed=m['heb']; power=units*g['nominalPowerPerSystemKilowatts'];hours=g['availableHours'];f=g['loadFactor'];room=g['generatorRoomTemperatureCelsius'];theta=g['combinedBoilerMeanTemperatureCelsius'];ratio=g['dhwShare'];eta=g['eta30']
  assert 0<=f<.3 and theta>=40 and not g['eq114PrintedStorageTemperatureIsDefined'] and room<40
  # H5056-1 Table 65 after 1994 without small storage; Eq. (110)/(116).
  qbb=lambda t:max(0,.018*(t-room)/50)
  loss=lambda t:max(0,power*hours*(f*(1.11/eta-1-qbb(t)/.3)+qbb(t)))
  close('gas_eq114',theta,max(40,g['meanHeatingCircuitTemperatureCelsius']+(g['dhwTemperatureBasisCelsius']-g['meanHeatingCircuitTemperatureCelsius'])*ratio))
  close('gas_qbb',g['standbyLossFraction'],qbb(theta));close('gas_eq116',g['boilerOrHeatExchangerLossKilowattHours'],loss(theta))
  saved=loss(theta)-loss(40);assert saved>=-1e-8
  # Eq.15/16 service clamps, other receipts frozen.
  floor=max(0,m['heatingComponent']-saved*g['heatingShare'])+max(0,m['dhwComponent']-saved*ratio)+m['auxHeating']+m['auxDhw']
  total=g['combinedGenerationLossBeforeAllocationKilowattHours'];fixed=observed-total
  # Exact linear inverse under unchanged/clamp-inactive service terms, not a normative target.
  assert m['heatingComponent']+1e-8>=saved*g['heatingShare'] and m['dhwComponent']+1e-8>=saved*ratio
  close('floor_budget',floor,observed-saved)
  r=dict(id=row['id'],month=m['month'],actual_HEB=observed,published_HEB=expected,theta=theta,HEB_at_40C=floor,maximum_temperature_reduction=saved,other_terms_fixed=fixed,conditional_combined_loss_budget=expected-fixed,computed_combined_loss=total,positive_residual_at_floor=floor-expected)
  part.append(r);monthly.append(r)
 annual.append(dict(id=row['id'],area=area,actual_HEB=sum(r['actual_HEB'] for r in part)/area,target_HEB_month_sum=sum(r['published_HEB'] for r in part)/area,temperature_at_floor_months=sum(r['theta']==40 for r in part),max_temperature_reduction=sum(r['maximum_temperature_reduction'] for r in part)/area,residual_at_floor=sum(r['positive_residual_at_floor'] for r in part)/area,months_above_target_at_floor=sum(r['positive_residual_at_floor']>.011 for r in part),negative_conditional_loss_budget_months=sum(r['conditional_combined_loss_budget']<-.011 for r in part)))
assert len(monthly)==96
mx=read(a.census,'maximum-reference-trace.json');states=[]
for row in mx:
 d=row['data'];assert d['statutoryAdmission'] is False and not d['stateIdentity']['gainStateSourceResolved']; assert len(d['siblingStates'])==6
 ids={s['stateIdentity']['id'] for s in d['siblingStates']};assert ids=={'REAL_RK','REAL_SK','REFVENT_RK','REFVENT_SK','ALLOWABLE_RK','ALLOWABLE_SK'}
 for s in d['siblingStates']:
  key=s['stateIdentity']['id'];m=s['systemFlowMetrics'];assert len(s['heb'])==12
  for i,h in enumerate(s['heb']):
   close('state_HEB_transfer',h,m['SYS.HEATING.HEB'][i])
   hteb=h-m['SYS.HEATING.USEFUL'][i]-m['SYS.DHW.USEFUL'][i]+sum(m['SYS.'+service+'.'+kind][i] for service in ('HEATING','DHW') for kind in ('ENVIRONMENTAL_YIELD','SOLAR_YIELD'))
   close('state_Eq320',hteb,m['SYS.HEATING.HTEB'][i])
  states.append(dict(id=row['id'],scenario=key,executable_complete=s['isComplete'],gain_source_resolved=s['stateIdentity']['gainStateSourceResolved'],annual_HEB=sum(s['heb'])/s['grossFloorAreaSquareMetres'],annual_HWB=sum(m['SYS.HEATING.USEFUL'])/s['grossFloorAreaSquareMetres'],annual_DHW=sum(m['SYS.DHW.USEFUL'])/s['grossFloorAreaSquareMetres']))
  if key=='ALLOWABLE_RK':
   for i,h in enumerate(s['heb']):close('allowable_oracle_transfer',h,float(cc[row['id'],i+1]['actual_heb_kwh']))
assert len(mx)==33 and len(states)==198
# Explicit synthetic branch separation for H5050-1 Eq70-77. Both input states declared;
# illustrates consequences of substituting gamma_zul for the printed gamma_real guards.
def demand(loss,gain,a,guard):
 gamma=gain/loss;eta=a/(1+a) if gamma==1 else (1-gamma**a)/(1-gamma**(a+1))
 return 0 if guard>2 else loss-eta*gain
branch=[]
for real_loss,allow_loss,gain,exponent in [(100,250,220,3),(250,100,220,3)]:
 real= gain/real_loss;allow=gain/allow_loss
 branch.append(dict(real_loss=real_loss,allowable_loss=allow_loss,gain=gain,exponent=exponent,gamma_real=real,gamma_allowable=allow,printed_guard=demand(allow_loss,gain,exponent,real),state_local_guard=demand(allow_loss,gain,exponent,allow)))
assert branch[0]['printed_guard']==0<branch[0]['state_local_guard'] and branch[1]['state_local_guard']==0<branch[1]['printed_guard']
def writecsv(name,rows):
 with (a.output/name).open('w',newline='') as f:w=csv.DictWriter(f,fieldnames=list(rows[0]));w.writeheader();w.writerows(rows)
writecsv('gas-temperature-bound-monthly.csv',monthly);writecsv('gas-temperature-bound-annual.csv',annual);writecsv('reference-state-admission.csv',states)
result=dict(status='STATUTORY_HOLD',parent_annual_parity=98,parent_monthly_parity=1176,strict_acceptance=C['sourceExactPassCount'],checks=checks,max_absolute_error=maxerr,gas_months=len(monthly),gas_already_at_floor=sum(r['theta']==40 for r in monthly),gas_annual=annual,reference_cases=len(mx),state_receipts=len(states),gain_open_states=sum(not s['gain_source_resolved'] for s in states),complete_but_gain_open=sum(s['executable_complete'] and not s['gain_source_resolved'] for s in states),allowable_rk_complete_but_gain_open=sum(s['scenario']=='ALLOWABLE_RK' and s['executable_complete'] and not s['gain_source_resolved'] for s in states),synthetic_gain_branches=branch,claim='Frozen-input sensitivities and receipt identities only. No target fitting, gain-state adjudication or new statutory admission. No independent intermediate oracle supplied.')
(a.output/'admission-audit.json').write_text(json.dumps(result,indent=2)+'\n');print(json.dumps(result,indent=2))
