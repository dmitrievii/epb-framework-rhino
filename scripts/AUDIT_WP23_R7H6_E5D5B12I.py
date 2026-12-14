#!/usr/bin/env python3
"""Independent gas service ledger reconstruction; reference targets never enter the forward model."""
import csv,json,sys,math,hashlib,calendar
from pathlib import Path
from collections import Counter
E,P=map(Path,sys.argv[1:]); root=Path(__file__).resolve().parents[1]
A='H5056_2_FINAL_RECERTIFICATION_113.csv'; M='H5056_2_MONTHLY_1356.csv'; months=[calendar.month_name[i].lower() for i in range(1,13)]
read=lambda p:json.loads(p.read_text()); rows=lambda p:list(csv.DictReader(p.open()))
checks=Counter(); err=0.
def ck(v,k):
 checks[k]+=1
 if not v: raise AssertionError(k)
def eq(a,b,k):
 global err
 err=max(err,abs(a-b)); ck(math.isclose(a,b,abs_tol=1e-8,rel_tol=1e-11),(k) )
def write(name,data):
 with (E/f'B12I_{name}.csv').open('w',newline='') as f:
  w=csv.DictWriter(f,fieldnames=list(data[0]));w.writeheader();w.writerows(data)
annual=[]; monthly=[]; services=[]; coefficients=[]; refmetrics=[]; reg=[]; snapshots={}
oracle={str(x['combination']):x['tables'] for x in read(root/'validation/AT2025_IMMUTABLE_ORACLE/H5050_2_2025/oracle.json')['resultSets']}
factors={'gas':(1.10,1.10,0.,.201),'el':(1.43,.43,1.,.074)}; keys=('PEB_total','PEB_nonrenewable','PEB_renewable','CO2eq')
for mode in ('gas-fan-loss','gas-fan-direct','gas-loss-final','gas-direct-final'):
 isref=mode.endswith('final'); direct='direct' in mode; ratio=.65 if direct else 1.25; loss=ratio+.40-1
 ar={x['id']:x for x in rows(E/mode/A)}; mr={(x['id'],int(x['month'])):x for x in rows(E/mode/M)}
 traces=read(E/mode/('maximum-reference-trace.json' if isref else 'service-balance-trace.json'));ck(len(traces)==len(ar)==(2 if isref else 4),'case_count')
 for t in traces:
  id=t['id'];d=t['data'];r=ar[id];ck(not d['statutoryAdmission'] and r['classification']=='SOURCE_GAP' and r['production_execution_allowed']=='false','admission_hold'); combo='20' if t['table']==32 else '26';ck(t['table'] in (32,38),'scope')
  if isref:
   v=d['reference'];z=v['heating']['zones'][0];a=v['scenario']['grossFloorAreaSquareMetres'];f={x['use']:x['energyKilowattHours'] for x in v['carrierLedger']['flows']};ck({(x['use'],x['carrier']) for x in v['carrierLedger']['flows']}=={(0,2),(1,2),(2,5),(7,5)},'reference_carrier_scope');ov=v['definition']['overrides'];ck(ov['nominalHeatingPowerKilowatts']==220 and ov['heatingFlowTemperatureCelsius']==40 and ov['heatingReturnTemperatureCelsius']==30 and ov['dhwMeanTemperatureCelsius']==60,'reference_overrides');top=v['definition']['dhwTopology']['lossInput'];ck(top['storageType']==9 and top['storageLocation']==1 and top['storageConnectionsInsulated'] and not top['hasCirculation'] and top['systemUnitCount']==1,'reference_storage_topology');ck(v['definition']['heatingStorageAuthoring'] is None and not v['definition']['storageTopology'],'no_buffer');ck(not v['statutoryAdmission'] and not v['scenario']['isComplete'],'reference_hold'); fan=None
  else:
   z=d['zone'];a=d['area'];f={x['use']:dict(zip(months,x['energy'])) for x in d['flows']};ck({(x['use'],x['carrier']) for x in d['flows']}==({('SpaceHeating','GaseousFossil'),('DomesticHotWater','GaseousFossil'),('HeatingAuxiliary','Electricity')}|({('Ventilation','Electricity')} if t['table']==38 else set())),'actual_carrier_scope');fan=d['b12GFan'];ck((fan is not None)==(t['table']==38),'fan_scope')
  l=z['ledger'];b=z['finalBalance'];dh=z['dhwLosses'];bf=dh['totalReferenceFloorAreaSquareMetres'];eq(dh['storageVolumePerSystemLitres'],bf*(2.5 if isref else 1.75),'storage_volume');eq(dh['storageConnectionLossPerSystemWattsPerKelvin'],.66,'connection_loss');eq(dh['storageMeanTemperatureCelsius'],60,'storage_temperature'); totals=[0.]*4; required=[0.,0.]; fans=0.; mm=0; maxerr=0.
  for j,m in enumerate(months):
   bm=b['serviceBalanceMonths'][j];ax=z['auxiliaryEnergy']['months'][j];qh,qw=bm['requiredHeating'],bm['requiredDhw'];qh=max(0,qh);qw=max(0,qw);required[0]+=qh;required[1]+=qw
   gh,gw=ratio*qh,ratio*qw;eh,ew=.4*qh,.4*qw;lh,lw=loss*qh,loss*qw
   for val,key in [(gh,'generationFinalEnergyGaseousHeating'),(gw,'generationFinalEnergyGaseousDhw'),(eh,'heatPumpEnvironmentalYieldHeating'),(ew,'heatPumpEnvironmentalYieldDhw'),(lh,'heatingGenerationLosses'),(lw,'dhwGenerationLosses'),(0,'generationFinalEnergyElectricityHeating'),(0,'generationFinalEnergyElectricityDhw')]:eq(val,l[key][m],key)
   eq(gh+eh,qh+lh,'heating_first_law');eq(gw+ew,qw+lw,'dhw_first_law');eq(gh+gw+eh+ew,qh+qw+lh+lw,'combined_first_law');eq(lh,(lh+lw)*qh/(qh+qw),'combined_proportional_loss');eq(lw,(lh+lw)*qw/(qh+qw),'combined_proportional_loss')
   if fan:
    p=fan['flow']*(fan['supplySFP']+fan['extractSFP'])/3600000;eq(p,fan['power'],'fan_power');fe=p*fan['dailyHours']*fan['usageDays'][j]*fan['heatingDays'][j]/fan['calendarDays'][j];eq(fe,fan['fan'][j],'fan_runtime');eq(fe,f['Ventilation'][m],'fan_carrier')
   else:fe=0.
   fans+=fe;eq(fe,l['ventilationFanAuxiliaryElectricity'][m],'fan_ledger');eq(ax['heatingRuntimeHours'],qh/ax['heatingRuntimePowerTotalKilowatts'],'heating_equivalent_runtime');eq(ax['heatingHydronicDistributionAuxiliaryKilowattHours'],ax['heatingRuntimeHours']*ax['heatingPumpPowerKilowatts'],'heating_pump_energy');eq(ax['dhwStorageAuxiliaryKilowattHours'],.001*(44+.076*a*.8)*2.5*bm['usefulDhw']/ax['dhwChargingPowerKilowatts'],'dhw_eq227_228');haux=ax['heatingTotalAuxiliaryKilowattHours']+fe;waux=ax['dhwTotalAuxiliaryKilowattHours'];eq(haux,l['auxiliaryEnergyHeating'][m],'heating_aux_ledger');eq(waux,l['auxiliaryEnergyDhw'][m],'dhw_aux_ledger')
   eq(gh,f[0 if isref else 'SpaceHeating'][m],'heating_gas_flow');eq(gw,f[1 if isref else 'DomesticHotWater'][m],'dhw_gas_flow');eq(haux+waux,f[2 if isref else 'HeatingAuxiliary'][m]+fe,'aux_flow_once');heb=gh+gw+haux+waux;eq(heb,z['heatingEnergyDemandKilowattHours'][m],'heb_sum');rec=mr[id,j+1];target=float(rec['expected_heb_kwh']);eq(heb,float(rec['actual_heb_kwh']),'monthly_receipt');eq(heb-target,float(rec['delta_kwh']),'monthly_delta');ok=abs(heb-target)<=.005;ck(ok==(rec['numeric_pass']=='True'),'monthly_rounding');mm+=ok;maxerr=max(maxerr,abs(heb-target));vals=[gh,gw,haux,waux];totals=[x+y for x,y in zip(totals,vals)]
   key=(id,j);snapshot=[qh,qw,haux,waux,fe,dh['storageLosses'][m]]
   if direct:
    for x,y in zip(snapshot,snapshots[key]):eq(x,y,'gas_interpretation_input_invariance')
   else:snapshots[key]=snapshot
   if isref:
    hh=f[7][m];sc=v['scenario'];eq(heb,sc['heatingEnergyDemand'][m],'reference_heb');eq(heb+hh,sc['finalEnergyDemand'][m],'reference_eeb');
    for k,g,e in zip(('primaryEnergyDemand','primaryEnergyNonRenewable','primaryEnergyRenewable','carbonDioxideEquivalentKilograms'),factors['gas'],factors['el']):eq(g*(gh+gw)+e*(haux+waux+hh),sc[k][m],'reference_conversion_'+k)
   monthly.append(dict(mode=mode,id=id,month=j+1,required_heat=qh,required_dhw=qw,heat_gas=gh,dhw_gas=gw,heat_env=eh,dhw_env=ew,heat_loss=lh,dhw_loss=lw,heat_aux=haux,dhw_aux=waux,fan=fe,heb=heb,official=target,delta=heb-target,match=ok,heating_runtime=ax['heatingRuntimeHours'],heating_runtime_rating=ax['heatingRuntimePowerTotalKilowatts'],dhw_charge_rating=ax['dhwChargingPowerKilowatts']))
  heb=sum(totals)/a;eq(heb,float(r['actual_annual_specific']),'annual_heb');eq(maxerr,float(r['monthly_max_delta_kwh']),'max_monthly_error');target=float(r['official_annual_specific']);ck(not(abs(heb-target)<=.005 and mm==12),'no_new_complete_match');annual.append(dict(mode=mode,id=id,heat_gas=totals[0],dhw_gas=totals[1],heat_aux=totals[2],dhw_aux=totals[3],fan=fans,required_heat=required[0],required_dhw=required[1],heb=heb,official=target,monthly_matches=mm,max_monthly_error=maxerr,storage_l=dh['storageVolumePerSystemLitres']))
  if isref:
   eeb=(sum(totals)+sum(f[7].values()))/a;eq(eeb,v['scenario']['finalEnergyKilowattHoursPerSquareMetreYear'],'annual_reference_eeb');target=next(x['value'] for x in oracle[combo]['certificate']['metrics'] if x['quantity']=='EEBRK,zul');refmetrics.append(dict(mode=mode,id=id,eeb=eeb,official=target,delta=eeb-target,match=abs(eeb-target)<=.005));continue
  rr=oracle[combo]['reference' if t['semanticCase']=='REAL_REFERENCE' else 'site']['rows']
  for col,en,ca,req in zip(('HEB_RH','HEB_TW','HEB_RH_HE','HEB_TW_HE'),totals,('gas','gas','el','el'),required+[0,0]):
   lo=0.;hi=math.inf;matches=0
   for k,factor in zip(keys,factors[ca]):
    target=rr[k][col];value=en*factor/a;matches+=abs(value-target)<=.005
    if factor:lo=max(lo,(target-.005)*a/factor);hi=min(hi,(target+.005)*a/factor)
    else:ck(abs(target)<=.005,'zero_factor_target')
   ck(lo<=hi,'reference_interval_feasible');services.append(dict(mode=mode,id=id,service=col,carrier=ca,actual=en,reference_lower=lo,reference_upper=hi,indicator_matches=matches,interval_match=lo<=en<=hi))
   if ca=='gas' and not direct:coefficients.append(dict(id=id,service=col,frozen_required=req,necessary_lower=lo/req,necessary_upper=hi/req))
