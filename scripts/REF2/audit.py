#!/usr/bin/env python3
"""Independent reference comparisons and nonposting trace verification; no targets enter the solver."""
import csv, json, hashlib, sys, math, calendar, itertools, collections, xml.etree.ElementTree as ET
from pathlib import Path
from decimal import Decimal as D
root,run,v,out=map(Path,sys.argv[1:]);out.mkdir(parents=True,exist_ok=True)
def read(p):return json.loads(p.read_text())
def csvread(p):return list(csv.DictReader(p.open(newline='',encoding='utf-8')))
def write(n,rows):
 with (out/n).open('w',newline='',encoding='utf-8') as f:w=csv.DictWriter(f,fieldnames=list(rows[0]));w.writeheader();w.writerows(rows)
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
checks=collections.Counter();maxerr=0.
def ck(k,test):
 assert test,k;checks[k]+=1
def near(k,a,b):
 global maxerr
 e=abs(a-b);ck(k,e<=1e-7+1e-12*max(abs(a),abs(b)));maxerr=max(maxerr,e)
months=[calendar.month_name[i].lower() for i in range(1,13)]
fields=['PEB_total','PEB_nonrenewable','PEB_renewable','CO2eq'];vfields=['PEB','PEB_n.ern.','PEB_ern.','CO2'];cols=['HEB_RH','HEB_TW','HEB_RH_HE','HEB_TW_HE'];vcols=['HEB_RH','HEB_TW','RH_HE','TW_HE']
fac={x['carrier']:x for x in read(root/'validation/H5050_2_2025/oib-rl6-2025-conversion-factors.json')['rows']}; carriers=['Electricity','SolidBiogenic'];factors={c:[fac[c]['primaryTotal'],fac[c]['primaryNonRenewable'],fac[c]['primaryRenewable'],fac[c]['co2eq_g_per_kWh']/1000] for c in carriers}
o56={x['tableNumber']:x for x in read(root/'validation/AT2025_IMMUTABLE_ORACLE/H5056_2_2025/oracle.json')['resultTables']};o50={str(x['combination']):x for x in read(root/'validation/AT2025_IMMUTABLE_ORACLE/H5050_2_2025/oracle.json')['resultSets']};comb={46:'32',48:'33',50:'34'};area=192.
xml=next((v/'01_ArchiPHYSIK/2025').glob('APH*.xml'));aph={c.get('id'):c for c in ET.parse(xml).getroot().findall('collection')};stem={46:'EFH_WPm',48:'EFH_WPb',50:'EFH_STh'};official={};vmonthly={};source=[];regions={};refrows=[]
# Convex rounding-feasible region by enumeration of all pairwise intersections of halfplanes.
# For a single carrier intersect scalar intervals; for two carriers preserve correlations, not just marginal intervals.
def region(target,cs):
 if len(cs)==1:
  low=max([0]+[(t-.005)*area/f for t,f in zip(target,factors[cs[0]])]);high=min((t+.005)*area/f for t,f in zip(target,factors[cs[0]]));ck('nonempty_reference_interval',low<=high);return [(low,),(high,)]
 inequalities=[(-1.,0.,0.),(0.,-1.,0.)]
 for j,t in enumerate(target):
  a,b=[factors[c][j] for c in cs];inequalities.extend([(a,b,(t+.005)*area),(-a,-b,-(t-.005)*area)])
 pts=[]
 for (a,b,c),(d,e,f) in itertools.combinations(inequalities,2):
  det=a*e-b*d
  if abs(det)<1e-13:continue
  x,y=(c*e-b*f)/det,(a*f-c*d)/det
  if all(u*x+w*y<=z+1e-8 for u,w,z in inequalities):pts.append((x,y))
 ck('nonempty_mixed_reference_polygon',bool(pts));return pts
