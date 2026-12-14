#!/usr/bin/env python3
"""Independent receipt arithmetic and frozen-boundary tests; never feed oracle targets into solver."""
import csv,json,math,sys,calendar,hashlib
from pathlib import Path
from collections import Counter
E,P=map(Path,sys.argv[1:3]); root=Path(__file__).resolve().parents[1]
A='H5056_2_FINAL_RECERTIFICATION_113.csv'; M='H5056_2_MONTHLY_1356.csv'; T='service-balance-trace.json'
months=[calendar.month_name[i].lower() for i in range(1,13)]; checks=Counter(); err=0.
def ck(v,k):
 checks[k]+=1
 if not v:raise AssertionError(k)
def eq(a,b,k):
 global err
 err=max(err,abs(a-b));ck(math.isclose(a,b,abs_tol=1e-8,rel_tol=1e-12),(k,a,b) if not math.isclose(a,b,abs_tol=1e-8,rel_tol=1e-12) else k)
def rows(p):
 with p.open(newline='') as f:return list(csv.DictReader(f))
def read(p):return json.loads(p.read_text())
def write(n,d):
 with (E/('B12H_'+n+'.csv')).open('w',newline='') as f:
  w=csv.DictWriter(f,fieldnames=list(d[0]));w.writeheader();w.writerows(d)
