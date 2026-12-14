#!/usr/bin/env python3
"""Read-only census classification; never writes production inputs or normative targets."""
import argparse, csv, hashlib, json, math, re, subprocess
from collections import Counter, defaultdict
from decimal import Decimal as D
from pathlib import Path

parser=argparse.ArgumentParser(description=__doc__)
parser.add_argument('evidence',type=Path)
parser.add_argument('--root',type=Path,default=Path(__file__).resolve().parents[1])
parser.add_argument('--norms',type=Path,help='Optional authorized local original PDFs; not bundled')
args=parser.parse_args(); E=args.evidence.resolve(); root=args.root.resolve()
A='H5056_2_FINAL_RECERTIFICATION_113.csv'; M='H5056_2_MONTHLY_1356.csv'
def load(p): return json.loads(p.read_text(encoding='utf-8-sig'))
def csvread(p):
    with p.open(encoding='utf-8-sig',newline='') as f:return list(csv.DictReader(f))
def write(name,rows):
    assert rows,name
    with (E/name).open('w',encoding='utf-8',newline='') as f:
        w=csv.DictWriter(f,fieldnames=list(rows[0]));w.writeheader();w.writerows(rows)
def dump(name,o): (E/name).write_text(json.dumps(o,indent=2,ensure_ascii=False)+'\n')
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
def val(s):return None if s in ('',None) else float(s)
def yes(s):return str(s).lower()=='true'
def require(q,label):
    if not q:raise AssertionError(label)
base=root/'validation/AT2025_IMMUTABLE_ORACLE'; p56=base/'H5056_2_2025/oracle.json';p50=base/'H5050_2_2025/oracle.json';o56=load(p56);o50=load(p50)
manifest=load(root/'validation/H5056_2_2025/phase5_10/h5056-2-final-recertification-cases.json')['cases']
manifest={r['id']:r for r in manifest}
oracle={(t['tableNumber'],v['fall'],v['semanticCase']):(t,v) for t in o56['resultTables'] for v in t['vectors']}
require(len(manifest)==len(oracle)==113,'H5056 unique vectors')
require(sha(p56)=='6ea485e4dede71c2837d19d5d24edbe3c5df1f4699901940a2eb2941a043ccee','H5056 immutable oracle')
require(sha(p50)==load(root/'validation/H5050_2_2026/corrigendum.json')['baseOracleSha256'],'H5050 immutable base oracle')
source={'H5056_oracle_sha256':sha(p56),'H5050_2025_oracle_sha256':sha(p50),'original_pdf_check':'NOT_RUN'}
if args.norms:
    def blocks(pdf):
        s=subprocess.check_output(['pdftotext','-layout',str(pdf),'-'],text=True)
        starts=list(re.finditer(r'(?m)^\s*Tabelle\s+(\d+)\s+[—–-]',s))
        require(len(starts)==len({int(x[1]) for x in starts}),'unique printed table headings')
        return {int(x[1]):s[x.end():starts[i+1].start() if i+1<len(starts) else len(s)] for i,x in enumerate(starts)}
    pdf56=args.norms/'OENORM_H_5056-2_2025_10_15_de.pdf';pdf50=args.norms/'OENORM_H_5050-2_2026_11_01_de.pdf'
    require(sha(pdf56)==o56['sourcePdfSha256'],'H5056 original PDF identity')
    b56=blocks(pdf56); b50=blocks(pdf50)
    pattern=r'(?<![\d,])[-−–]?\d+(?: \d{3})*,\d{2,3}(?!\d)'
    def numbers(s):return [D(v.replace(' ','').replace(',','.').replace('−','-').replace('–','-')) for v in re.findall(pattern,s)]
    counts=[]
    for t in o56['resultTables']:
        rows=[]
        for l in b56[t['tableNumber']].splitlines():
            m=re.match(r'^\s*([123])\s+(.*)',l)
            if m and len(numbers(m[2]))==13:rows.append((int(m[1]),numbers(m[2])))
        ex=[(v['fall'],[D(str(x)) for x in v['monthlyHEBKWh']+[v['annualSpecificHEBKWhM2a']]]) for v in t['vectors']]
        require(rows==ex,f'H5056 table {t["tableNumber"]}')
        counts.append({'standard':'H5056-2:2025','table':t['tableNumber'],'kind':'monthly_and_annual_HEB','numeric_cells_verified':len(ex)*13,'nonnumeric_cells_not_compared':0,'status':'PASS'})
    for rs in o50['resultSets']:
        for typ in ['reference','site']:
            t=rs['tables'][typ]; cols=t['columns']; rows=[x for l in b50[t['tableNumber']].splitlines() if len(x:=numbers(l))==len(cols)]
            ex=[[D(str(v[c])) for c in cols] for v in t['rows'].values()]
            require(rows==ex,f'H5050 energy table {t["tableNumber"]}')
            counts.append({'standard':'H5050-2:2026','table':t['tableNumber'],'kind':typ,'numeric_cells_verified':len(cols)*4,'nonnumeric_cells_not_compared':0,'status':'PASS'})
        t=rs['tables']['certificate']; ex=[D('21.35') if t['tableNumber']==126 and v['quantity']=='EEBRK' else D(str(v['value'])) for v in t['metrics'] if v['value'] is not None]; rows=[]
        for l in b50[t['tableNumber']].splitlines():
            x=numbers(l)
            if x and len(x)<=3 and not re.search(r'Tabelle|θ|Lizenz|Vervielfältigung',l):rows+=x
            if len(rows)>=len(ex):break
        require(rows==ex,f'H5050 certificate table {t["tableNumber"]}')
        counts.append({'standard':'H5050-2:2026','table':t['tableNumber'],'kind':'certificate','numeric_cells_verified':len(ex),'nonnumeric_cells_not_compared':len(t['metrics'])-len(ex),'status':'PASS_NUMERIC_VALUES'})
    write('B12A_SOURCE_ORACLE_CHECK.csv',counts)
    source.update(original_pdf_check='PASS_NUMERIC_VALUES',H5056_pdf_sha256=sha(pdf56),H5050_2026_pdf_sha256=sha(pdf50),H5056_numeric_cells=sum(r['numeric_cells_verified'] for r in counts if r['standard'].startswith('H5056')),H5050_numeric_cells=sum(r['numeric_cells_verified'] for r in counts if r['standard'].startswith('H5050')),H5050_nonnumeric_cells_not_compared=sum(r['nonnumeric_cells_not_compared'] for r in counts))

