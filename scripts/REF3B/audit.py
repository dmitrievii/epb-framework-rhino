#!/usr/bin/env python3
"""Independent frozen-boundary feasibility test. References never enter solver inputs."""
import argparse, csv, json, math, collections, pathlib
P=pathlib.Path
ap=argparse.ArgumentParser(); ap.add_argument('replay',type=P); ap.add_argument('compiled_csv',type=P); ap.add_argument('out',type=P); ap.add_argument('--parent-replay',type=P); ap.add_argument('--default',type=P); ap.add_argument('--parent-default',type=P); a=ap.parse_args()
a.out.mkdir(parents=True,exist_ok=True)
def read(p):
    with p.open(newline='') as f: return list(csv.DictReader(f))
def write(p,rows):
    with p.open('w',newline='') as f:
        w=csv.DictWriter(f,fieldnames=list(rows[0])); w.writeheader(); w.writerows(rows)
checks=collections.Counter(); maxerr=0.
def check(ok,k):
    assert ok,k; checks[k]+=1
def near(x,y,k):
    global maxerr
    d=abs(x-y);maxerr=max(maxerr,d);check(d<1e-8,k)
key=lambda r:(r['plan'],r['case_id'],int(r['month']))
base={key(r):r for r in read(a.replay/'audit/monthly-comparison.csv')}
reg={r['case_id']:r for r in read(a.replay/'audit/reference-carrier-regions.csv') if r['service']=='HEB_RH_HE' and r['carrier']=='Electricity'}
annual={(r['plan'],r['case_id']):r for r in read(a.replay/'audit/annual-comparison.csv')}
raw=read(a.compiled_csv);check(len(raw)==240 and len({key(r) for r in raw})==240 and set(base)=={key(r) for r in raw},'scope')
monthly=[]; groups=collections.defaultdict(list); tol=.00501
for r in raw:
    m=base[key(r)]; f=lambda k:float(r[k]); actual=float(m['EPB']); ref=float(m['official']); actualaux=float(m['HEB_RH_HE_Electricity']); old=f('old_pump_kWh'); full=f('full_heating_period_pump_kWh'); month=f('full_month_pump_kWh'); p=f('pump_kW'); other=actualaux-old
    check(r['posting']=='false','nonposting');near(old,p*f('runtime_h'),'runtime_energy');near(full,p*24*f('heating_days'),'calendar_energy');near(month,p*f('calendar_h'),'month_energy');near(f('full_heating_period_eq22_kWh')-f('old_eq22_kWh'),.5*(full-old),'recovery_delta');check(other>=-1e-8,'other_aux_nonnegative')
    near(actual,sum(float(m[k]) for k in ('HEB_RH_Electricity','HEB_RH_SolidBiogenic','HEB_TW_Electricity','HEB_TW_SolidBiogenic','HEB_RH_HE_Electricity','HEB_TW_HE_Electricity')),'base_energy_sum')
    # The required replacement pump energy (not a fitted forward operating schedule).
    center=ref-actual+old; lo=center-tol; hi=center+tol
    season_feasible=max(0.,lo)<=min(full,hi); month_feasible=max(0.,lo)<=min(month,hi)
    reason='FEASIBLE' if season_feasible else 'NEGATIVE_REQUIRED' if hi<0 else 'HEATING_PERIOD_CAPACITY_EXCEEDED'
    row=dict(r,baseline_HEB_kWh=actual,reference_HEB_kWh=ref,baseline_RH_aux_kWh=actualaux,other_RH_aux_kWh=other,necessary_pump_low_kWh=lo,necessary_pump_high_kWh=hi,heating_period_feasible=season_feasible,whole_month_feasible=month_feasible,heating_period_reason=reason,continuous_heating_period_HEB_kWh=actual-old+full,implied_RH_aux_low_kWh=other+lo,implied_RH_aux_high_kWh=other+hi)
    monthly.append(row);groups[key(r)[:2]].append(row)
summary_rows=[]
for (plan,case),rows in sorted(groups.items()):
    check(len(rows)==12,'month_count'); ref=reg[case]; lo=float(ref['minimum']); hi=float(ref['maximum']); sumv=lambda k:sum(float(r[k]) for r in rows)
    implied_lo=sumv('implied_RH_aux_low_kWh'); implied_hi=sumv('implied_RH_aux_high_kWh'); total_ref=sumv('reference_HEB_kWh'); whole=sumv('continuous_heating_period_HEB_kWh'); a0=sumv('baseline_HEB_kWh'); aux0=sumv('baseline_RH_aux_kWh'); auxfull=sumv('other_RH_aux_kWh')+sumv('full_heating_period_pump_kWh')
    season=sum(not r['heating_period_feasible'] for r in rows); entire=sum(not r['whole_month_feasible'] for r in rows)
    # Separate annual condition even allowing signed, unconstrained monthly replacement energy.
    ann=max(lo,implied_lo)<=min(hi,implied_hi)
    # Two distinct necessary conditions. Even if both pass, this is no evidence of an actual schedule.
    summary_rows.append(dict(plan=plan,case_id=case,baseline_RH_aux_kWh=aux0,continuous_heating_period_RH_aux_kWh=auxfull,reference_RH_aux_low_kWh=lo,reference_RH_aux_high_kWh=hi,monthly_HEB_implied_RH_aux_low_kWh=implied_lo,monthly_HEB_implied_RH_aux_high_kWh=implied_hi,annual_joint_necessary_condition=ann,heating_period_infeasible_months=season,whole_month_infeasible_months=entire,negative_required_months=sum(r['heating_period_reason']=='NEGATIVE_REQUIRED' for r in rows),heating_period_capacity_exceeded_months=sum(r['heating_period_reason']=='HEATING_PERIOD_CAPACITY_EXCEEDED' for r in rows),baseline_HEB_kWh=a0,continuous_heating_period_HEB_kWh=whole,reference_HEB_kWh=total_ref,baseline_RMSE_kWh=math.sqrt(sum((r['baseline_HEB_kWh']-r['reference_HEB_kWh'])**2 for r in rows)/12),continuous_heating_period_RMSE_kWh=math.sqrt(sum((r['continuous_heating_period_HEB_kWh']-r['reference_HEB_kWh'])**2 for r in rows)/12),baseline_eq22_kWh=sumv('old_eq22_kWh'),continuous_heating_period_eq22_kWh=sumv('full_heating_period_eq22_kWh'),joint_heating_period_feasible=season==0 and ann,joint_whole_month_feasible=entire==0 and ann))