for table in (46,48,50):
 for fall,cl in [(1,'reference'),(3,'site')]:
  scenario='REAL_REFERENCE' if fall==1 else 'REAL_SITE';id=f'T{table}-F{fall}-{scenario}';o=next(x for x in o56[table]['vectors'] if x['fall']==fall);official[id]=o
  x=aph['ON_H_5056_2_2025_'+stem[table]].find(f"context[@name='Fall {fall}']");m=[float(a.text) for a in x.findall('monthly/m')];ck('vendor_month_count',len(m)==12);vmonthly[id]=m
  for i,(a,b) in enumerate(zip(o['monthlyHEBKWh'],m),1):source.append(dict(case_id=id,quantity='HEB',period=i,official=a,aph=b,exact=a==b))
  a=o['annualSpecificHEBKWhM2a'];b=float(x.find('annual').get('val'));source.append(dict(case_id=id,quantity='HEB_specific',period='annual',official=a,aph=b,exact=a==b))
  ref=o50[comb[table]]['tables'][cl]['rows'];ac=aph[f'ON_H_5050_2_2025_EFH_komb{int(comb[table])-24:02}'];suffix='RK' if fall==1 else 'SK'
  for col,vc in zip(cols,vcols):
   cs=['Electricity'] if col.endswith('_HE') or table==46 else carriers if table==48 else ['SolidBiogenic'];target=[ref[f][col] for f in fields];pts=region(target,cs);regions[id,col]=(cs,target,pts)
   for field,vfield,expect in zip(fields,vfields,target):
    value=float(ac.find(f"context[@name='{vfield}_{suffix}']/*[@name='{vc}']").get('val'));ck('vendor_H5050_exact',value==expect);source.append(dict(case_id=id,quantity=field+'_'+col,period='annual',official=expect,aph=value,exact=True))
   for j,c in enumerate(cs):refrows.append(dict(case_id=id,service=col,carrier=c,minimum=min(p[j] for p in pts),maximum=max(p[j] for p in pts),joint_vertices=len(pts)))
# Verify source trace with explicit keys and raw compiled receipt values, including posting policy.
trace=csvread(run/'canonical-service-trace.csv');idx={};groups=collections.defaultdict(list)
for r in trace:
 key=(r['plan'],r['case_id'],int(r['month']),r['service'],r['quantity'],r['carrier']);ck('unique_trace_key',key not in idx);idx[key]=float(r['value']);ck('nonposting',r['posting']=='false' and r['edition']=='2025' and r['owner']=='aggregate_not_declared');groups[key[:3]].append(r)
