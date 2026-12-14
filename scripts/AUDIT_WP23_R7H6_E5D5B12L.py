#!/usr/bin/env python3
"""Independent reference DHW arithmetic, NWG real-state cutoff, admission inventory.
No oracle values enter a forward operator. Parent A/W receipts are frozen negative controls.
"""
import csv, json, math, sys, hashlib, collections
from pathlib import Path
E,P,HP=map(Path,sys.argv[1:4])
A='H5056_2_FINAL_RECERTIFICATION_113.csv'; M='H5056_2_MONTHLY_1356.csv'
months='january february march april may june july august september october november december'.split(); days=[31,28,31,30,31,30,31,31,30,31,30,31]
checks=0; maxerr=0.
def require(ok,label):
 global checks
 checks+=1
 if not ok: raise AssertionError(label)
def close(a,b,label,tol=1e-7):
 global maxerr
 maxerr=max(maxerr,abs(a-b));require(math.isfinite(a) and math.isfinite(b) and abs(a-b)<=tol,(label,a,b))
def read(p):
 with p.open(encoding='utf-8-sig',newline='') as f:return list(csv.DictReader(f))
def write(name,data):
 with (E/('B12L_'+name+'.csv')).open('w',newline='') as f:
  w=csv.DictWriter(f,fieldnames=list(data[0]));w.writeheader();w.writerows(data)