modes=['default','selected','printed']; ann={};mon={};mode_summary={}; checks=Counter(); reg={}
for mode in modes:
    ar=csvread(E/mode/A);mr=csvread(E/mode/M)
    ann[mode]={r['id']:r for r in ar};mon[mode]={(r['id'],int(r['month'])):r for r in mr}
    require(len(ar)==len(ann[mode])==113 and set(ann[mode])==set(manifest),'annual population '+mode)
    require(len(mr)==len(mon[mode])==1356 and set(mon[mode])=={(i,m) for i in manifest for m in range(1,13)},'monthly population '+mode)
    ctr=Counter(); maxima=[]
    for i,r in ann[mode].items():
        t,v=oracle[(int(r['table']),int(r['fall']),r['semantic_case'])]; require(manifest[i]['preset']==r['preset'] and manifest[i]['fixture']==r['fixture'],'fixture identity '+i)
        require(D(r['official_annual_specific']).quantize(D('.01'))==D(str(v['annualSpecificHEBKWhM2a'])),'annual oracle '+i); checks['annual_oracle']+=1
        executed=val(r['actual_annual_specific']) is not None; cells=[mon[mode][i,m] for m in range(1,13)]; dif=[]
        for k,c in enumerate(cells):
            require(D(c['expected_heb_kwh']).quantize(D('.01'))==D(str(v['monthlyHEBKWh'][k])),'monthly oracle '+i);checks['monthly_oracle']+=1
            x=val(c['actual_heb_kwh']); require((x is not None)==executed,'null semantics '+i);checks['null_semantics']+=1
            if executed:
                delta=x-float(c['expected_heb_kwh']);require(abs(delta-float(c['delta_kwh']))<1e-8,'monthly residual '+i);checks['monthly_delta']+=1
                require(yes(c['numeric_pass'])==(abs(delta)<=.011),'monthly comparator '+i);checks['monthly_comparator']+=1
                dif.append(delta);ctr['monthly_cell_pass']+=abs(delta)<=.011;ctr['monthly_cell_rounding_pass']+=abs(delta)<=.005
        if not executed:ctr['blocked']+=1;continue
        ctr['executed']+=1; delta=float(r['actual_annual_specific'])-float(r['official_annual_specific']);require(abs(delta-float(r['annual_delta']))<1e-9,'annual residual '+i);checks['annual_delta']+=1
        mm=max(map(abs,dif)); require(abs(mm-float(r['monthly_max_delta_kwh']))<1e-8 and yes(r['monthly_pass'])==(mm<=.011),'vector comparator '+i);checks['vector_comparator']+=1
        annual=abs(delta)<=.00501; monthly=mm<=.011; ctr['annual_pass']+=annual;ctr['monthly_vector_pass']+=monthly;ctr['joint_pass']+=annual and monthly;ctr['joint_printed_rounding_pass']+=abs(delta)<=.005 and mm<=.005
        ctr['strict_source_pass']+=r['classification']=='SOURCE_EXACT_PASS'
        # Cross-check actual annual HEB against sum of monthly energy on the oracle gross floor area.
        require(abs(sum(float(c['actual_heb_kwh']) for c in cells)/t['grossFloorAreaM2']-float(r['actual_annual_specific']))<1e-7,'annual monthly actual closure '+i);checks['actual_annual_monthly_closure']+=1
    mode_summary[mode]=dict(ctr)
    reg[mode]={f:sha(E/mode/f) for f in (A,M)}
    require(ctr['executed']==98 and ctr['blocked']==15,'execution census '+mode)
    require(ctr['strict_source_pass']==0,'no admission '+mode)