annual=[];monthly=[];service=[];auxbounds=[];climaterows=[];climate_totals={};common={};transfer=[];solartransfer=[];sharedaux=[];plans=read(run/'scenario-plans.json')
for p in plans:
 plan=p['Plan']['Id'];table=p['Table'];path=run/plan/'service-balance-trace.json';raw=read(path);ck('scope',len(raw)==2 and not p['StatutoryAdmission']);annualcsv=next((run/plan).glob('B11A_T46_TARGETED_2.csv')) if table==46 else run/plan/'H5056_2_FINAL_RECERTIFICATION_113.csv';ac={x['id']:x for x in csvread(annualcsv)}
 monthlycsv=run/plan/('B11A_T46_TARGETED_MONTHLY_24.csv' if table==46 else 'H5056_2_MONTHLY_1356.csv');mc={(x['id'],int(x['month'])):x for x in csvread(monthlycsv)};digest=sha(path)
 for t in raw:
  id=t['id'];d=t['data'];ck('area',d['area']==area);ck('source_hold',ac[id]['classification']!='SOURCE_EXACT_PASS');z=d.get('zone');l=z['ledger'] if z else None;tot=collections.defaultdict(float);mm=[];bound=collections.Counter();boilerheat=0;hpheat=0;solar_h=solar_w=0
  for j,m in enumerate(months):
   n=j+1;g=groups[plan,id,n];ck('trace_hash',all(x['source_sha256']==digest for x in g));q=lambda s,k,c:idx.get((plan,id,n,s,k,c),0.);vals={('HEB_RH','Electricity'):q('RH','carrier_input','Electricity'),('HEB_RH','SolidBiogenic'):q('RH','carrier_input','SolidBiogenic'),('HEB_TW','Electricity'):q('DHW','carrier_input','Electricity'),('HEB_TW','SolidBiogenic'):q('DHW','carrier_input','SolidBiogenic'),('HEB_RH_HE','Electricity'):q('RH','auxiliary_electricity','Electricity'),('HEB_TW_HE','Electricity'):q('DHW','auxiliary_electricity','Electricity')};heb=sum(vals.values());near('trace_final_energy',heb,q('Combined','final_energy','Aggregate'));near('compiled_monthly_csv',heb,float(mc[id,n]['actual_heb_kwh']));b=d['months'][j]['balance'] if not z else z['finalBalance']['serviceBalanceMonths'][j]
   near('required_heating_trace',q('RH','required_heat','Thermal'),b['requiredHeating']);near('required_dhw_trace',q('DHW','required_heat','Thermal'),b['requiredDhw']);near('recoverable_dhw_trace',q('DHW','recoverable_heat','Thermal'),b['finalDhwRecovery']);near('pre_final_recovery',b['preBalanceDhwRecovery'],b['finalDhwRecovery']);base=(b['signedHeatTransfer'],b['baseGains'],b['numericalParameter'],b['usefulDhw']);k=(t['semanticCase'],n)
   if k in common:
    for a,c in zip(base,common[k]):near('cross_technology_building_inputs',a,c)
   else:common[k]=base
   if table==46:
    x=d['months'][j];a=x['auxiliary'];bf=.8*area;days=calendar.monthrange(2025,n)[1];h=days*24;vol=max(150,1.5*bf);store=((.29+.019*vol**.8)/(24*45)+.54/1000)*45*h;pipe=(23+37*(1-math.exp(-bf/1550))-20)*.17*((7+.013*bf)*1.5+.05*bf*1.25)*h/1000 if plan=='gw-baseline' else 0;emit=.083*bf*h/1000;branch=.2*bf*h/1000
    near('gw_storage_eq35',x['dhwStorage'],store);near('gw_distribution_eq32_34',x['dhwDistribution'],pipe+branch);near('gw_direct_electric_eq54',vals['HEB_TW','Electricity'],1.005*(b['usefulDhw']+emit+pipe+branch+store));near('gw_HP_first_law',vals['HEB_RH','Electricity']+x['environmentHeating'],b['requiredHeating']);pSource=.18*12/(.4*308.15/25);pHydro=(45+.110*bf)/1000;near('gw_source_pump_eq256',a['heatPumpAuxiliaryKilowattHours'],pSource*a['heatPumpActualRuntimeHours']);near('gw_hydronic_eq243',a['heatingHydronicDistributionAuxiliaryKilowattHours'],pHydro*a['heatingRuntimeHours']);near('gw_aux_sum',vals['HEB_RH_HE','Electricity'],a['heatPumpAuxiliaryKilowattHours']+a['heatingHydronicDistributionAuxiliaryKilowattHours']);bound['source']+=a['heatPumpAuxiliaryKilowattHours'];bound['hydro']+=a['heatingHydronicDistributionAuxiliaryKilowattHours'];bound['heating_hours']+=b['heatingDays']*24;bound['hydro_max']+=pHydro*b['heatingDays']*24;bound['hydro_fraction_calendar']+=pHydro*b['heatingFraction']*days*24
   else:
    for col,sk in [('HEB_RH','Heating'),('HEB_TW','Dhw')]:
     for c,key in [('Electricity','generationFinalEnergyElectricity'),('SolidBiogenic','generationFinalEnergySolidBiogenic')]:near('native_carrier_ledger',vals[col,c],l[key+sk][m]);
    for col,sk in [('HEB_RH_HE','Heating'),('HEB_TW_HE','Dhw')]:near('native_service_aux',vals[col,'Electricity'],l['auxiliaryEnergy'+sk][m])
    if table==48:
     cells=[c for c in z['bivalentJointCells'] if c['month']==n];near('joint_HP_heating_electricity',sum(c['heatingElectricity'] for c in cells),vals['HEB_RH','Electricity']);near('joint_HP_DHW_electricity',sum(c['dhwElectricity'] for c in cells),vals['HEB_TW','Electricity']);ck('joint_cell_calendar',all(c['heatingRuntime']+c['dhwRuntime']<=c['calendarHours']+1e-8 for c in cells));hpheat+=sum(c['heatingHeat'] for c in cells);boilerheat+=b['requiredHeating']-sum(c['heatingHeat'] for c in cells)
    else:
     solar_h+=l['solarThermalYieldHeating'][m];solar_w+=l['solarThermalYieldDhw'][m]
   for key,val in vals.items():tot[key]+=val
   ref=official[id]['monthlyHEBKWh'][j];ap=vmonthly[id][j];monthly.append(dict(plan=plan,case_id=id,month=n,EPB=heb,official=ref,APH=ap,delta=heb-ref,**{a+'_'+c:v for (a,c),v in vals.items()}));mm.append(heb-ref)
  total=sum(tot.values());near('annual_Heb',total/area,float(ac[id]['actual_annual_specific']));matches=0
  for col in cols:
   cs,target,pts=regions[id,col];values=[tot[col,c] for c in cs];pred=[sum(factors[c][j]*x for c,x in zip(cs,values))/area for j in range(4)];passed=all(abs(x-y)<=.005+1e-10 for x,y in zip(pred,target));matches+=passed
   for j,c in enumerate(cs):
    low=min(pt[j] for pt in pts);high=max(pt[j] for pt in pts);x=values[j];service.append(dict(plan=plan,case_id=id,service=col,carrier=c,EPB=x,reference_min=low,reference_max=high,marginal_pass=low-1e-8<=x<=high+1e-8,joint_service_pass=passed,delta_to_interval=x-low if x<low else x-high if x>high else 0))
   climate_totals[plan,id,col]=(cs,values,pts)
  annual.append(dict(plan=plan,case_id=id,HEB=total/area,official=official[id]['annualSpecificHEBKWhM2a'],APH=float(aph['ON_H_5056_2_2025_'+stem[table]].find(f"context[@name='Fall {1 if id.endswith('REFERENCE') else 3}']/annual").get('val')),monthly_exact=sum(abs(e)<=.005 for e in mm),monthly_rmse=math.sqrt(sum(e*e for e in mm)/12),service_groups_pass=matches,**{a+'_'+c:v for (a,c),v in tot.items()},hp_heating_heat=hpheat,boiler_heating_heat=boilerheat,solar_heating=solar_h,solar_dhw=solar_w))
  if table==46:
   cs,target,pts=regions[id,'HEB_RH_HE'];low=min(p[0] for p in pts);high=max(p[0] for p in pts);power=(45+.110*.8*area)/1000;auxbounds.append(dict(plan=plan,case_id=id,**bound,reference_low=low,reference_high=high,additional_aux_min=max(0,low-bound['source']-bound['hydro']),conditional_required_hydronic_hours_low=max(0,(low-bound['source'])/power),conditional_required_hydronic_hours_high=max(0,(high-bound['source'])/power),continuous_heating_days_total=bound['source']+bound['hydro_max'],fraction_calendar_total=bound['source']+bound['hydro_fraction_calendar'],full_calendar_can_supply=bound['source']+bound['hydro_max']>=low))
  # Cross-technology feasibility: hold other heating auxiliaries and all thermal states fixed.
  bs=[x['balance'] for x in d['months']] if not z else z['finalBalance']['serviceBalanceMonths']; aa=[x['auxiliary'] for x in d['months']] if not z else z['auxiliaryEnergy']['months']; hyd=sum(x['heatingHydronicDistributionAuxiliaryKilowattHours'] for x in aa); hydmax=sum(x['heatingPumpPowerKilowatts']*b['heatingDays']*24 for x,b in zip(aa,bs)); actual=tot['HEB_RH_HE','Electricity']; other=actual-hyd; lower=min(x[0] for x in regions[id,'HEB_RH_HE'][2]);upper=max(x[0] for x in regions[id,'HEB_RH_HE'][2]); ck('positive_hydronic_capacity',hydmax>0);near('shared_Table56_pump_rating',aa[0]['heatingPumpPowerKilowatts'],(45+.110*.8*area)/1000);sharedaux.append(dict(plan=plan,case_id=id,heating_days=sum(b['heatingDays'] for b in bs),actual_heating_aux=actual,existing_hydronic=hyd,other_heating_aux=other,reference_low=lower,reference_high=upper,continuous_heating_days_total=other+hydmax,required_hydronic_duty_low=(lower-other)/hydmax,required_hydronic_duty_high=(upper-other)/hydmax,runtime_only_feasible_at_fixed_thermal_state=other<=upper and other+hydmax>=lower))
  if table==50:
   for c,cs1,cs2 in [('SolidBiogenic','HEB_RH','HEB_TW'),('Electricity','HEB_RH_HE','HEB_TW_HE')]:
    h=regions[id,cs1][2];w=regions[id,cs2][2];low=min(p[0] for p in h)+min(p[0] for p in w);high=max(p[0] for p in h)+max(p[0] for p in w);actual=tot[cs1,c]+tot[cs2,c];solartransfer.append(dict(plan=plan,case_id=id,carrier=c,calculated_total=actual,reference_min=low,reference_max=high,pure_reallocation_possible=low<=actual<=high))
  if table==48:
   # Preserve joint constraints and test pure reallocation of each carrier between services. Marginal total bounds are exact for independent service polygons.
   for j,c in enumerate(carriers):
    h=regions[id,'HEB_RH'][2];w=regions[id,'HEB_TW'][2];low=min(p[j] for p in h)+min(p[j] for p in w);high=max(p[j] for p in h)+max(p[j] for p in w);total_c=tot['HEB_RH',c]+tot['HEB_TW',c];transfer.append(dict(plan=plan,case_id=id,carrier=c,calculated_total=total_c,reference_min=low,reference_max=high,pure_reallocation_possible_marginal=low<=total_c<=high))
