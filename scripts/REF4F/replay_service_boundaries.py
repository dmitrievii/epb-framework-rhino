#!/usr/bin/env python3
"""Independent non-posting REF4E replay from fresh compiled receipts. No target used as forward input."""
import csv,json,sys,math,re
from collections import Counter,defaultdict
from pathlib import Path
r=Path(sys.argv[1]);out=Path(sys.argv[2]);out.mkdir(parents=True,exist_ok=True)
months='january february march april may june july august september october november december'.split()
checks=Counter();maxerr=0

def chk(label,a,b,tol=1e-7):
 global maxerr
 e=abs(a-b);maxerr=max(maxerr,e);assert math.isfinite(e) and e<=tol,(label,a,b,e);checks[label]+=1

def save(n,rows):
 with (out/n).open('w',newline='') as f:
  w=csv.DictWriter(f,fieldnames=list(rows[0]));w.writeheader();w.writerows(rows)
def read(p):return json.loads((r/'runs'/p/'service-balance-trace.json').read_text())
def pl(fc,v,p):
 s=v/p
 if s==0:return .588 if fc<.5 else .588+.822*(fc-.5)
 if s<30:return .588+.01*s if fc<.5 else .177+.02*s-.02*fc*(s-41.1)
 return .888 if fc<.5 else .888+.222*(fc-.5)
def eta(q,g,a):
 if q==0:return 0 if g>0 else 1
 gamma=g/q
 return a/(a+1) if abs(gamma-1)<=1e-12 else (1-gamma**a)/(1-gamma**(a+1))
def mod_loss(p,h,fc,e100,e30,qbb):
 return p*h*((fc-.3)/.7*(1.08/e100-.3*1.08/e30-.7)+.3*1.08/e30-.3 if fc>.3 else fc*(1.08/e30-1-qbb/.3)+qbb)
ref={(x['case_id'],x['service'],x['carrier']):x for x in csv.DictReader((r/'audit/reference-carrier-regions.csv').open())}
bi=[];bia=[];cells=0
for plan in ['bi-hp-rk','bi-hp-site','bi-boiler-rk']:
 for x in read(plan):
  z=x['data']['zone'];l=z['ledger'];vol=z['dhwLosses']['storageVolumePerSystemLitres'];buf=z['heatingStorage']['volumeLitres'];nom=8;group=defaultdict(list);case=x['id'];rows=[]
  for c in z['bivalentJointCells']:group[c['month']].append(c)
  for m in z['finalBalance']['serviceBalanceMonths']:
   i=m['month'];k=months[i-1];cc=group[i];cells+=len(cc);w=0;ew=0;alt=0
   for c in cc:
    fc=min(1,c['loadFactor']);factor=pl(fc,buf,nom);other=pl(fc,vol,nom);chk('existing_shared_part_load',c['partLoad'],factor)
    w+=c['dhwHeat'];ew+=c['dhwElectricity'];alt+=c['dhwElectricity']*factor/other
   chk('DHW_HP_delivery',w,m['requiredDhw']);chk('DHW_HP_drive',ew,l['generationFinalEnergyElectricityDhw'][k]);chk('DHW_wood_loss_only',l['generationFinalEnergySolidBiogenicDhw'][k],l['dhwGenerationLosses'][k]);chk('DHW_HP_first_law',w,ew+l['heatPumpEnvironmentalYieldDhw'][k]);
   row=dict(plan=plan,case_id=case,month=i,heating_buffer_L=buf,DHW_storage_L=vol,HP_DHW_delivered_kWh=w,DHW_required_kWh=m['requiredDhw'],DHW_HP_electricity_kWh=ew,DHW_tank_factor_counterfactual_electricity_kWh=alt,DHW_boiler_useful_heat_residual_kWh=max(0,m['requiredDhw']-w),DHW_wood_assigned_loss_kWh=l['dhwGenerationLosses'][k],posting=False);bi.append(row);rows.append(row)
  agg=lambda k:sum(v[k] for v in rows); refel=ref[case,'HEB_TW','Electricity'];rw=ref[case,'HEB_TW','SolidBiogenic'];bia.append(dict(plan=plan,case_id=case,HP_DHW_delivered_kWh=agg('HP_DHW_delivered_kWh'),baseline_DHW_electricity_kWh=agg('DHW_HP_electricity_kWh'),DHW_tank_factor_counterfactual_kWh=agg('DHW_tank_factor_counterfactual_electricity_kWh'),reference_DHW_electricity_min_kWh=refel['minimum'],reference_DHW_electricity_max_kWh=refel['maximum'],DHW_wood_assigned_loss_kWh=agg('DHW_wood_assigned_loss_kWh'),reference_DHW_wood_min_kWh=rw['minimum'],reference_DHW_wood_max_kWh=rw['maximum'],posting=False))