expected={'default':0,'selected':64,'printed':3}
for k,v in expected.items():require(mode_summary[k]['joint_pass']==v,'parent expected joint '+k)
# Explicitly separate observed gates from inferred candidate operator dependencies.
ops={
 'BLDG':'B8110 monthly building demand; fixture, climate and recovery inputs',
 'PERIOD':'H5056 Eq.59–63 heating days/fraction and Eq.15/19/74 demand weighting',
 'DHW':'DHW emission, distribution, storage, charge pump (Eq.28–38, 227/228)',
 'AUX':'Auxiliary-energy allocation and recovery (Eq.22–24, 225, 235–252)',
 'DIST':'Heating distribution and storage (Eq.2–6, Tables 19/33/35)',
 'LEDGER':'H5050 service/carrier posting and conversion factors',
 'REF':'OIB allowable reference equipment, demand/gain-state, and H5050 §7.4.3',
 'BOILER':'Boiler operating/standby/cycling, Eq.101–118, Annex D',
 'BIOMASS':'Combined biomass feed screw, Eq.235/252, AUD-H5056-008',
 'NOSTORAGE':'Combined gas without DHW storage, Eq.114, AUD-H5056-006',
 'DISTRICT':'District heat exchanger and partial-month operation, AUD-H5056-010',
 'TERTIARY':'Tertiary distribution / local heat exchanger and service ownership',
 'TWOPIPE':'Annex C shared two-pipe topology and recovery, AUD-H5056-001/003',
 'ROOM':'Local room heater and separate electric DHW',
 'HP':'HP Table41–45 temperature, capacity, COP and interval runtime',
 'GASHP':'Gas absorption HP §8.5.4 and Eq.14–16 eAWZ/environmental heat',
 'BIV':'T48 bivalent alternative allocation Eq.148/149/151 and combined ownership',
 'SOLAR':'Solar thermal Eq.160–177, storage and zero-demand generation losses',
 'PV':'PV Eq.197–222, self-use and national reporting; HEB upstream',
 'BAT':'Battery storage and allocation source inputs',
 'FACTORS':'Monthly primary-energy conversion factors',
 'CHP':'Fuel cell Table68, §15 part-load data and pre-balance topology',
 'VENT':'Ventilation/night-ventilation fixture and H5057 transfer',
 'COOL':'H5058 cooling and Annex B feedback; H5056 air-heating topology'
}
def family(p):
    if 'Bivalent' in p:return 'Bivalent HP + logwood'
    if 'SolarThermal' in p:return 'Solar thermal + wood chips'
    if 'Hydrogen' in p:return 'Hydrogen fuel cell'
    if 'PvDirect' in p:return 'Direct electric + PV'
    if 'GasHeatPump' in p:return 'Gas absorption HP'
    if 'Groundwater' in p:return 'Groundwater HP'
    if 'TwoPipe' in p:return 'District heat / shared two-pipe'
    if 'Tertiary' in p:return 'District heat / tertiary'
    if 'DistrictHeating' in p:return 'District heat / conventional'
    if 'Pellet' in p:return 'Pellet boiler'
    if 'GasCombination' in p:return 'Gas combination boiler'
    if 'CondensingBoiler' in p:return 'Condensing boiler'
    if 'RoomHeater' in p or 'IndividualStove' in p:return 'Room heater + electric DHW'
    if 'WorstCase' in p:return 'Worst-case mixed system'
    raise ValueError(p)