for col in ('HEB_RH','HEB_TW'):
 vals=[x for x in coefficients if x['service']==col];ck(max(x['necessary_lower'] for x in vals)>min(x['necessary_upper'] for x in vals),'no_common_coefficient_'+col)
for mode,names in [('default',(A,M)),('consolidated',(A,M)),('conventional',(A,M)),('h5050',('h5050-phase3.33-case-census.csv','h5050-phase3.33-branch-comparison.csv','h5050-phase3.33-blocker-matrix.csv'))]:
 for name in names:
  x=rows(E/mode/name);y=rows(P/mode/name);ck(len(x)==len(y),'regression_size');
  for a,b in zip(x,y):ck(a==b,'regression_record')
  same=(E/mode/name).read_bytes()==(P/mode/name).read_bytes();ck(same,'regression_bytes');reg.append(dict(mode=mode,file=name,records=len(x),changed=0,byte_identical=same,sha256=hashlib.sha256((E/mode/name).read_bytes()).hexdigest()))
coverage=rows(P/'B12H_COVERAGE.csv');ck(len(coverage)==113 and sum(x['union_match']=='True' for x in coverage)==82 and sum(x['union_executable']=='True' for x in coverage)==109,'inherited_coverage');h=rows(E/'h5050'/'h5050-phase3.33-case-census.csv');ck(len(h)==44 and all(x['StrictPart2Accepted']=='false' for x in h) and sum(x['ExecutionStatus']=='EXECUTED_PARTIAL' for x in h)==36,'h5050_hold');ck((E/'Phase54.exit').read_text().strip()=='0','phase54_pass')
for name,data in [('ANNUAL',annual),('MONTHLY',monthly),('SERVICES',services),('NECESSARY_COEFFICIENT_INTERVALS',coefficients),('REFERENCE_EEB',refmetrics),('REGRESSION',reg),('COVERAGE',coverage)]:write(name,data)
s=dict(checks=sum(checks.values()),groups=dict(checks),maximum_absolute_arithmetic_delta=err,targeted_annual=len(annual),targeted_months=len(monthly),service_interval_checks=len(services),service_interval_matches=sum(x['interval_match'] for x in services),reference_eeb_checks=len(refmetrics),reference_eeb_matches=sum(x['match'] for x in refmetrics),regression_records=sum(x['records'] for x in reg),regression_byte_identical_files=sum(x['byte_identical'] for x in reg),union_executable=109,union_matches=82,strict_admission=0,h5050_partial=36,status='HOLD');(E/'B12I_SUMMARY.json').write_text(json.dumps(s,indent=2)+'\n');print(json.dumps(s,indent=2))