def passed(r):return bool(r['actual_annual_specific']) and r['monthly_pass']=='True' and abs(float(r['annual_delta']))<=.005
annual=[];monthly=[];service=[];capacity=[];pipes=[];reg=[]; pairs={}
oracle={s['combination']:s['tables'] for s in read(root/'validation/AT2025_IMMUTABLE_ORACLE/H5050_2_2025/oracle.json')['resultSets']}
for mode in ('solar-boundary','solar-cap','solar-split','solar-split-cap','solar-shared-boiler'):
 ar={r['id']:r for r in rows(E/mode/A)}; mr={(r['id'],int(r['month'])):r for r in rows(E/mode/M)}
 trace=read(E/mode/T);ck(len(trace)==len(ar)==2,'case_count')
 for t in trace:
  id=t['id'];d=t['data'];z=d['zone'];l=z['ledger'];b=z['finalBalance'];a=d['area'];f={v['use']:dict(zip(months,v['energy'])) for v in d['flows']};dh=z['dhwLosses'];ax=z['auxiliaryEnergy'];r=ar[id];ck(not d['statutoryAdmission'] and not z['validationCaseNumericallyAccepted'] and r['classification']=='SOURCE_GAP' and r['production_execution_allowed']=='false','admission_hold');ck(set(f)=={'SpaceHeating','DomesticHotWater','HeatingAuxiliary'},'carrier_ownership'); totals=[0.]*4; yH=yD=solar=transfer=hpump=0.; mp=0
  for j,m in enumerate(months):
   i=j+1;bm=b['serviceBalanceMonths'][j];h=z['heatingDistribution']['months'][j];pa=h['pipeAudit'];am=ax['months'][j];g=z['heatingGeneration']['months'][j];days=calendar.monthrange(2025,i)[1];bf=dh['totalReferenceFloorAreaSquareMetres']; k=.2*(1.5*(7.5+.048*bf)+1.25*.1*bf+1.18*.7*bf);eq(k,33.67656,'pipe_conductance_formula')
   if pa:
    eq(pa['conditionedConductanceWattsPerKelvin'],k,'pipe_conductance_receipt');eq(pa['unconditionedConductanceWattsPerKelvin'],0,'pipe_location');eq(h['totalDistributionLossKilowattHours'],k*h['conditionedTemperatureDifferenceKelvin']*h['heatingDays']*pa['dailyOperatingHours']/1000,'pipe_thermal_loss')
   pump=.001*(45+.110*bf);eq(am['heatingPumpPowerKilowatts'],pump,'table56_pump');eq(am['heatingHydronicDistributionAuxiliaryKilowattHours'],pump*bm['requiredHeating']/25,'eq243_heat_equivalent_candidate'); hpump+=am['heatingHydronicDistributionAuxiliaryKilowattHours']
   sh=l['solarThermalYieldHeating'][m];sd=l['solarThermalYieldDhw'][m];s=ax['solarAuxiliary'][m];hor=d['b12GSolar']['horizontal'];eq(s,(3*days*24+(67.5*1500+7*7500)*hor[j]/sum(hor))/1000,'eq257_solar_aux');ck(sh>=0 and sd>=0,'nonnegative_yields');tw=s*sd/(sh+sd) if mode in ('solar-split','solar-split-cap','solar-shared-boiler') and sh+sd>0 else 0;ck(sh+sd>0 or s==0 or mode in ('solar-boundary','solar-cap'),'split_nonzero_denominator');eq(l['auxiliaryEnergyHeating'][m],ax['heatingTotalAuxiliary'][m]+s-tw,'heating_solar_split');eq(l['auxiliaryEnergyDhw'][m],ax['dhwTotalAuxiliary'][m]+tw,'dhw_solar_split');eq(sum([l['auxiliaryEnergyHeating'][m],l['auxiliaryEnergyDhw'][m]]),ax['totalSection13Auxiliary'][m],'section13_conservation')
   if mode=='solar-shared-boiler':
    ht=1.5*bm['requiredHeating']/25;dt=1.5*bm['requiredDhw']/25;ck(ht+dt<=24*days,'shared_device_calendar');eq(am['heatingBoilerAuxiliaryKilowattHours'],.075*ht,'eq249_heating_fan');eq(am['dhwBoilerAuxiliaryKilowattHours'],.075*dt,'eq249_dhw_fan_candidate');eq(am['heatingBiomassFeedAuxiliaryKilowattHours'],ht,'eq252_heating_feed');eq(am['dhwBiomassFeedAuxiliaryKilowattHours'],dt,'eq252_dhw_feed_candidate')
   vals=[f['SpaceHeating'][m],f['DomesticHotWater'][m],l['auxiliaryEnergyHeating'][m],l['auxiliaryEnergyDhw'][m]];heb=sum(vals);eq(vals[0],b['heatingComponentKilowattHours'][m],'heating_carrier');eq(vals[1],b['dhwComponentKilowattHours'][m],'dhw_carrier');eq(sum(vals[2:]),f['HeatingAuxiliary'][m],'aux_carrier');eq(heb,z['heatingEnergyDemandKilowattHours'][m],'heb_sum');v=mr[id,i];ref=float(v['expected_heb_kwh']);eq(heb,float(v['actual_heb_kwh']),'monthly_receipt');eq(heb-ref,float(v['delta_kwh']),'monthly_delta');ok=abs(heb-ref)<=.005;ck(ok==(v['numeric_pass']=='True'),'rounding');mp+=ok;totals=[x+y for x,y in zip(totals,vals)];yH+=sh;yD+=sd;solar+=s;transfer+=tw
   if mode in ('solar-boundary','solar-cap'):pairs[mode,id,i]=[heb,vals[0],vals[1],s,sh,sd]
   if mode in ('solar-split','solar-split-cap'):
    old=pairs['solar-boundary' if mode=='solar-split' else 'solar-cap',id,i]
    for x,y in zip(old,[heb,vals[0],vals[1],s,sh,sd]):eq(x,y,'split_invariance')
   monthly.append(dict(mode=mode,id=id,month=i,heat=vals[0],dhw=vals[1],heat_aux=vals[2],dhw_aux=vals[3],heb=heb,official=ref,delta=heb-ref,match=ok,pipe_loss=h['totalDistributionLossKilowattHours'],pump=am['heatingHydronicDistributionAuxiliaryKilowattHours'],solar_h=sh,solar_dhw=sd,solar_aux=s,solar_aux_to_dhw=tw,boiler_h_aux=am['heatingBoilerAuxiliaryKilowattHours']+am['heatingBiomassFeedAuxiliaryKilowattHours'],boiler_dhw_aux=am['dhwBoilerAuxiliaryKilowattHours']+am['dhwBiomassFeedAuxiliaryKilowattHours']))
  heb=sum(totals)/a;eq(heb,float(r['actual_annual_specific']),'annual_heb');ck(not passed(r),'no_new_complete_match');annual.append(dict(mode=mode,id=id,heat=totals[0],dhw=totals[1],heat_aux=totals[2],dhw_aux=totals[3],heb=heb,official=float(r['official_annual_specific']),monthly_matches=mp,max_monthly_error=max(abs(float(mr[id,i]['delta_kwh'])) for i in range(1,13)),solar_h=yH,solar_dhw=yD,solar_aux=solar,solar_aux_to_dhw=transfer,pump=hpump))
  ref=oracle['34']['reference' if t['semanticCase']=='REAL_REFERENCE' else 'site']['rows']
  for col,en,ca in zip(('HEB_RH','HEB_TW','HEB_RH_HE','HEB_TW_HE'),totals,('wood','wood','el','el')):
   lower=0.;upper=math.inf;matches=0
   for name,factor in zip(('PEB_total','PEB_nonrenewable','PEB_renewable','CO2eq'),(1.13,.1,1.03,.009) if ca=='wood' else (1.43,.43,1.,.074)):
    target=ref[name][col];value=en*factor/a;matches+=abs(value-target)<=.005;lower=max(lower,(target-.005)*a/factor);upper=min(upper,(target+.005)*a/factor)
   ck(lower<=upper,'reference_interval_feasible');service.append(dict(mode=mode,id=id,service=col,carrier=ca,actual=en,reference_lower=lower,reference_upper=upper,indicator_matches=matches,interval_match=lower<=en<=upper))
