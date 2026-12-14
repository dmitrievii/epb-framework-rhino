#!/usr/bin/env python3
"""Post-calculation checks only. No target-derived coefficients are passed to C#."""
import csv,json,math,sys,calendar,re,hashlib
from pathlib import Path
from collections import Counter
E,P=map(Path,sys.argv[1:3]); root=Path(__file__).resolve().parents[1]
A='H5056_2_FINAL_RECERTIFICATION_113.csv'; M='H5056_2_MONTHLY_1356.csv'; T='service-balance-trace.json'
months=[calendar.month_name[i].lower() for i in range(1,13)]
checks=Counter(); err=0.
def ck(v,k):
 checks[k]+=1
 if not v:raise AssertionError(k)
def eq(a,b,k):
 global err
 err=max(err,abs(a-b));ck(math.isclose(a,b,abs_tol=1e-8,rel_tol=1e-12),(k) if math.isclose(a,b,abs_tol=1e-8,rel_tol=1e-12) else str((k,a,b)))
def rows(p):
 with p.open(newline='') as f:return list(csv.DictReader(f))
def read(p):return json.loads(p.read_text())
def write(n,d):
 with (E/('B12F_'+n+'.csv')).open('w',newline='') as f:
  w=csv.DictWriter(f,fieldnames=list(d[0]));w.writeheader();w.writerows(d)