def byid(p):return {x['id']:x for x in read(p)}
def monthly(p):return {(x['id'],int(x['month'])):x for x in read(p)}
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
root=Path(__file__).resolve().parents[1]
ora={(int(r['table']),int(r['month'])):float(r['value']) for r in read(root/'validation/AT2025_IMMUTABLE_ORACLE/H5056_2_2025/oracle-cells.csv') if r['semanticCase']=='MAX_REFERENCE' and r['month'] and r['unit']=='kWh/M'}
# Three freshly executed mixed reference vectors and six frozen copies of one common A/W archetype.
mixed=json.load(open(E/'mixed/maximum-reference-trace.json')); aw=json.load(open(HP/'maximum-reference-trace.json'))
require(len(mixed)==3 and len(aw)==6,'reference vectors')
mm=monthly(E/'mixed'/M); am=monthly(HP/M)
thermal=[]; summer=[]; intervalCount=0; dhwGroups=0; identities=[]; ratingRows=[]
for t in mixed+aw:
 id=t['id']; table=t['table']; ismix=t in mixed
 p=t['data']['heatPump'] if ismix else t['data']['parent']['reference']; z=p['heating']['zones'][0]; l=z['dhwLosses']; aux=z['auxiliaryEnergy']['months']; b=z['finalBalance']['serviceBalanceMonths']; cells=z['referenceHeatPumpCrossClassCells']; f0=p['definition']['overrides']['heatPumpThermodynamicQualityFactor']; sink=l['storageMeanTemperatureCelsius']; bf=l['referenceFloorAreaPerSystemSquareMetres']; rating=p['combinedPowerKw']; pr=p['dhwPowerKw']; pump=.001*(44+.076*bf); circ=p['definition']['dhwTopology']['lossInput']['hasCirculation']; htemp=20.; volume=max(250,2.5*bf); standby=.4+.2*volume**.4; source='B12L fresh mixed' if ismix else 'B12J frozen common A/W'; arch='MFH mixed' if table in (23,24) else 'EFH mixed' if table==8 else 'EFH common A/W'
 require(not p['statutoryAdmission'] and not l['sourceClosed'],id);close(f0,.36,id);close(sink,60 if arch=='MFH mixed' else 45,id);close(l['storageVolumePerSystemLitres'],volume,id);close(l['storageDailyStandbyLossPerSystemKilowattHours'],standby,id);close(l['storageConnectionLossPerSystemWattsPerKelvin'],.66,id)
 for i,m in enumerate(months):
  tag=(id,i+1); d=days[i]; bal=b[i]; ax=aux[i]; q=bal['requiredDhw']; useful=bal['usefulDhw']; env=z['heatingDistribution']['months'][i]['monthlyOutdoorTemperatureCelsius']; room=(env+htemp)/2
  storage=(standby/(24*45)+.66/1000)*(sink-room)*24*d
  close(storage,l['storageLosses'][m],tag); pipe=sink if circ else 23+37*(1-math.exp(-bf/1550)); close(pipe,l['meanPipeTemperatureCelsius'][m],tag)
  u=(l['distributionLengthPerSystemMetres']*.24+l['circulationDistributionLengthPerSystemMetres']*.24)*l['distributionEquivalentLengthFactor']*(pipe-room)*24*d/1000
  c=(l['riserLengthPerSystemMetres']*.24+l['circulationRiserLengthPerSystemMetres']*.24)*l['riserEquivalentLengthFactor']*(pipe-htemp)*24*d/1000
  branch=l['branchLengthPerSystemMetres']*l['branchTemperatureChangeLossWattsPerMetre']*24*d/1000
  close(u,l['unconditionedDistributionLosses'][m],tag);close(c,l['conditionedDistributionLosses'][m],tag);close(branch,l['branchTemperatureChangeLosses'][m],tag);close(u+c+branch,l['distributionLosses'][m],tag)
  circe=.001*(27+.011*bf)*24*d if circ else 0;close(circe,ax['dhwDistributionAuxiliaryKilowattHours'],tag);close(.5*circe,ax['dhwDistributionRecoveryCreditKilowattHours'],tag)
  runtime228=2.5*useful/pr; charging=pump*runtime228;close(charging,ax['dhwStorageAuxiliaryKilowattHours'],tag);close(pr,ax['dhwChargingPowerKilowatts'],tag);close(circe+charging,ax['dhwTotalAuxiliaryKilowattHours'],tag)
  close(useful+l['emissionLosses'][m]+u+c+branch+storage-.5*circe,q,tag)
  cs=[v for v in cells if v['month']==i+1]; allh=sum(v['calendarHours'] for v in cs);close(allh,24*d,tag)
  qsum=esum=runsum=source_weight=0.; byhour=collections.defaultdict(lambda:[0.,0.]); low=True
  for v in cs:
   occ=(v['dhwHours']+v['heatingHours'])/v['calendarHours'];close(occ,v['occupancy'],tag);require(0<=occ<=1+1e-10,tag)
   pl=.974 if occ<.5 else .974+.05*(occ-.5);close(pl,v['partLoad'],tag);low &= abs(pl-.974)<1e-12
   k=rating*(1-.00318*(sink-35)+.0233*(v['hourlyClass']-7));qw=k*v['dhwHours'];close(qw,v['dhw'],tag)
   cop=f0*(273.15+sink)/(sink-v['hourlyClass'])*pl
   drive=qw/cop;close(drive,v['dhwDrive'],tag);qsum+=qw;esum+=drive;runsum+=v['dhwHours'];source_weight+=qw*v['hourlyClass'];byhour[v['hourlyClass']][0]+=qw;byhour[v['hourlyClass']][1]+=v['calendarHours'];intervalCount+=1
  for h,(energy,hours) in byhour.items():close(energy,q*hours/allh,(tag,h));dhwGroups+=1
  close(qsum,q,tag);close(esum,z['ledger']['generationFinalEnergyElectricityDhw'][m],tag);close(qsum-esum,z['ledger']['heatPumpEnvironmentalYieldDhw'][m],tag)
  weighted_source=source_weight/q;const_factor=f0*(273.15+sink)*.974
  if low:close(esum,q*(sink-weighted_source)/const_factor,tag)
  thermal.append(dict(id=id,archetype=arch,receipt=source,month=i+1,useful=useful,emission=l['emissionLosses'][m],distribution=u+c+branch,storage=storage,circulation_recovery=.5*circe,required=q,source_mean=weighted_source,source_climate_monthly_mean=env,compressor=esum,compressor_runtime=runsum,eq228_runtime=runtime228,charging_aux=charging,circulation_aux=circe,partload_constant=low))
  if abs(bal['requiredHeating'])<1e-8:
   # Exclude mixed conventional branch heating-active months: do not attribute heating error to DHW.
   cz=t['data']['conventional']['heating']['zones'][0] if ismix else z
   if abs(cz['finalBalance']['serviceBalanceMonths'][i]['requiredHeating'])>1e-8:continue
   close(cz['finalBalance']['heatingComponentKilowattHours'][m],0,tag)
   # Mixed reference keeps conventional combined-runtime heating auxiliaries even without useful space heat.
   # Preserve this term, rather than misidentifying the entire reference HEB as HP DHW electricity.
   h=cz['ledger']['auxiliaryEnergyHeating'][m]; require(low and ax['heatingTotalAuxiliaryKilowattHours']==0,tag)
   target=ora[table,i+1];actual=esum+charging+circe+h;source_row=(mm if ismix else am)[id,i+1];close(target,float(source_row['expected_heb_kwh']),tag);close(actual,float(source_row['actual_heb_kwh']),tag)
   deficit=target-actual; bound=.5*q/const_factor; necessary_source_delta=deficit*const_factor/q
   # Exact source interval is conditional on unchanged thermal requirements/weights/part-load branch.
   lo=deficit-.005; hi=deficit+.005; rounding_feasible=lo<=bound and hi>=-bound
   needed=charging+deficit; numerator=pump*2.5*useful
   require(needed>.005,tag); lo_rating=numerator/(needed+.005); hi_rating=numerator/(needed-.005)
   full_rating_aux=numerator/rating; actual_hp_runtime_aux=pump*runsum
   # Conditional 2025 pipe row instead of historical 0.24: only pipe conductance changes.
   # With no heating and constant fPL, lower demand preserves the same Table44 branch.
   qmodern=q-(u+c)*(1-.20/.24); require(0<qmodern<=q,tag)
   modern_heb=esum*qmodern/q+charging+circe+h
   mean_climate_heb=q*(sink-env)/const_factor+charging+circe+h
   summer.append(dict(id=id,archetype=arch,receipt=source,month=i+1,required_dhw=q,weighted_source=weighted_source,compressor=esum,charging_aux=charging,circulation_aux=circe,frozen_conventional_aux=h,actual_heb=actual,published_heb=target,deficit=deficit,class_rounding_bound=bound,rounding_could_explain=rounding_feasible,necessary_source_decrease_K=necessary_source_delta,necessary_extra_heat_if_cop_fixed=deficit*q/esum,eq228_rating=pr,necessary_rating_min=lo_rating,necessary_rating_max=hi_rating,eq228_combined_rating_aux=full_rating_aux,actual_hp_runtime_aux=actual_hp_runtime_aux,combined_rating_heb=esum+circe+full_rating_aux+h,actual_runtime_heb=esum+circe+actual_hp_runtime_aux+h,heb_without_conventional_aux=actual-h,modern_pipe_q=qmodern,modern_pipe_heb=modern_heb,monthly_mean_source_heb=mean_climate_heb))