# Capacity source boundary and fixed-input upper bound, using preserved compiled B12G receipts.
for t in read(P/'central-exchanger'/T):
 z=t['data']['zone'];dh=z['dhwLosses'];n=dh['systemUnitCount'];bf=dh['referenceFloorAreaPerSystemSquareMetres'];rating=.1*(28*bf/1000/.036)**.7;ck(n==36,'equipment_count')
 for j,g in enumerate(z['heatingGeneration']['months']):
  days=calendar.monthrange(2025,j+1)[1];q=g['requiredCombinedKilowattHours'];rt=q/(rating*n);eq(rating,g['dhwNominalPowerPerSystemKilowatts'],'eq43_unit_power');eq(rt,g['runtimeHours'],'eq108_runtime');eq(.02*q,g['secondaryHeatExchangerLossKilowattHours'],'eq121_secondary');eq(.7*45*rating*n*g['availableHours']/1000,g['tertiaryHeatExchangerLossKilowattHours'],'eq122_tertiary');eq(g['heatingGenerationLossKilowattHours']+g['dhwGenerationLossKilowattHours'],g['combinedGenerationLossBeforeAllocationKilowattHours'],'generator_loss_allocation');capacity.append(dict(id=t['id'],month=j+1,rating_per_unit=rating,aggregate_rating=rating*n,required_combined=q,equivalent_hours=rt,calendar_hours=days*24,minimum_capacity_if_actual_runtime=q/(days*24),exceeds_calendar=rt>days*24,secondary_loss=g['secondaryHeatExchangerLossKilowattHours'],tertiary_loss=g['tertiaryHeatExchangerLossKilowattHours']))
for t in read(P/'gross-runtime'/T):
 z=t['data']['zone'];dh=z['dhwLosses'];p=dh['twoPipe'];n=dh['systemUnitCount'];power=p['combinedHeatExchangerPowerPerSystemKilowatts'];
 for j,m in enumerate(months):
  temp=p['sharedPipeMeanTemperatureCelsius'][m];eq(temp,60,'part2_max_temperature');rt=z['heatingDistribution']['months'][j]['returnTemperatureCelsius'];ck(rt is None or rt<=temp,'return_at_or_below_max');F=p['fullTimeConditionedSharedLosses'][m]+p['fullTimeUnconditionedSharedLosses'][m];C=power*n*calendar.monthrange(2025,j+1)[1]*24;ck(C>F>=0,'positive_denominator');r=p['runtimeFractions'][j];N=r*(C-F);W=p['weightedConditionedSharedLosses'][m]+p['weightedUnconditionedSharedLosses'][m];eq(N*F/(C-F),W,'fixed_input_shared_upper_bound');# W(F)=N*F/(C-F) monotonic for 0<=F<C, N>=0.
  ck(N>=0,'monotone_positive_numerator');pipes.append(dict(id=t['id'],month=j+1,part2_temperature=temp,heating_return=rt,full_shared_upper_bound=F,weighted_shared_upper_bound=W,capacity_energy=C,frozen_numerator=N,derivative=N*C/(C-F)**2))
for mode,names in [('default',(A,M)),('consolidated',(A,M)),('conventional',(A,M)),('h5050',('h5050-phase3.33-case-census.csv','h5050-phase3.33-branch-comparison.csv','h5050-phase3.33-blocker-matrix.csv'))]:
 for name in names:
  a=rows(E/mode/name);b=rows(P/mode/name);ck(len(a)==len(b),'regression_size')
  for x,y in zip(a,b):ck(x==y,'regression_record')
  reg.append(dict(mode=mode,file=name,records=len(a),changed=0,byte_identical=(E/mode/name).read_bytes()==(P/mode/name).read_bytes(),sha256=hashlib.sha256((E/mode/name).read_bytes()).hexdigest()))
base=rows(E/'consolidated'/A);ref=rows(E/'conventional'/A);ck(sum(map(passed,base))==78,'consolidated_matches');ck(sum(map(passed,ref))==4,'reference_matches');coverage=rows(P/'B12G_COVERAGE.csv');ck(len(coverage)==113 and sum(x['union_match']=='True' for x in coverage)==82 and sum(x['union_executable']=='True' for x in coverage)==109,'inherited_union_coverage')
h=rows(E/'h5050'/'h5050-phase3.33-case-census.csv');ck(len(h)==44 and all(x['StrictPart2Accepted']=='false' for x in h) and sum(x['ExecutionStatus']=='EXECUTED_PARTIAL' for x in h)==36,'h5050_hold');ck((E/'Phase54.exit').read_text().strip()=='0','phase54_pass')
for name,data in [('ANNUAL',annual),('MONTHLY',monthly),('SERVICES',service),('CAPACITY',capacity),('PIPE_TOPOLOGY',pipes),('REGRESSION',reg),('COVERAGE',coverage)]:write(name,data)
s=dict(checks=sum(checks.values()),groups=dict(checks),maximum_absolute_arithmetic_delta=err,targeted_annual=len(annual),targeted_months=len(monthly),service_interval_checks=len(service),service_interval_matches=sum(x['interval_match'] for x in service),capacity_months=len(capacity),t25_overruns=sum(x['exceeds_calendar'] for x in capacity if x['id'].startswith('T25-')),pipe_bound_months=len(pipes),regression_records=sum(x['records'] for x in reg),regression_byte_identical_files=sum(x['byte_identical'] for x in reg),union_executable=109,union_matches=82,strict_admission=0,h5050_partial=36,status='HOLD')
(E/'B12H_SUMMARY.json').write_text(json.dumps(s,indent=2)+'\n');print(json.dumps(s,indent=2))