save('bivalent_dhw_partload_monthly.csv',bi);save('bivalent_dhw_partload_annual.csv',bia)
solar=[];sa=[];hor=[.92,.99,1,1,1,1,1,1,1,.99,.96,.89];xval=[.14,.13,.115,.105,.1,.095,.09,.09,.095,.11,.125,.14]
for plan in ['solar-boundary','solar-split-cap','solar-shared-boiler']:
 for x in read(plan):
  d=x['data'];z=d['zone'];l=z['ledger'];case=x['id'];area=.8*d['area'];horizontal=d['b12GSolar']['horizontal'];plane=d['b12GSolar']['south45'];bal=z['finalBalance'];rows=[]
  for i,(m,g,k) in enumerate(zip(bal['serviceBalanceMonths'],z['heatingGeneration']['months'],months)):
   qh=m['requiredHeating'];qt=m['requiredDhw'];q=qh+qt;share=qh/q if q else 0;twshare=qt/q if q else 0;p=g['nominalPowerPerSystemKilowatts'];hours=g['availableHours'];fc=g['loadFactor'];principal=g['boilerOrHeatExchangerLossKilowattHours'];cyc=g['combinedCyclingLossKilowattHours'];loss=principal+cyc
   chk('eq101',g['requiredCombinedKilowattHours'],q);chk('eq107',g['runtimeHours'],q/p);chk('share_H',g['heatingShare'],share);chk('share_TW',g['dhwShare'],twshare);chk('eq114_conditional',g['combinedBoilerMeanTemperatureCelsius'],max(40,g['meanHeatingCircuitTemperatureCelsius']+(g['dhwTemperatureBasisCelsius']-g['meanHeatingCircuitTemperatureCelsius'])*twshare));chk('eq115_116',principal,mod_loss(p,hours,fc,g['eta100'],g['eta30'],g['standbyLossFraction']));chk('eq118',cyc,.6*(g['heatingCyclingLossKilowattHours']+g['dhwCyclingLossKilowattHours']));chk('combined_loss',g['combinedGenerationLossBeforeAllocationKilowattHours'],loss);chk('loss_H',g['heatingGenerationLossKilowattHours'],share*loss);chk('loss_TW',g['dhwGenerationLossKilowattHours'],twshare*loss);chk('carrier_H',l['generationFinalEnergySolidBiogenicHeating'][k],qh+share*loss);chk('carrier_TW',l['generationFinalEnergySolidBiogenicDhw'][k],qt+twshare*loss)
   sh=l['solarThermalYieldHeating'][k];st=l['solarThermalYieldDhw'][k];hl=sum(l[f'heating{part}Losses'][k] for part in ['Emission','Distribution','Storage']);tl=sum(l[f'dhw{part}Losses'][k] for part in ['Emission','Distribution','Storage']);fraction=m['heatingFraction'];ql=max(0,m['signedHeatTransfer']*fraction);gains=max(0,m['baseGains']*fraction)+bal['recoverableHeatingLossesKilowattHours'][k]+m['finalDhwRecovery']+bal['recoverableAirHeatingLossesKilowattHours'][k];hbase=max(0,ql+hl-eta(ql,gains,m['numericalParameter'])*gains);twbase=max(0,m['usefulDhw']+tl-.5*(m['dhwDistributionAuxiliaryBeforeGeneration']+m['dhwExchangerAuxiliaryBeforeGeneration']));
   gross=6.25*plane[i]*hor[i]*(.77-1.9*xval[i]);pipe=(30*(10+.05*area)+37*(2+.018*area))*.2*1500*horizontal[i]/sum(horizontal)/1000;net=max(0,.95*gross-pipe);hot=float(re.search(r'hot-readiness counterfactual=([0-9.eE+-]+)',g['branch']).group(1)) if 'hot-readiness counterfactual=' in g['branch'] else 0
   row=dict(plan=plan,case_id=case,month=i+1,heating_fraction=fraction,heating_need_before_solar_eq169_kWh=hbase,DHW_need_before_solar_eq38_kWh=twbase,legacy_cap_basis_kWh=z['usefulSpaceHeatingDemandKilowattHours'][k]+hl+m['usefulDhw']+tl,uncapped_net_solar_kWh=net,solar_heat_kWh=sh,solar_DHW_kWh=st,boiler_required_H_kWh=qh,boiler_required_DHW_kWh=qt,boiler_principal_loss_kWh=principal,combined_cycling_loss_kWh=cyc,boiler_hot_zero_demand_counterfactual_kWh=hot,boiler_fuel_H_kWh=qh+share*loss,boiler_fuel_DHW_kWh=qt+twshare*loss,posting=False);rows.append(row)
  period=[v for v in rows if v['heating_fraction']>1e-12];need=sum(v['heating_need_before_solar_eq169_kWh']+v['DHW_need_before_solar_eq38_kWh'] if plan=='solar-split-cap' else v['legacy_cap_basis_kWh'] for v in period);yield_=sum(v['uncapped_net_solar_kWh'] for v in period);scale=min(1,.2*need/yield_) if yield_ else 1
  for v in rows:
   available=v['uncapped_net_solar_kWh']*(scale if v['heating_fraction']>1e-12 else 1);expectedH=min(available,v['heating_need_before_solar_eq169_kWh']);expectedTW=min(max(0,available-expectedH),v['DHW_need_before_solar_eq38_kWh']);chk('solar_Eq169_priority_H',v['solar_heat_kWh'],expectedH);chk('solar_Eq168_priority_TW',v['solar_DHW_kWh'],expectedTW);v['available_after_cap_kWh']=available;v['unallocated_available_solar_kWh']=available-expectedH-expectedTW;solar.append(v)
  agg=lambda k:sum(v[k] for v in rows);sa.append(dict(plan=plan,case_id=case,heating_period_cap_scale=scale,solar_H_kWh=agg('solar_heat_kWh'),solar_DHW_kWh=agg('solar_DHW_kWh'),boiler_required_H_kWh=agg('boiler_required_H_kWh'),boiler_required_DHW_kWh=agg('boiler_required_DHW_kWh'),boiler_principal_loss_kWh=agg('boiler_principal_loss_kWh'),combined_cycling_loss_kWh=agg('combined_cycling_loss_kWh'),zero_demand_shutdown_months=sum(v['boiler_hot_zero_demand_counterfactual_kWh']>0 for v in rows),hot_zero_demand_counterfactual_kWh=agg('boiler_hot_zero_demand_counterfactual_kWh'),boiler_fuel_H_kWh=agg('boiler_fuel_H_kWh'),boiler_fuel_DHW_kWh=agg('boiler_fuel_DHW_kWh'),posting=False))
save('solar_boiler_monthly.csv',solar);save('solar_boiler_annual.csv',sa)
summary=dict(bivalent_vectors=len(bia),bivalent_cells=cells,bivalent_months=len(bi),solar_vectors=len(sa),solar_months=len(solar),checks=sum(checks.values()),check_counts=dict(checks),max_absolute_error=maxerr,admissions=0,limitations='Frozen-input arithmetic checks of actual EPB receipts. DHW tank part-load factor and solar shutdown counterfactual are non-posting and not normative conclusions.')
(out/'service_boundary_summary.json').write_text(json.dumps(summary,indent=2)+'\n');print(json.dumps(summary,indent=2))