def dependencies(p,semantic='',h50=None):
    f=family(p); ds={'BLDG','PERIOD','DHW','AUX','LEDGER'}
    if 'Room heater' not in f and 'Direct electric' not in f:ds.add('DIST')
    if semantic=='MAX_REFERENCE':ds.add('REF')
    if f in ('Pellet boiler','Gas combination boiler','Condensing boiler','Bivalent HP + logwood','Solar thermal + wood chips'):ds.add('BOILER')
    if f in ('Pellet boiler','Solar thermal + wood chips'):ds.add('BIOMASS')
    if f=='Gas combination boiler':ds.add('NOSTORAGE')
    if f.startswith('District heat'):ds.add('DISTRICT')
    if f.endswith('tertiary') or f.endswith('two-pipe'):ds.add('TERTIARY')
    if f.endswith('two-pipe'):ds.add('TWOPIPE')
    if f in ('Room heater + electric DHW','Worst-case mixed system'):ds.add('ROOM')
    if f in ('Groundwater HP','Bivalent HP + logwood','Gas absorption HP'):ds.add('HP')
    if f=='Gas absorption HP':ds.add('GASHP')
    if f=='Bivalent HP + logwood':ds.add('BIV')
    if f=='Solar thermal + wood chips':ds.add('SOLAR')
    if f=='Direct electric + PV':ds.add('PV')
    if 'Battery' in p:ds.add('BAT')
    if 'MonthlyConversion' in p:ds.add('FACTORS')
    if f=='Hydrogen fuel cell':ds.add('CHP')
    if f=='Worst-case mixed system':ds.add('VENT')
    if h50:
        ds.add('REF') # all H5050 result sets include allowable states; not assertion of a specific reference archetype
        if h50.get('h5057Variant',0):ds.add('VENT')
        if h50.get('h5058Variant'):ds.add('COOL')
    return sorted(ds)
def blocker(r):
    if val(r['actual_annual_specific']) is not None:return ''
    t=int(r['table']);return {8:'FIXTURE_NIGHT_VENTILATION_WITHOUT_COOLED_ZONE',30:'TWO_PIPE_SOURCE_GATE',36:'TWO_PIPE_SOURCE_GATE',48:'BIVALENT_SOURCE_GATE',50:'POSITIVE_COMBINED_LOSS_ZERO_RESIDUAL_DEMAND',59:'FUEL_CELL_PREBALANCE_AND_PART_LOAD_SOURCE_GATE'}[t]
