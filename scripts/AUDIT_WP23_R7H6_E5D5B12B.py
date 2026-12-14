#!/usr/bin/env python3
"""Independent, read-only B12B receipt audit. References are never solver inputs."""
import argparse, csv, json, math, collections
from pathlib import Path
p=argparse.ArgumentParser(description=__doc__);p.add_argument('evidence',type=Path);p.add_argument('parent_evidence',type=Path);p.add_argument('--root',type=Path,default=Path(__file__).resolve().parents[1]);a=p.parse_args(); E=a.evidence; P=a.parent_evidence; root=a.root
A='H5056_2_FINAL_RECERTIFICATION_113.csv'; M='H5056_2_MONTHLY_1356.csv'; T='service-balance-trace.json'
checks=collections.Counter()
def check(x,k):
    if not x: raise AssertionError(k)
    checks[k]+=1
def close(x,y,k):check(math.isclose(x,y,rel_tol=1e-12,abs_tol=1e-8),k)
def read(p):return json.loads(p.read_text(encoding='utf-8-sig'))
def rows(p):
    with p.open(encoding='utf-8-sig',newline='') as f:return list(csv.DictReader(f))
def write(name,r):
    with (E/name).open('w',newline='',encoding='utf-8') as f:w=csv.DictWriter(f,fieldnames=list(r[0]));w.writeheader();w.writerows(r)
def traces(mode,base=E):return {x['id']:x['data'] for x in read(base/mode/T)}
# Compare every effective physical fixture field (top-level identifiers and metadata excluded).
fix=[]
for d in sorted((root/'validation/B8110_6_2_2025/execution/projects').iterdir()):
    if not (d/'heating-3.json').exists():continue
    x=read(d/'heating-3.json');y=read(d/'heating-4.json');diff=[k for k in sorted(x.keys()|y.keys()) if x.get(k)!=y.get(k)]
    check(set(diff)<= {'projectId','metadata'},'fixture_physical_parity');fix.append(dict(fixture=d.name,different_fields=';'.join(diff),physical_parity=True))
check(len(fix)==8,'fixture_pair_count');write('B12B_FIXTURE_PARITY.csv',fix)
# Numerical baseline comparisons; blocked rows retained, diagnostic matches not called production passes.
reg=[];summary={}
for mode in ('default','selected'):
    old={x['id']:x for x in rows(P/mode/A)};new={x['id']:x for x in rows(E/mode/A)};check(set(old)==set(new) and len(old)==113,'annual_registry')
    change=0
    for k,n in new.items():
        o=old[k];check(o['official_annual_specific']==n['official_annual_specific'],'annual_oracle_unchanged');changed=o['actual_annual_specific']!=n['actual_annual_specific'];check(changed==(n['table'] in ['54','55','56','57']),'annual_change_scope');change+=changed
        reg.append(dict(mode=mode,id=k,before=o['actual_annual_specific'],after=n['actual_annual_specific'],changed=changed,monthly_pass_before=o['monthly_pass'],monthly_pass_after=n['monthly_pass']))
    oldm={(x['id'],x['month']):x for x in rows(P/mode/M)};newm={(x['id'],x['month']):x for x in rows(E/mode/M)};check(set(oldm)==set(newm) and len(oldm)==1356,'monthly_registry');nchange=0
    for k,n in newm.items():
        o=oldm[k];check(n['expected_heb_kwh']==o['expected_heb_kwh'],'monthly_oracle_unchanged');changed=n['actual_heb_kwh']!=o['actual_heb_kwh'];check(changed==(n['table'] in ['54','55','56','57']),'monthly_change_scope');nchange+=changed
    s=dict(registered=len(new),executed=sum(bool(n['actual_annual_specific']) for n in new.values()),annual_pass=sum(bool(n['annual_delta']) and abs(float(n['annual_delta']))<=.00501 for n in new.values()),monthly_pass=sum(n['monthly_pass']=='True' for n in new.values()),strict_pass=sum(n['classification']=='SOURCE_EXACT_PASS' for n in new.values()),changed_annual=change,changed_monthly=nchange)
    check(s['executed']==98 and s['monthly_pass']==(64 if mode=='selected' else 0) and s['strict_pass']==0,'baseline_admission');summary[mode]=s
write('B12B_REGRESSION.csv',reg)
base=traces('default');receipt=read(E/'H5050/B12B_FIXTURE_RECEIPTS.json');par=[]
for r in receipt:
    if r['Id'] not in ('17','23'):continue
    table={'17':29,'23':35}[r['Id']];cl=r['Climate'];suffix='F1-REAL_REFERENCE' if cl=='reference' else 'F3-REAL_SITE';h=base[f'T{table}-{suffix}']['annexD'];g=r['AnnexD'];check(h['unitCount']==g['UnitCount']==36 and r['BuildingDwellingCount']==10,'equipment_count_parity');close(h['wholeBuildingGrossFloorAreaSquareMetres'],g['WholeBuildingGrossFloorAreaSquareMetres'],'area_parity');par.append(dict(combination=r['Id'],climate=cl,h5056_units=h['unitCount'],h5050_units=g['UnitCount'],building_dwellings=r['BuildingDwellingCount'],area_m2=g['WholeBuildingGrossFloorAreaSquareMetres']))