for p in plans:
 plan=p['Plan']['Id'];t=p['Table'];rk=f'T{t}-F1-REAL_REFERENCE';sk=f'T{t}-F3-REAL_SITE'
 for col in cols:
  cs,a,pts=climate_totals[plan,rk,col];_,b,pt2=climate_totals[plan,sk,col]
  for j,c in enumerate(cs):
   low=min(x[j] for x in pt2)-max(x[j] for x in pts);high=max(x[j] for x in pt2)-min(x[j] for x in pts);climaterows.append(dict(plan=plan,service=col,carrier=c,EPB_SK_minus_RK=b[j]-a[j],reference_min=low,reference_max=high,pass_=low<=b[j]-a[j]<=high))
for n,r in [('source-crosscheck.csv',source),('reference-carrier-regions.csv',refrows),('annual-comparison.csv',annual),('monthly-comparison.csv',monthly),('service-carrier-comparison.csv',service),('groundwater-auxiliary-feasibility.csv',auxbounds),('climate-differential.csv',climaterows),('bivalent-reallocation-feasibility.csv',transfer),('solar-reallocation-feasibility.csv',solartransfer),('shared-hydronic-runtime-feasibility.csv',sharedaux)]:write(n,r)
summary=dict(plans=len(plans),monthly_states=len(monthly),trace_records=len(trace),checks=sum(checks.values()),check_counts=dict(checks),max_arithmetic_error=maxerr,source_comparison_cells=len(source),source_exact=sum(x['exact'] for x in source),service_groups=len(annual)*4,service_groups_pass=sum(x['service_groups_pass'] for x in annual),marginal_carrier_checks=len(service),marginal_pass=sum(x['marginal_pass'] for x in service),monthly_matches=sum(x['monthly_exact'] for x in annual),complete_vectors=sum(x['monthly_exact']==12 and abs(x['HEB']-x['official'])<=.005 and x['service_groups_pass']==4 for x in annual),aph_xml_sha256=sha(xml),common_heating_aux_deficit=sum(x['actual_heating_aux']<x['reference_low'] for x in sharedaux),common_hydronic_calendar_feasible=sum(x['runtime_only_feasible_at_fixed_thermal_state'] for x in sharedaux),status='HOLD');(out/'summary.json').write_text(json.dumps(summary,indent=2)+'\n');print(json.dumps(summary,indent=2))