def match(r):return yes(r['monthly_pass']) and val(r['annual_delta']) is not None and abs(float(r['annual_delta']))<=.00501
h50=load(E/'H5050/h5050-phase3.33-execution-census.json'); hcases=h50['cases']; require(len(hcases)==44 and len({c['id'] for c in hcases})==44,'H5050 case count')
# Match fixture + preset, not table/result-set number. Extra NWG ventilation/cooling result sets are distinct.
hmap={(c['fixture'],c['preset']):c['id'] for c in hcases if not c.get('h5057Variant',0) and not c.get('h5058Variant') and c['id'] not in ['36','37','40','41','42','43']}
require(len(hmap)==38,'38 common equipment/fixture combinations')
allrows=[]; mrows=[]; dep=[]; traced=[]; trace=load(E/'default/service-balance-trace.json'); tr={r['id']:r['data'] for r in trace};require(len(tr)==65,'real trace count')
for i,r in ann['default'].items():
    s=ann['selected'][i]; p=ann['printed'][i]; t,v=oracle[int(r['table']),int(r['fall']),r['semantic_case']]; area=t['grossFloorAreaM2']; executed=val(r['actual_annual_specific']) is not None
    ms=[mon['default'][i,m] for m in range(1,13)]; dx=[float(x['delta_kwh']) for x in ms] if executed else []
    row=dict(r);row.update(system_family=family(r['preset']),h5050_combination=hmap[(r['fixture'],r['preset'])],gross_floor_area_m2=area,project_file=manifest[i].get('projectFile'),blocker_code=blocker(r),historical_selected_joint_match=match(s),printed_joint_match=match(p),default_joint_match=match(r),selected_annual_specific=val(s['actual_annual_specific']),selected_annual_delta=val(s['annual_delta']),selected_monthly_max_delta_kwh=val(s['monthly_max_delta_kwh']),printed_annual_specific=val(p['actual_annual_specific']),printed_annual_delta=val(p['annual_delta']),printed_monthly_max_delta_kwh=val(p['monthly_max_delta_kwh']),default_monthly_mae_kwh=sum(map(abs,dx))/12 if dx else None,default_monthly_rmse_kwh=math.sqrt(sum(x*x for x in dx)/12) if dx else None,default_annual_absolute_error_pct=100*abs(float(r['annual_delta']))/float(r['official_annual_specific']) if executed and float(r['official_annual_specific']) else None,default_peak_error_month=(max(range(12),key=lambda j:abs(dx[j]))+1) if dx else None,default_monthly_cancellation_kwh=(sum(map(abs,dx))-abs(sum(dx)))/2 if dx else None,default_summer_signed_delta_kwh=sum(dx[5:8]) if dx else None,default_winter_signed_delta_kwh=sum(dx[j] for j in [0,1,11]) if dx else None,development_class='BLOCKED' if not executed else 'RECOVER_HISTORICAL_PATH' if match(s) else 'UNRESOLVED_EVEN_IN_HISTORICAL_PATH',candidate_dependencies=';'.join(dependencies(r['preset'],r['semantic_case'])))
    allrows.append(row)
    for op in dependencies(r['preset'],r['semantic_case']):dep.append({'population':'H5056','id':i,'operator':op,'dependency_basis':'candidate_scope_from_fixture_and_preset_not_proven_cause','state':row['development_class']})
    for m in range(1,13):
        z=dict(mon['default'][i,m]);z.update(selected_actual_heb_kwh=val(mon['selected'][i,m]['actual_heb_kwh']),selected_delta_kwh=val(mon['selected'][i,m]['delta_kwh']),printed_actual_heb_kwh=val(mon['printed'][i,m]['actual_heb_kwh']),printed_delta_kwh=val(mon['printed'][i,m]['delta_kwh']));mrows.append(z)
        if i in tr:
            c=tr[i]['months'][m-1]; d=c['balance'];require(abs(c['heb']-float(z['actual_heb_kwh']))<1e-8,'service trace HEB '+i); require(abs(c['heatingComponent']+c['dhwComponent']+c['auxHeating']+c['auxDhw']-c['heb'])<1e-7,'HEB ledger '+i);checks['real_service_ledger']+=1
            traced.append({'id':i,'month':m,'required_heat_heating_kwh':d['requiredHeating'],'required_heat_dhw_kwh':d['requiredDhw'],'heating_days':d['heatingDays'],'heating_fraction':d['heatingFraction'],'heating_component_kwh':c['heatingComponent'],'dhw_component_kwh':c['dhwComponent'],'aux_heating_kwh':c['auxHeating'],'aux_dhw_kwh':c['auxDhw'],'heating_distribution_kwh':c['heatingDistribution'],'heating_generation_kwh':c['heatingGeneration'],'dhw_distribution_kwh':c['dhwDistribution'],'dhw_generation_kwh':c['dhwGeneration'],'actual_heb_kwh':c['heb'],'delta_kwh':float(z['delta_kwh'])})
