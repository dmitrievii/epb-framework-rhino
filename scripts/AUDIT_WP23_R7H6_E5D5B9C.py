#!/usr/bin/env python3
"""Post-execution B9C independent receipt and rounding-interval audit.
No published HEB is supplied to the compiled operator. Inverse intervals are post-processing only.
"""
import csv,json,sys,math,pathlib
root=pathlib.Path(sys.argv[1]); parent=pathlib.Path(sys.argv[2]); repo=pathlib.Path(__file__).resolve().parent.parent
selected='b9a-stop-01-ledger'; alternative='b9a-stop-01-nwg-fixed-light-month'
annual='H5056_2_FINAL_RECERTIFICATION_113.csv'; monthly='H5056_2_MONTHLY_1356.csv'; targetmonthly='H5056_2_NWG_TARGETED_MONTHLY_24.csv'
months='january february march april may june july august september october november december'.split(); days=[31,28,31,30,31,30,31,31,30,31,30,31]
checks=[]; variants=[]; summer=[]; summer_summary=[]; thermal=[]; eeb=[]; hh=[]; full_summary={}
def check(mode,id,kind,delta,tol=1e-7):
 checks.append(dict(mode=mode,id=id,check=kind,delta=delta,tolerance=tol,passed=math.isfinite(delta) and abs(delta)<=tol))
def rows(d,f):return list(csv.DictReader(open(d/f)))
def traces(d):return json.load(open(d/'maximum-reference-trace.json'))
def write(name,items):
 if items:
  with open(root/name,'w') as f:w=csv.DictWriter(f,fieldnames=items[0]);w.writeheader();w.writerows(items)
def useful(q,g,a):
 if q<=0:return 0
 if g<=0:return q
 r=g/q
 if r>2:return 0
 z=math.log(r); eta=a/(a+1) if abs(z)<1e-12 else math.expm1(a*z)/math.expm1((a+1)*z)
 return max(0,q-eta*g)