def passed(r):return bool(r['actual_annual_specific']) and r['monthly_pass']=='True' and abs(float(r['annual_delta']))<=.005
oracle={s['combination']:s['tables'] for s in read(root/'validation/AT2025_IMMUTABLE_ORACLE/H5050_2_2025/oracle.json')['resultSets']}
comb={25:'13',30:'18',32:'20',36:'24',38:'26',50:'34'}
factors={'district':(1.19,.8,.39,.118),'gas':(1.1,1.1,0.,.201),'wood':(1.13,.1,1.03,.009),'el':(1.43,.43,1.,.074)}
annual=[];monthly=[];service=[];pipes=[];solar=[];gas=[];reg=[];fixture=[];auxiliary=[]
for mode in ('printed','full','direct'):
 ar={r['id']:r for r in rows(E/mode/A)}; mr={(r['id'],int(r['month'])):r for r in rows(E/mode/M)}
 trace=read(E/mode/T);ck(len(trace)==len(ar)==(4 if mode=='direct' else 12),'case_count')
 for t in trace:
  id=t['id'];table=t['table'];d=t['data'];z=d['zone'];l=z['ledger'];b=z['finalBalance'];a=d['area'];f={v['use']:dict(zip(months,v['energy'])) for v in d['flows']};dh=z['dhwLosses'];an=z['annexDAggregation'];r=ar[id];ck(not d['statutoryAdmission'] and not z['completeHeatingEnergyDemandCalculated'] and not z['validationCaseNumericallyAccepted'] and r['classification']=='SOURCE_GAP' and r['production_execution_allowed']=='false','admission_hold');ck(set(f)=={'SpaceHeating','DomesticHotWater','HeatingAuxiliary'},'carrier_ownership')
  if table in (25,30,36):
   ck(an['unitCount']==36 and an['equipmentMultiplicity']==36,'fixture_units');eq(an['meanUnitGrossFloorAreaSquareMetres'],a/36,'area_per_unit');eq(dh['storageVolumePerSystemLitres'],175,'storage');fixture.append(dict(mode=mode,id=id,area=a,units=an['unitCount'],mean_area=an['meanUnitGrossFloorAreaSquareMetres'],storage_l=dh['storageVolumePerSystemLitres']))
  ax=z['auxiliaryEnergy']
  adk=('dhwDistributionAuxiliary','dhwStorageAuxiliary','dhwHeatExchangerAuxiliary','dhwGenerationAuxiliary')
  ahk=('heatingEmissionAuxiliary','heatingHydronicDistributionAuxiliary','heatingAirDistributionAuxiliary','heatingStorageAuxiliary','heatingGenerationAuxiliary')
  totals=[0.]*4;mp=0;hot=0.;off=0
  for i,m in enumerate(months,1):
   bm=b['serviceBalanceMonths'][i-1]; vals=[f['SpaceHeating'][m],f['DomesticHotWater'][m],l['auxiliaryEnergyHeating'][m],l['auxiliaryEnergyDhw'][m]]; h=sum(vals); eq(vals[0],b['heatingComponentKilowattHours'][m],'heating_carrier');eq(vals[1],b['dhwComponentKilowattHours'][m],'dhw_carrier');eq(sum(vals[2:]),f['HeatingAuxiliary'][m],'auxiliary_carrier');eq(h,z['heatingEnergyDemandKilowattHours'][m],'heb_sum');v=mr[id,i];ref=float(v['expected_heb_kwh']);eq(h,float(v['actual_heb_kwh']),'monthly_receipt');eq(h-ref,float(v['delta_kwh']),'monthly_delta');ok=abs(h-ref)<=.005;ck(ok==(v['numeric_pass']=='True'),'rounding');mp+=ok;totals=[x+y for x,y in zip(totals,vals)]
   eq(sum(ax[k][m] for k in adk),ax['dhwTotalAuxiliary'][m],'dhw_aux_components');eq(sum(ax[k][m] for k in ahk),ax['heatingTotalAuxiliary'][m],'heating_aux_components');eq(ax['heatingTotalAuxiliary'][m]+ax['dhwTotalAuxiliary'][m]+ax['heatPumpAuxiliary'][m]+ax['solarAuxiliary'][m],ax['totalSection13Auxiliary'][m],'section13_components');eq(ax['totalSection13Auxiliary'][m],sum(vals[2:]),'section13_ledger');auxiliary.append(dict(mode=mode,id=id,month=i,**{k:ax[k][m] for k in adk+ahk+('heatPumpAuxiliary','solarAuxiliary','dhwDistributionRecoveryCredit','dhwHeatExchangerRecoveryCredit')},heating_ledger=vals[2],dhw_ledger=vals[3]))
   monthly.append(dict(mode=mode,id=id,month=i,heating=vals[0],dhw=vals[1],heating_aux=vals[2],dhw_aux=vals[3],heb=h,official=ref,delta=h-ref,match=ok))
   if table in (30,36):
    p=dh['twoPipe'];n=dh['systemUnitCount'];power=p['combinedHeatExchangerPowerPerSystemKilowatts'];eq(power,.1*(dh['referenceFloorAreaPerSystemSquareMetres']*28/1000/.036)**.7,'eq43_power');F=p['fullTimeConditionedSharedLosses'][m]+p['fullTimeUnconditionedSharedLosses'][m];den=power*n*calendar.monthrange(2025,i)[1]*24-F;ck(den>0,'positive_denominator');q=max(0,z['usefulDhwHeatDemandKilowattHours'][m]+dh['emissionLosses'][m]+dh['branchTemperatureChangeLosses'][m]+dh['storageLosses'][m]-.5*(bm['dhwDistributionAuxiliaryBeforeGeneration']+bm['dhwExchangerAuxiliaryBeforeGeneration']));frac=(z['usefulSpaceHeatingDemandKilowattHours'][m]+q)/den;ck(0<=frac<=1,'unclamped_admissible');eq(frac,p['runtimeFractions'][i-1],'fixed_point');wc=p['weightedConditionedSharedLosses'][m];wu=p['weightedUnconditionedSharedLosses'][m];eq(wc,frac*p['fullTimeConditionedSharedLosses'][m],'conditioned_weight');eq(wu,frac*p['fullTimeUnconditionedSharedLosses'][m],'unconditioned_weight');eq(wc+wu+dh['branchTemperatureChangeLosses'][m],dh['distributionLosses'][m],'distribution_sum');pipes.append(dict(mode=mode,id=id,month=i,runtime=frac,power_per_unit=power,full_shared=F,weighted_shared=wc+wu,denominator=den,pre_recovery_heating=z['usefulSpaceHeatingDemandKilowattHours'][m],dhw_without_shared=q))
   if table==50:
    g=z['heatingGeneration']['months'][i-1];q=g['requiredCombinedKilowattHours'];cf=re.search(r'hot-readiness counterfactual=([0-9.eE+-]+)',g['branch']);ck(bool(cf)==(q==0),'shutdown_only_zero_residual');loss=float(cf[1]) if cf else 0.;hot+=loss;off+=bool(cf)
    if cf:
     for k in ('requiredHeatingKilowattHours','requiredDhwKilowattHours','availableHours','runtimeHours','standbyHours','combinedGenerationLossBeforeAllocationKilowattHours','heatingGenerationLossKilowattHours','dhwGenerationLossKilowattHours'):eq(g[k],0,'cold_shutdown')
    solar.append(dict(mode=mode,id=id,month=i,residual_heating=g['requiredHeatingKilowattHours'],residual_dhw=g['requiredDhwKilowattHours'],cold_shutdown=bool(cf),hot_counterfactual=loss,wood_heating=vals[0],wood_dhw=vals[1],aux=vals[2]+vals[3]))
   if table in (32,38):
    for suffix,k,index in [('Heating','requiredHeating',0),('Dhw','requiredDhw',1)]:
     q=bm[k];loss=l['heatingGenerationLosses' if index==0 else 'dhwGenerationLosses'][m];env=l['heatPumpEnvironmentalYield'+suffix][m];fuel=l['generationFinalEnergyGaseous'+suffix][m];eq(loss,(.05 if mode=='direct' else .65)*q,'gas_loss');eq(env,.4*q,'gas_environment');eq(fuel,q+loss-env,'gas_balance');eq(fuel,vals[index],'gas_carrier');gas.append(dict(mode=mode,id=id,month=i,service=suffix,required=q,loss=loss,environment=env,gas=fuel))
  heb=sum(totals)/a;eq(heb,float(r['actual_annual_specific']),'annual_heb');ck(not passed(r),'no_new_complete_match')
  annual.append(dict(mode=mode,id=id,area=a,heating=totals[0],dhw=totals[1],heating_aux=totals[2],dhw_aux=totals[3],heb=heb,official=float(r['official_annual_specific']),monthly_matches=mp,max_monthly_error=max(abs(float(mr[id,i]['delta_kwh'])) for i in range(1,13)),shutdown_months=off,hot_readiness_counterfactual=hot))
  branch='reference' if t['semanticCase']=='REAL_REFERENCE' else 'site';ref=oracle[comb[table]][branch]['rows'];carrier='district' if table in (25,30,36) else 'wood' if table==50 else 'gas'
  for col,en,ca in zip(('HEB_RH','HEB_TW','HEB_RH_HE','HEB_TW_HE'),totals,(carrier,carrier,'el','el')):
   lower=0.;upper=math.inf;matches=0
   for name,factor in zip(('PEB_total','PEB_nonrenewable','PEB_renewable','CO2eq'),factors[ca]):
    target=ref[name][col];value=en*factor/a;matches+=abs(value-target)<=.005
    if factor:lower=max(lower,(target-.005)*a/factor);upper=min(upper,(target+.005)*a/factor)
    else:ck(abs(target)<=.005,'zero_factor_reference')
   ck(lower<=upper,'reference_interval_feasible');service.append(dict(mode=mode,id=id,combination=comb[table],service=col,carrier=ca,actual=en,reference_lower=lower,reference_upper=upper,indicator_matches=matches,interval_match=lower<=en<=upper))