for id in sorted({v['id'] for v in summer}):
 x=[v for v in summer if v['id']==id];lo=max(v['necessary_rating_min'] for v in x);hi=min(v['necessary_rating_max'] for v in x)
 ratingRows.append(dict(id=id,archetype=x[0]['archetype'],months=len(x),rounding_explainable=sum(v['rounding_could_explain'] for v in x),necessary_common_rating_lower=lo,necessary_common_rating_upper=hi,common_rating_feasible=lo<=hi,all_deficits_positive=all(v['deficit']>0 for v in x)))
# Independent NWG literal real-state cutoff: source Eq50/70–77, unchanged benchmark and gain inputs.
nwg=[]; nwga=[]
for t in json.load(open(E/'nwg-gates/maximum-reference-trace.json')):
 id=t['id']; table=t['table']; old=t['data']['inherited']; new=t['data']['realGates']; a=old['demand']['zones'][0]; b=new['demand']['zones'][0]; oz=old['heating']['zones'][0]; nz=new['heating']['zones'][0]; area=old['allowableBenchmark']['bgf']
 require(not new['statutoryAdmission'] and not new['scenario']['isComplete'],id);require(old['allowableBenchmark']==new['allowableBenchmark'],id)
 require(a['heatTransferHeating']==b['heatTransferHeating'] and a['heatGainsHeating']==b['heatGainsHeating'] and a['numericalParameterHeating']==b['numericalParameterHeating'],id)
 for i,(m,v) in enumerate(zip(months,new['b12LGainMonths'])):
  tag=(id,m);r=v['realGains']/v['realLoss'];g=v['allowableGains']/v['allowableLoss']; n=v['a']; eta=(n/(n+1) if abs(g-1)<1e-12 else (1-g**n)/(1-g**(n+1))) if g>0 else 1/g if v['realGains']>0 else 1
  branch='Eq75' if r<=0 and v['realGains']>0 else 'Eq76' if r>2 else 'Eq77'; q=v['allowableLoss']-eta*v['allowableGains'] if branch=='Eq77' else 0
  close(r,v['realGamma'],tag);close(g,v['allowableGamma'],tag);close(eta,v['utilization'],tag);require(branch==v['branch'],tag);close(q,v['requiredHeat'],tag);close(q,b['heatingDemand'][m],tag);close(v['allowableLoss'],a['heatTransferHeating'][m],tag);close(v['allowableGains'],a['heatGainsHeating'][m],tag)
  op=oz['heatingPeriod']['months'][i];np=nz['heatingPeriod']['months'][i];oldh=oz['heatingEnergyDemandKilowattHours'][m];newh=nz['heatingEnergyDemandKilowattHours'][m]
  nwg.append(dict(id=id,month=i+1,real_gamma=r,allowable_gamma=g,branch=branch,old_heat=a['heatingDemand'][m],new_heat=q,delta_heat=q-a['heatingDemand'][m],old_heating_days=op['heatingDays'],new_heating_days=np['heatingDays'],old_heb=oldh,new_heb=newh,delta_heb=newh-oldh,reference=ora[table,i+1],new_residual=newh-ora[table,i+1]))
 oldheb=sum(oz['heatingEnergyDemandKilowattHours'].values())/area;newheb=sum(nz['heatingEnergyDemandKilowattHours'].values())/area; rr=byid(E/'nwg-gates'/A)[id];close(newheb,float(rr['actual_annual_specific']),id)
 nwga.append(dict(id=id,old_heb=oldheb,new_heb=newheb,official=float(rr['official_annual_specific']),old_eeb=old['scenario']['finalEnergyKilowattHoursPerSquareMetreYear'],new_eeb=new['scenario']['finalEnergyKilowattHoursPerSquareMetreYear'],extra_heat=sum(x['delta_heat'] for x in nwg if x['id']==id),extra_heb=(newheb-oldheb)*area,changed_months=sum(abs(x['delta_heb'])>1e-7 for x in nwg if x['id']==id)))