def at_lt(a,lt):return [useful(t*lt/a['initialLt']+v,g,1+a['capacityWhPerK']/(lt+a['lv'])/15) for t,v,g in zip(a['transmissionLossAtInitialLt'],a['ventilationLoss'],a['baseGainsWithoutDhw'])]
def passv(r):return bool(r['annual_delta']) and abs(float(r['annual_delta']))<=.0050001 and bool(r['monthly_max_delta_kwh']) and float(r['monthly_max_delta_kwh'])<=.0050001
pa={r['id']:r for r in rows(parent,annual)}; pm={(r['id'],r['month']):r for r in rows(parent,monthly)}
profiles={x['id']:x for x in json.load(open(repo/'normative-data/AT-OIB6-2025/usage_profiles_b8110_5_2025.json'))['profiles']}
comb={5:1,6:2,7:3,9:5,10:6,11:7,21:9,22:10,26:14,27:15,28:16,29:17,31:19,33:21,34:22,35:23,37:25,39:27,40:28,41:29,43:30,44:31}
oracle={str(x['combination']):{v['quantity']:v['value'] for v in x['tables']['certificate']['metrics']} for x in json.load(open(repo/'validation/AT2025_IMMUTABLE_ORACLE/H5050_2_2025/oracle.json'))['resultSets'] if 'certificate' in x['tables']}
for mode in [selected,alternative]:
 d=root/mode; aa=rows(d,annual); mm=rows(d,monthly); assert len(aa)==113 and len(mm)==1356
 changed=[]; changed_month=[]
 for r in aa:
  k=r['id']; changed_flag=r['actual_annual_specific']!=pa[k]['actual_annual_specific']
  if changed_flag:changed.append(k)
  if mode==selected or k not in ('T43-F2-MAX_REFERENCE','T44-F2-MAX_REFERENCE'):check(mode,k,'parent annual HEB receipt',float(changed_flag),0)
 for r in mm:
  k=(r['id'],r['month']); changed_flag=r['actual_heb_kwh']!=pm[k]['actual_heb_kwh']
  if changed_flag:changed_month.append(':'.join(k))
  if mode==selected or k[0] not in ('T43-F2-MAX_REFERENCE','T44-F2-MAX_REFERENCE'):check(mode,':'.join(k),'parent monthly HEB receipt',float(changed_flag),0)
 full_summary[mode]=dict(numeric_pass=sum(map(passv,aa)),executed=sum(bool(r['actual_annual_specific']) for r in aa),changed_annual=changed,changed_monthly=len(changed_month),statutory_admission='HOLD')
 assert full_summary[mode]['numeric_pass']==64
 for t in traces(d):
  if 'b9' not in t['data']:continue
  id=t['id']; table=t['table']; b=t['data']['b9']; s=b['scenario']; a=b['allowableBenchmark']; z=b['heating']['zones'][0]; f=z['finalBalance']; l=b['carrierLedger']; profile=profiles[b['preBalance']['zones'][0]['usageProfileId']['value']]; area=s['grossFloorAreaSquareMetres']; nwg=table in (43,44)
  for i,mon in enumerate(months):
   heb=s['heatingEnergyDemand'][mon]; imports=sum(x['energyKilowattHours'][mon] for x in l['flows'] if not x['isExport']); heatimports=sum(x['energyKilowattHours'][mon] for x in l['flows'] if not x['isExport'] and x['use'] in (0,1,2,4,19))
   check(mode,id,'H5050 imports '+mon,s['finalEnergyDemand'][mon]-imports)
   check(mode,id,'H5056 HEB carrier allocation '+mon,heatimports-heb)
   check(mode,id,'H5056 HEB service split '+mon,f['heatingComponentKilowattHours'][mon]+f['dhwComponentKilowattHours'][mon]+z['ledger']['auxiliaryEnergyHeating'][mon]+z['ledger']['auxiliaryEnergyDhw'][mon]-heb)
   check(mode,id,'H5056 demand '+mon,b['demand']['heatingDemand'][mon]-z['usefulSpaceHeatingDemandKilowattHours'][mon])
   density=(profile['internalGainsHeatingWattsPerSquareMetre']+profile['internalGainsCoolingWattsPerSquareMetre'])/2 if nwg else profile['internalGainsHeatingWattsPerSquareMetre']
   expected=density*profile['equipmentGainFraction']*area*days[i]*24/1000
   check(mode,id,'reference HHSB or BSB '+mon,s['householdOrOperationalElectricity'][mon]-expected*(a['heightFactor'] if nwg else 1))
   for ps in t['data']['parentElectricity']:
    # For residential fixtures all six materialized scenario fields and posting rows must agree.
    if not nwg:
     check(mode,id,f"parent HHSB scenario {ps['scenario']} {mon}",ps['householdOrOperationalElectricity'][mon]-expected)
     check(mode,id,f"parent HHSB single owner {ps['scenario']} {mon}",len(ps['baseElectricityFlows'])-1,0)
     if len(ps['baseElectricityFlows'])==1:check(mode,id,f"parent HHSB ledger {ps['scenario']} {mon}",ps['baseElectricityFlows'][0]['energyKilowattHours'][mon]-expected)
   if nwg:check(mode,id,'reference lighting '+mon,s['lightingEnergyDemand'][mon]-.5*25.76*area*a['heightFactor']*profile['monthlyUsageDays'][i]/sum(profile['monthlyUsageDays']))
  check(mode,id,'statutory HOLD',float(b['statutoryAdmission'] or s['isComplete']),0)
  ee=oracle[str(comb[table])]['EEBRK,zul']; ac=s['finalEnergyKilowattHoursPerSquareMetreYear']; hspec=z['annualHeatingEnergyDemandKilowattHours']/area; eeb.append(dict(mode=mode,id=id,computed_eeb=ac,published_eeb=ee,residual=ac-ee,pass_=abs(ac-ee)<=.0050001))
  if not nwg:
   check(mode,id,'published EEB rounding',ac-ee,.0050001)
   hh.append(dict(mode=mode,id=id,profile=profile['id'],annual_hhsb_specific=sum(s['householdOrOperationalElectricity'].values())/area,parent_scenarios=len(t['data']['parentElectricity'])))
  if nwg and mode==selected:
   # Compare the initial (real LT) reference-demand state with a distinct B8110-6-2 Fall 2 oracle, NOT the H5056 target.
   fixture=json.load(open(repo/'validation/B8110_6_2_2025'/f'B8110_6_2_NWG_V{1 if table==43 else 2}.json'))
   expected=next(x for x in fixture['expected']['heatingCases'] if x['caseNumber']==2)
   independent=at_lt(a,a['initialLt'])
   for i,(q,ref) in enumerate(zip(independent,expected['monthlyHeatingDemandKWh']),1):
    thermal.append(dict(id=id,month=i,computed=q,published=ref,delta=q-ref,pass_=abs(q-ref)<=.0050001));check(mode,id,f'B8110 Fall2 independent month {i}',q-ref,.0050001)
   check(mode,id,'B8110 Fall2 annual',sum(independent)/area-expected['annualSpecificHeatingDemandKWhPerM2A'],.0050001)
   check(mode,id,'Eq9 reference LV',a['lv']-.34*.38*area*2.6*.8)
   # The two varying runtime electricity terms are proportional to 1/P if their heat/pump numerators stay fixed.
   # Infer a conditional denominator interval only. No fitted P is sent to C#.
   P=b['combinedPowerKw']; bounds=[]
   for i in range(4,9):
    mon=months[i]; ax=z['auxiliaryEnergy']['months'][i]; expected_heb=float(next(r['expected_heb_kwh'] for r in mm if r['id']==id and int(r['month'])==i+1)); y=s['heatingEnergyDemand'][mon]
    check(mode,id,'summer zero heating demand '+mon,b['demand']['heatingDemand'][mon]); check(mode,id,'summer zero required heating '+mon,z['heatingGeneration']['months'][i]['requiredHeatingKilowattHours'])
    dynamic=ax['dhwStorageAuxiliaryKilowattHours']+ax['heatingHydronicDistributionAuxiliaryKilowattHours']; fixed=y-dynamic
    lo=P*dynamic/(expected_heb+.005-fixed); hi=P*dynamic/(expected_heb-.005-fixed)
    bounds.append((lo,hi));summer.append(dict(id=id,month=i+1,calculated=y,published=expected_heb,delta=y-expected_heb,nominal_kw=P,runtime_aux_kwh=dynamic,fixed_kwh=fixed,conditional_min_kw=lo,conditional_max_kw=hi))
   lo=max(x[0] for x in bounds);hi=min(x[1] for x in bounds);assert lo<=hi
   summer_summary.append(dict(id=id,baseline_combined_kw=P,conditional_min_kw=lo,conditional_max_kw=hi,conditional_shift_min_kw=lo-P,conditional_shift_max_kw=hi-P))