# Regression against B12E on all ordinary and reference-only routes.
for mode in ('default','consolidated','conventional','hp-default-rating'):
 for name in (A,M):
  a=rows(E/mode/name);b=rows(P/mode/name);ck(len(a)==len(b),'regression_size');changed=0
  for x,y in zip(a,b):
   ck(x['id']==y['id'] and x.get('month')==y.get('month'),'regression_key');
   if x!=y:ck(mode in ('default','consolidated') and x['id'].startswith('T25-'),'regression_scope');changed+=1
  reg.append(dict(mode=mode,file=name,records=len(a),changed=changed,unchanged=len(a)-changed,sha256=hashlib.sha256((E/mode/name).read_bytes()).hexdigest()))
base=rows(E/'consolidated'/A);old=rows(P/'B12E_COVERAGE.csv');ref={r['id']:r for mode in ('conventional','hp-default-rating') for r in rows(E/mode/A)};target={r['id']:r for r in rows(E/'printed'/A)};coverage=[]
for r,p in zip(base,old):
 ck(r['id']==p['id'],'coverage_key');id=r['id'];ex=bool(r['actual_annual_specific']) or id in ref or id in target;match=passed(r) or (id in ref and passed(ref[id])) or (id in target and passed(target[id]));ck(match==(p['union_match']=='True'),'preserved_matches');coverage.append(dict(id=id,semantic_case=r['semantic_case'],union_executable=ex,union_match=match,source_admitted=False))
ck(len(coverage)==113,'coverage_count');ck(sum(x['union_executable'] for x in coverage)==109,'coverage_executable');ck(sum(x['union_match'] for x in coverage)==82,'coverage_match')
h=rows(E/'h5050'/'h5050-phase3.33-case-census.csv');ck(len(h)==44 and all(x['StrictPart2Accepted']=='false' for x in h),'h5050_hold');ck(sum(x['ExecutionStatus']=='EXECUTED_PARTIAL' for x in h)==36,'h5050_execution')
for name in ('h5050-phase3.33-case-census.csv','h5050-phase3.33-branch-comparison.csv','h5050-phase3.33-blocker-matrix.csv'):
 a=rows(E/'h5050'/name);b=rows(P/'h5050'/name);ck(len(a)==len(b),'h5050_regression_size');changed=0
 for x,y in zip(a,b):
  ck(x['Id']==y['Id'],'h5050_regression_key')
  if x!=y:ck(x['Id']=='13','h5050_regression_scope');changed+=1
 reg.append(dict(mode='h5050',file=name,records=len(a),changed=changed,unchanged=len(a)-changed,sha256=hashlib.sha256((E/'h5050'/name).read_bytes()).hexdigest()))
for n,d in [('AUXILIARY',auxiliary),('ANNUAL' ,annual),('MONTHLY',monthly),('SERVICES',service),('TWO_PIPE',pipes),('SOLAR',solar),('GAS',gas),('FIXTURES',fixture),('REGRESSION',reg),('COVERAGE',coverage)]:write(n,d)
summary=dict(checks=sum(checks.values()),check_groups=dict(checks),maximum_arithmetic_delta=err,targeted_annual=len(annual),targeted_months=len(monthly),service_intervals=len(service),service_indicator_matches=sum(x['indicator_matches'] for x in service),service_interval_matches=sum(x['interval_match'] for x in service),two_pipe_months=len(pipes),solar_months=len(solar),gas_service_months=len(gas),regression_records=sum(x['records'] for x in reg),regression_changed=sum(x['changed'] for x in reg),union_executable=109,union_matches=82,reference_matches=24,h5050_partial=36,strict_admission=0,status='HOLD')
(E/'B12F_SUMMARY.json').write_text(json.dumps(summary,indent=2)+'\n');print(json.dumps(summary,indent=2))