write('B12A_H5056_CASES.csv',allrows);write('B12A_H5056_MONTHLY.csv',mrows);write('B12A_H5056_REAL_SERVICE_RECEIPTS.csv',traced)
write('B12A_H5056_BLOCKERS.csv',[{k:r[k] for k in ('id','table','page','preset','h5050_combination','blocker_code','classification','source_open_findings','runtime_open_findings','reason')} for r in allrows if r['blocker_code']])
# H5050: full registry, observed execution failures, source gates and real branch metric residuals.
branches=defaultdict(list)
for b in h50['branches']:branches[b['id']].append(b)
require(len(h50['branches'])==72,'H5050 real-climate branches')
hrows=[]; hb=[]; gates=[]
ref50={x['combination']:x['tables'] for x in o50['resultSets']}
require(set(ref50)=={x['id'] for x in hcases},'H5050 oracle/census registry')
for c in hcases:
    i=c['id']; bs=branches[i]; require(len(bs)==(0 if c['executionStatus'].startswith('BLOCKED') else 2),'H5050 branch completeness '+i)
    matched56=[r['id'] for r in allrows if r['h5050_combination']==i]
    hrows.append({'id':i,'result_set':c['resultSet'],'fixture':c['fixture'],'preset':c['preset'],'execution_status':c['executionStatus'],'materialized_states':c['scenarioCount'],'complete_states':c['completeScenarioCount'],'strict_accepted':c['strictPart2Accepted'],'max_mixed_metric_delta':c['maxMetricDelta'] if bs else None,'blocker_category':c['blockerCategory'],'blocker_detail':c['blockerDetail'],'incomplete_scenario_notes':' | '.join(c['incompleteScenarioNotes']),'matching_h5056_vectors':';'.join(matched56),'candidate_dependencies':';'.join(dependencies(c['preset'],h50=c))})
    for op in dependencies(c['preset'],h50=c):dep.append({'population':'H5050','id':i,'operator':op,'dependency_basis':'candidate_scope_from_fixture_and_preset_not_proven_cause','state':c['executionStatus']})
    for note in c['incompleteScenarioNotes']:
        gates.append({'id':i,'state':note.split(':',1)[0],'observed_gate_detail':note})
    for b in bs:
        for met in ('eeb','peb','nonRen','ren','co2'):
            a=b['actual'][met];t=b['target'][met];delta=b['delta'][met];require(abs(a-t-delta)<1e-10,'H5050 delta '+i);checks['H5050_branch_metric_delta']+=1
            ts=ref50[i];cl=b['climate']; expected=(next(x['value'] for x in ts['certificate']['metrics'] if x['quantity']==('EEBRK' if cl=='reference' else 'EEBSK')) if met=='eeb' else ts[cl]['rows'][{'peb':'PEB_total','nonRen':'PEB_nonrenewable','ren':'PEB_renewable','co2':'CO2eq'}[met]]['EEB'])
            if i=='35-with-storage-and-solar-mandate' and cl=='reference' and met=='eeb':expected=21.35
            require(abs(t-expected)<1e-10,'H5050 metric oracle mapping '+i);checks['H5050_branch_metric_oracle']+=1
            hb.append({'id':i,'climate':b['climate'],'metric':met,'unit':'kg CO2eq/(m2 a)' if met=='co2' else 'kWh/(m2 a)','actual':a,'target':t,'delta':delta,'within_runner_tolerance_0_011':abs(delta)<=.011,'state_complete':b['complete']})
write('B12A_H5050_CASES.csv',hrows);write('B12A_H5050_BRANCH_METRICS.csv',hb);write('B12A_H5050_STATE_GATES.csv',gates);write('B12A_OPERATOR_DEPENDENCIES.csv',dep)
# Observed H5050 source gates, counted once per state and per result set.
gate_rows=[]
for g in ['OIB_REFERENCE_EQUIPMENT_ADMISSION_HOLD','H5057_RLT','H5056_SYSTEM','H5056_GROUNDWATER_SOURCE_BOUNDARY_HOLD','PV_ALLOCATION','MONTHLY_CONVERSION_FACTORS','H5058_COOLING']:
    rows=[r for r in gates if g in r['observed_gate_detail']];ids=sorted({r['id'] for r in rows})
    gate_rows.append({'observed_gate':g,'incomplete_state_count':len(rows),'affected_materialized_result_sets':len(ids),'ids':';'.join(ids)})
write('B12A_H5050_GATE_COVERAGE.csv',gate_rows)
# Coverage counts are original fixture/preset audit scope, NOT an instrumented call graph or identified causal failures.
# For MAX_REFERENCE the original preset is a scenario label; the actual reference projection must be independently materialized.