# Source gate inventory: the winning calculation route, not the failed installed-equipment route.
coverage=read(P/'B12K_COVERAGE.csv'); cons=byid(E/'consolidated'/A); conv=byid(E/'conventional'/A); default=byid(E/'default'/A)
require(len(coverage)==113,'coverage');gates=[]; groups=collections.Counter(); strict_rounding=0
for c in coverage:
 if c['union_match']!='True':continue
 id=c['id'];r=conv.get(id,cons[id]);ref=c['semantic_case']=='MAX_REFERENCE'; require(r['monthly_pass']=='True' and abs(float(r['annual_delta']))<=.00501,id)
 win='B12E reference-only' if id in conv else 'B12D consolidated'; static=r['source_open_findings'];runtime=r['runtime_open_findings']; require(r['classification']!='ACCEPTED',id)
 if ref: group='Reference equipment inheritance and gain/period state'; remaining='OIB §8 complete reference topology, applicable gain/period and auxiliary boundary; actual static codes are not automatically reference defects'
 elif static=='AUD-H5056-010':group='District heating/shoulder-month period';remaining='H5056 Eq(2)-(6),(59)-(63); pump runtime and historical full-month interpretation; applicable pipe row'
 elif static=='AUD-H5056-008':group='Combined biomass feed allocation';remaining='Eq235/252 single physical screw allocation; full month and historical operator set'
 elif static=='AUD-H5056-006':group='Combined boiler without storage';remaining='Eq114 no-storage temperature and Eq48 analogy; full month and historical operator set'
 elif 'AUD-H5056-034' in static:group='Direct electric / renewable source gates';remaining='Table51 pipe applicability; Eq96 demand class; full month; H5057 fan period; PV/battery source contracts; no full H5050 admission'
 elif id.startswith(('T8-','T23-','T24-')):group='Room heater / decentralized DHW';remaining='Full positive month; Table14/16 pipe presence and 36-unit context where applicable'
 else:group='Conventional district heating without static finding';remaining='Winning guarded period/pipe/auxiliary policies; absence of static findings is not source closure'
 groups[group]+=1; strict_rounding+=float(r['monthly_max_delta_kwh'])<=.00501
 gates.append(dict(id=id,semantic_case=c['semantic_case'],winning_route=win,winning_execution=r['execution_state'],annual_delta=r['annual_delta'],monthly_max_delta=r['monthly_max_delta_kwh'],strict_display_rounding=float(r['monthly_max_delta_kwh'])<=.00501,static_catalog_findings=static,winning_runtime_findings=runtime,default_classification=default[id]['classification'],primary_review_group=group,required_review=remaining,source_admitted=False))