for d in sorted((root/'targeted').iterdir()):
 if not d.is_dir() or not (d/targetmonthly).exists():continue
 rr=rows(d,targetmonthly);assert len(rr)==24; valid=[r for r in rr if r['actual_heb_kwh']]
 v=dict(mode=d.name,executed=len(valid),monthly_pass=sum(abs(float(x['delta_kwh']))<=.0050001 for x in valid),mae=None,rmse=None,max_abs=None)
 if valid:
  ds=[float(x['delta_kwh']) for x in valid];v.update(mae=sum(map(abs,ds))/len(ds),rmse=math.sqrt(sum(x*x for x in ds)/len(ds)),max_abs=max(map(abs,ds)))
 variants.append(v)
 for t in traces(d):
  if 'b9' not in t['data']:continue
  b=t['data']['b9'];a=b['allowableBenchmark'];z=b['demand']['zones'][0];mode=d.name;id=t['id'];lt=a['initialLt'];target=a['targetHwb'];it=a['iteration']
  for n in range(1,501):
   q=sum(at_lt(a,lt))/a['bgf']
   if abs(q-target)<=.01 or abs(q-target)/target<=1e-11:break
   lt*=1+(target/q-1)*lt/(lt+a['lv'])
  check(mode,id,'independent Eq10 iterate',lt-it['transmissionConductanceWattsPerKelvin'],1e-6);check(mode,id,'independent Eq10 count',n-it['iterations'],0)
  check(mode,id,'reference LV Eq9',b['referenceLv']-.34*.38*a['bgf']*2.6*.8)
  for mon in months:
   demand=useful(z['heatTransferHeating'][mon],z['heatGainsHeating'][mon],z['numericalParameterHeating'][mon]);check(mode,id,'independent final useful heating '+mon,demand-z['heatingDemand'][mon])
  check(mode,id,'guarded reference',float(b['statutoryAdmission'] or b['scenario']['isComplete']),0)
write('independent_checks.csv',checks);write('targeted_mode_comparison.csv',variants);write('nwg_fall2_independent.csv',thermal);write('summer_power_intervals.csv',summer);write('published_eeb_comparison.csv',eeb);write('household_profile_comparison.csv',hh)
lo=max(x['conditional_shift_min_kw'] for x in summer_summary);hi=min(x['conditional_shift_max_kw'] for x in summer_summary);assert lo<=hi
summary=dict(stage='B9C',selected_mode=selected,alternative=alternative,statutory_admission='HOLD',strict_source_exact=0,full_census=full_summary,targeted_modes=variants,independent_checks=len(checks),independent_pass=sum(x['passed'] for x in checks),nwg_fall2_pass=sum(x['pass_'] for x in thermal),nwg_fall2_total=len(thermal),summer_conditional_rating=summer_summary,summer_common_conditional_shift_kw=[lo,hi],published_eeb_pass={m:sum(x['pass_'] for x in eeb if x['mode']==m) for m in (selected,alternative)},notes='All new NWG modes remain validation-only. Inverse summer denominator intervals use fixed heat/auxiliary inputs, not production parameters. HHSB corrected at scenario materialization for physical residential projects; direct legacy fallback remains. No full independent building/H5056 simulation, native Rhino, or full PV/regulatory requalification.')
(root/'summary.json').write_text(json.dumps(summary,indent=2)); assert all(x['passed'] for x in checks),[x for x in checks if not x['passed']][:10];print(json.dumps(summary,indent=2))