opr=[]
for op,label in ops.items():
    s=[x for x in dep if x['operator']==op]; ss=[x for x in s if x['population']=='H5056']; hh=[x for x in s if x['population']=='H5050'];opr.append({'operator':op,'description':label,'h5056_vector_scope':len(ss),'h5056_blocked_scope':sum(x['state']=='BLOCKED' for x in ss),'h5056_historical_match_scope':sum(x['state']=='RECOVER_HISTORICAL_PATH' for x in ss),'h5056_unresolved_selected_scope':sum(x['state']=='UNRESOLVED_EVEN_IN_HISTORICAL_PATH' for x in ss),'h5050_result_set_scope':len(hh),'h5050_blocked_scope':sum(x['state'].startswith('BLOCKED') for x in hh),'qualification':'OPEN_OR_PARTIAL_NOT_CERTIFIED'})
write('B12A_OPERATOR_COVERAGE.csv',opr)
fs=[]
for f in sorted({r['system_family'] for r in allrows}):
    rs=[r for r in allrows if r['system_family']==f];fs.append({'family':f,'tables':';'.join(str(t) for t in sorted({int(r['table']) for r in rs})),'registered':len(rs),'executed':sum(not r['blocker_code'] for r in rs),'blocked':sum(bool(r['blocker_code']) for r in rs),'historical_matches':sum(r['historical_selected_joint_match'] for r in rs),'printed_matches':sum(r['printed_joint_match'] for r in rs),'default_matches':sum(r['default_joint_match'] for r in rs),'strict_matches':0})
write('B12A_SYSTEM_FAMILIES.csv',fs)
changed=[r for r in mrows if r['selected_actual_heb_kwh'] is not None and abs(r['selected_actual_heb_kwh']-r['printed_actual_heb_kwh'])>1e-8]
period={'changed_monthly_cells':len(changed),'changed_vectors':len({r['id'] for r in changed}),'lost_joint_matches':sum(r['historical_selected_joint_match'] and not r['printed_joint_match'] for r in allrows),'retained_joint_matches':[r['id'] for r in allrows if r['printed_joint_match']]}
write('B12A_PERIOD_ABLATION_CHANGED.csv',[{'id':r['id'],'month':r['month'],'selected_heb_kwh':r['selected_actual_heb_kwh'],'printed_heb_kwh':r['printed_actual_heb_kwh'],'printed_minus_selected_kwh':r['printed_actual_heb_kwh']-r['selected_actual_heb_kwh']} for r in changed])
for mode,expected in {'default':{'annual':'eb21efd45c926635379c21cb657451e7242bfb1c10e67cae204b1d042e643328','monthly':'2bd2c5b660787e34e8081bf494658af4748856ee09e5c691f334dd15285482e0'},'selected':{'annual':'b5bcd8e397590c9e4466ea47c52fb4f0a10129797bb69e83b1a5b3b77eb65d1b','monthly':'f6ecc743d40e594a13390928258a97ea87cf55c040b79ce870306306a50e30e1'}}.items():
    require(reg[mode][A]==expected['annual'] and reg[mode][M]==expected['monthly'],'frozen parent regression '+mode)
summary={'stage':'WP23_R7H6_E5D5B12A','normative_admission':'HOLD','source':source,'modes':mode_summary,'regression_hashes':reg,'independent_checks':dict(checks),'H5056_execution_states':dict(Counter(r['execution_state'] for r in allrows)),'H5056_classifications':dict(Counter(r['classification'] for r in allrows)),'H5056_blocker_counts':dict(Counter(r['blocker_code'] for r in allrows if r['blocker_code'])),'H5056_development_classes':dict(Counter(r['development_class'] for r in allrows)),'H5050':h50['summary'],'H5050_real_branch_metrics':len(hb),'H5050_real_branch_metric_passes':sum(r['within_runner_tolerance_0_011'] for r in hb),'period_ablation':period,'H5050_observed_gate_coverage':gate_rows,'frozen_default_and_selected_csv_hashes_match':True,'operator_scope_count':len(ops),'operator_dependency_edges':len(dep),'limitations':['Observed source gates are not proven root causes. Operator dependencies are inferred from fixture/preset and represent candidate audit scope; MAX_REFERENCE rows retain the original system-family label and are not an instrumented reference-equipment call graph.','H5056 uses runner tolerances 0.00501 annual, 0.011 monthly; stricter printed rounding is also reported.','H5050 executable gate compares five aggregate metrics in each real branch, not all 4160 published cells.','Source PDF audit compares ordered numeric values under table headings, not all equipment text or nonnumeric placeholders.','No physical hourly or production source changes.']}
dump('B12A_SUMMARY.json',summary);print(json.dumps(summary,indent=2))