require(len(gates)==82,'winning match count');h50=read(E/'h5050/h5050-phase3.33-case-census.csv');require(len(h50)==44,'H5050 count'); hgate=[dict(id=r['Id'],status=r['ExecutionStatus'],states=r['ScenarioCount'],complete_states=r['CompleteScenarioCount'],strict_accepted=r['StrictPart2Accepted'],blocker=r['BlockerId'],category=r['BlockerCategory'],reference_gate='OIB_REFERENCE_EQUIPMENT_ADMISSION_HOLD' in r['IncompleteScenarioNotes'],source_detail=r['IncompleteScenarioNotes'] or r['ExceptionMessage']) for r in h50];require(not any(x['strict_accepted']=='true' for x in hgate),'strict admission')
# Compare fresh regressions. Only absolute build-root path changes in six T50 exception fields are permitted.
reg=[]
for mode in ('default','consolidated','conventional','h5050'):
 for p in sorted((P/mode).glob('*.csv')):
  q=E/mode/p.name;a=read(p);b=read(q);require(len(a)==len(b),(mode,p.name));diff=0
  for x,y in zip(a,b):
   if x!=y:
    require(mode in ('default','consolidated') and p.name==A and x['id'].startswith('T50-'),(mode,x.get('id')))
    require(all(x[k]==y[k] for k in x if k!='runtime_open_findings'),(mode,x['id'],'unexpected field'))
    # Normalize only known source-path segment; retain line numbers and all other diagnostics.
    import re
    normalize=lambda s:re.sub(r' in [^\n]*?/src/IVANCALC\.Eaw\.Orchestration/', ' in <ROOT>/src/IVANCALC.Eaw.Orchestration/',s)
    require(normalize(x['runtime_open_findings'])==normalize(y['runtime_open_findings']),(mode,x['id'],'non-path regression'));diff+=1
  reg.append(dict(mode=mode,file=p.name,records=len(a),path_only_records=diff,byte_identical=p.read_bytes()==q.read_bytes(),semantic_identical=True,parent_sha256=sha(p),current_sha256=sha(q)))
for k,v in [('DHW_MONTHLY',thermal),('DHW_ONLY',summer),('RATING_FEASIBILITY',ratingRows),('NWG_MONTHLY',nwg),('NWG_ANNUAL',nwga),('SOURCE_GATES',gates),('SOURCE_GROUPS',[dict(group=k,vectors=v) for k,v in sorted(groups.items())]),('H5050_GATES',hgate),('REGRESSION',reg)]:write(k,v)
summary=dict(checks=checks,max_arithmetic_delta=maxerr,dhw_vectors=len(mixed)+len(aw),fresh_mixed_vectors=len(mixed),frozen_aw_vectors=len(aw),dhw_months=len(thermal),dhw_only_rows=len(summer),distinct_archetype_months=len({(x['archetype'],x['month']) for x in summer}),cross_class_cells=intervalCount,hourly_class_margins=dhwGroups,nwg_vectors=len(nwga),nwg_months=len(nwg),matched_source_gate_rows=len(gates),strict_display_rounding_matches=strict_rounding,h5050_result_sets=len(hgate),h5050_reference_gates=sum(x['reference_gate'] for x in hgate),regression_files=len(reg),regression_records=sum(x['records'] for x in reg),path_only_records=sum(x['path_only_records'] for x in reg),byte_identical_files=sum(x['byte_identical'] for x in reg),new_complete_matches=0,union_matches=82,union_executable=109,strict_admission=0,status='HOLD')
(E/'B12L_SUMMARY.json').write_text(json.dumps(summary,indent=2)+'\n');print(json.dumps(summary,indent=2))