check(len(par)==4,'gas_receipt_count');write('B12B_EQUIPMENT_PARITY.csv',par)
# Invert all four rounded service indicator constraints for an all-electric service.
rs=next(x for x in read(root/'validation/AT2025_IMMUTABLE_ORACLE/H5050_2_2025/oracle.json')['resultSets'] if x['combination']=='35-without-storage')
factors={'PEB_total':1.43,'PEB_nonrenewable':.43,'PEB_renewable':1.,'CO2eq':.074}
area=192;cols={'heatingComponent':'HEB_RH','dhwComponent':'HEB_TW','auxHeating':'HEB_RH_HE','auxDhw':'HEB_TW_HE'}
comparison=[];thermal=[];ir=[]
for climate,suffix in [('reference','F1-REAL_REFERENCE'),('site','F3-REAL_SITE')]:
    id='T54-'+suffix; b=base[id]['months'];o=traces('default',P)[id]['months'];s=rs['tables'][climate];limits={}
    for key,col in cols.items():
        lo=max([0]+[(s['rows'][k][col]-.005)*area/f for k,f in factors.items()]);hi=min((s['rows'][k][col]+.005)*area/f for k,f in factors.items());check(lo<=hi,'reference_intersection');limits[key]=(lo,hi)
    for mode,t in [('B12A',o),('B12B',b),('fan-16',traces('fan-16')[id]['months']),('fan-24',traces('fan-24')[id]['months'])]:
        for k in cols:
            v=sum(m[k] for m in t);lo,hi=limits[k];comparison.append(dict(climate=climate,mode=mode,component=k,actual_kwh=v,lower_kwh=lo,upper_kwh=hi,interval_pass=lo-1e-9<=v<=hi+1e-9))
        if mode.startswith('fan-'):
            hours=int(mode.split('-')[1]);power=192*.8*2.6*.28*(750+750)/3600000
            for i,(before,after) in enumerate(zip(b,t)):
                for k in ['heatingComponent','dhwComponent','auxDhw','heatingDistribution','dhwDistribution','dhwStorage']:close(before[k],after[k],'fan_preserves_thermal_and_dhw')
                fan=power*hours*before['period']['heatingDays'];close(after['auxHeating'],fan,'fan_eq36_38_44_46_244');close(after['heb'],before['heb']+fan,'fan_HEB_conservation');thermal.append(dict(climate=climate,mode=mode,month=i+1,heating_days=before['period']['heatingDays'],fan_power_kw=power,independent_fan_kwh=fan,compiled_fan_kwh=after['auxHeating']))
    # Eq.96 replay: conditional choice of Table38 row, never fitted or adopted.
    q=sum(m['balance']['requiredHeating'] for m in b);base_h=sum(m['heatingComponent'] for m in b)
    for f in [.93,.90]:
        h=0
        for m in b:
            qi=m['balance']['requiredHeating'];close(m['heatingGeneration'],.005*qi,'legacy_eq95');h+=m['heatingComponent']-m['heatingGeneration']+((f-1)+.005)*qi
        ir.append(dict(climate=climate,conditional_f_corr_ir=f,required_heating_kwh=q,eq95_heating_kwh=base_h,eq96_heating_kwh=h,reference_lower_kwh=limits['heatingComponent'][0],reference_upper_kwh=limits['heatingComponent'][1],qualification='DIAGNOSTIC_ONLY_TABLE38_BASIS_OPEN'))
write('B12B_DIRECT_ELECTRIC_SERVICES.csv',comparison);write('B12B_FAN_REPLAY.csv',thermal);write('B12B_IR_REPLAY.csv',ir)
# T8 diagnostic and T50 actual default blocker, not inferred from classification labels.
t8=rows(E/'t8-diagnostic/B12B_T8_DIAGNOSTIC_1.csv')[0];m=traces('t8-diagnostic')[t8['id']]['months'][7];check(m['period']['heatingFraction']==0 and m['period']['usefulHeatingDemandForMonthStateKilowattHours']>0 and m['period']['heatingDays']==31,'T8_contradiction');close(m['generation']['roomHeaterBasisQhStarKilowattHours'],m['period']['usefulHeatingDemandForMonthStateKilowattHours'],'T8_guarded_fallback')
bl=[]
for r in rows(E/'default'/A):
    if r['id']==t8['id'] or r['table']=='50':
        err=r['runtime_open_findings'];check(('EAW-H5056-EQ94-001' if r['table']=='8' else 'positive Qkom,WB cannot be allocated') in err,'blocker_preserved');bl.append(dict(id=r['id'],execution_state=r['execution_state'],diagnostic=err.split('   at ')[0]))
write('B12B_BLOCKERS.csv',bl)
h50=read(E/'H5050/FORMAL_PHASE3_33_H5050_EXECUTION_CENSUS_PASS.json')['summary'];check(h50['registered']==44 and h50['executedPartial']==36 and h50['strictAccepted']==0,'H5050_admission');summary['H5050']=h50
summary.update(checks=dict(checks),total_checks=sum(checks.values()),T8=dict(status='DIAGNOSTIC_ONLY',august_useful_heat_kwh=m['period']['usefulHeatingDemandForMonthStateKilowattHours'],annual_specific=float(t8['actual_annual_specific']),monthly_max_error=float(t8['monthly_max_delta_kwh'])),normative_admission='HOLD')
(E/'B12B_SUMMARY.json').write_text(json.dumps(summary,indent=2)+'\n');print(json.dumps(summary,indent=2))