write(a.out/'monthly-feasibility.csv',monthly);write(a.out/'annual-feasibility.csv',summary_rows)
# Preserve every prior numeric field, including generation/dispatch and non-posting receipts, except additive fields.
newkeys={'hydronicDistributionRuntimeBasis','hydronicDistributionRuntimeHours','hydronicDistributionCalendarHours','hydronicDistributionRuntimeExceedsCalendar','dhwHeatingPeriodPumpRecoveryMinimumKilowattHours','dhwHeatingPeriodPumpRecoveryMaximumKilowattHours'}
def strip(x):
    if isinstance(x,dict):return {k:strip(v) for k,v in x.items() if k not in newkeys}
    if isinstance(x,list):return [strip(v) for v in x]
    if isinstance(x,str):
        import re
        return re.sub(r'(?<= in )[^\n]*?/src/IVANCALC\.', 'SOURCE_ROOT/src/IVANCALC.', x)
    return x
replays=[]
if a.parent_replay:
    for p in sorted((a.replay/'runs').glob('*/service-balance-trace.json')):
        relative=p.relative_to(a.replay); q=a.parent_replay/relative; same=strip(json.loads(p.read_text()))==strip(json.loads(q.read_text()));check(same,'parent_service_trace_equivalence');replays.append(dict(surface=str(relative),comparison='JSON minus additive diagnostic fields',equal=same))
    for name in ('annual-comparison.csv','monthly-comparison.csv','service-carrier-comparison.csv','reference-carrier-regions.csv'):
        same=(a.replay/'audit'/name).read_bytes()==(a.parent_replay/'audit'/name).read_bytes();check(same,'parent_numeric_csv_equivalence');replays.append(dict(surface='audit/'+name,comparison='byte equality',equal=same))
if a.default and a.parent_default:
    for name in ('H5056_2_FINAL_RECERTIFICATION_113.csv','H5056_2_MONTHLY_1356.csv'):
        same=strip(read(a.default/name))==strip(read(a.parent_default/name));check(same,'default_census_equivalence');replays.append(dict(surface='default/'+name,comparison='CSV equality, normalized source roots in exception stacks',equal=same))
    for name in ('service-balance-trace.json','gas-equation-trace.json','maximum-reference-trace.json'):
        same=strip(json.loads((a.default/name).read_text()))==strip(json.loads((a.parent_default/name).read_text()));check(same,'default_trace_equivalence');replays.append(dict(surface='default/'+name,comparison='JSON minus additive diagnostic fields',equal=same))
if replays:write(a.out/'baseline-comparison.csv',replays)
result=dict(scenarios=len(groups),monthly_states=len(monthly),checks=sum(checks.values()),check_counts=dict(checks),max_error=maxerr,heating_period_infeasible_months=sum(r['heating_period_infeasible_months'] for r in summary_rows),whole_month_infeasible_months=sum(r['whole_month_infeasible_months'] for r in summary_rows),negative_required_months=sum(r['negative_required_months'] for r in summary_rows),heating_period_capacity_exceeded_months=sum(r['heating_period_capacity_exceeded_months'] for r in summary_rows),monthly_vectors_feasible_heating_period=sum(r['heating_period_infeasible_months']==0 for r in summary_rows),monthly_vectors_feasible_whole_month=sum(r['whole_month_infeasible_months']==0 for r in summary_rows),annual_joint_necessary_condition_pass=sum(r['annual_joint_necessary_condition'] for r in summary_rows),joint_vectors_feasible=sum(r['joint_whole_month_feasible'] for r in summary_rows),legacy_runtime_calendar_exceedance=sum(float(r['runtime_h'])>float(r['calendar_h'])+1e-8 for r in monthly),eq23_exact_months=sum(float(r['eq23_min_kWh'])==float(r['eq23_max_kWh']) for r in monthly),legacy_eq23_exceeds_heating_period_bound_months=sum(float(r['legacy_eq23_kWh'])>float(r['eq23_max_kWh'])+1e-8 for r in monthly),new_normative_admission=0,status='HOLD',assumption='All other service, carrier, thermal, generator and charging-pump states fixed; Eq19 excludes pump recovery feedback. Monthly printed targets use ±0.00501 kWh rounding tolerance.')
(a.out/'summary.json').write_text(json.dumps(result,indent=2)+'\n');print(json.dumps(result,indent=2))
