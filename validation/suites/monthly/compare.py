#!/usr/bin/env python3
"""Compare current managed Calculate receipts and report projection to REF16B evidence.
The native UI/geometry/archive remains a separate gate. Run replay.sh first.
"""
import argparse, csv, json, pathlib, sys, math
from collections import Counter
p=argparse.ArgumentParser();p.add_argument('baseline',type=pathlib.Path);p.add_argument('replay',type=pathlib.Path);p.add_argument('--output',type=pathlib.Path,required=True);a=p.parse_args()
rows=[]; categories=Counter(); state_records=0; report_states=0
# Route evidence is separate from the byte-exact historical oracle. A
# component entry-point pass must not imply a single canonical solver.
route_rows=[]; routes=Counter(); closed_states=0
# Scan all historical files before the strict existing comparison. A failure
# in one configuration must not conceal discrepancies in the remaining 43.
a.output.mkdir(parents=True,exist_ok=True)
discrepancies=[]
receipt_leaves=[]
sys.path.insert(0,str(pathlib.Path(__file__).resolve().parents[3]))
from build.receipt_qualification import differences, is_blocking
exact_receipts = set()
exact_states = 0


def record_receipt(key, expected, actual):
    # Scan even equal receipts for non-finite values. Keep all categories,
    # including failures after the first 24 samples, in the exact gate.
    kinds = Counter()
    blocking = 0
    sample = []
    for row in differences(expected, actual):
        kinds[row['kind']] += 1
        blocking += is_blocking(row)
        receipt_leaves.append({**key, **row})
        if len(sample) < 24:
            sample.append(row)
    if kinds:
        discrepancies.append({**key, 'status': 'RECEIPT_DIFFERENCE',
                              'difference_count': sum(kinds.values()),
                              'blocking_count': blocking,
                              'difference_kinds': dict(kinds), 'first_differences': sample})
    return not kinds


for group in ('conventional','local','nwg'):
    for mode in ('receipts','direct'):
        old={f.name:f for f in (a.baseline/group/mode).glob('*.receipt.json')}
        new={f.name:f for f in (a.replay/group/mode).glob('*.receipt.json')}
        for name in sorted(old.keys()|new.keys()):
            key={'group':group,'mode':mode,'configuration':name}
            if name not in old or name not in new:
                discrepancies.append({**key,'status':'MISSING_OR_EXTRA_RECEIPT'});continue
            try:
                prev=json.loads(old[name].read_text())['Receipt'];cur=json.loads(new[name].read_text())['Receipt']
                if record_receipt(key,prev,cur):
                    exact_receipts.add((group,mode,name))
                exact_states += sum(not any(differences(x,y)) for x,y in zip(prev["States"],cur["States"]))
                if mode=='direct':
                    stem=name.removesuffix('.receipt.json');d=a.replay/group/'reports'
                    rep=json.loads((d/(stem+'.json')).read_text())
                    if len(rep['States'])!=6 or rep['RkRequirement']!=cur['RkRequirement'] or any(row['AutomaticCompliance'] or row['Eeb'] is None or row['MethodologyAdmission']=='NOT_PUBLISHED' for row in rep['States']):
                        discrepancies.append({**key,'status':'REPORT_CONTRACT_DIFFERENCE'})
                    if len(list(csv.DictReader((d/(stem+'-states.csv')).open())))<6 or len(list(csv.DictReader((d/(stem+'-requirements.csv')).open())))!=1:
                        discrepancies.append({**key,'status':'REPORT_CSV_ROSTER_DIFFERENCE'})
            except Exception as ex:
                discrepancies.append({**key,'status':'READ_OR_REPORT_ERROR','error':str(ex)})
physical=[]
national=[]
# Audit dependency layers, not alphabetical metric names. Heating and DHW
# are separate services coupled by recovery; a first observed difference
# is not proof of causal origin. Missing evidence is never treated as zero.
THERMAL_LAYERS=(
    ('USEFUL',),
    ('EMISSION_LOSS','DISTRIBUTION_LOSS','STORAGE_LOSS'),
    ('GENERATOR_USEFUL',),
    ('GENERATION_LOSS','ENVIRONMENTAL_YIELD','SOLAR_YIELD'),
    ('GENERATOR_FINAL','AUXILIARY'),
)
def first_thermal_divergence(stages,service,tolerance=1e-6):
    by_key={r['Stage']:r for r in stages}
    earlier_unavailable=[]
    for layer,suffixes in enumerate(THERMAL_LAYERS):
        keys=['SYS.'+service+'.'+suffix for suffix in suffixes]
        comparable=[by_key[k] for k in keys if k in by_key and by_key[k]['Delta'] is not None]
        unavailable=[k for k in keys if k not in by_key or by_key[k]['Delta'] is None]
        differing=[]
        for row in comparable:
            delta=row['Delta']
            if max(map(abs,delta))>tolerance:
                differing.append(dict(stage=row['Stage'],annual_delta_kwh=sum(delta),
                    max_monthly_delta_kwh=max(map(abs,delta)),
                    first_month=next(i+1 for i,d in enumerate(delta) if abs(d)>tolerance)))
        if differing:
            return dict(status='FIRST_OBSERVED_DIFFERENCE',layer=layer,
                differences=differing,earlier_unavailable=earlier_unavailable,
                same_layer_unavailable=unavailable)
        earlier_unavailable.extend(unavailable)
    return dict(status='NO_OBSERVED_DIFFERENCE',layer=None,differences=[],
        earlier_unavailable=earlier_unavailable,same_layer_unavailable=[])

def verify_first_thermal_divergence():
    def row(suffix,delta):
        return dict(Stage='SYS.HEATING.'+suffix,Delta=delta)
    zero=[0.0]*12
    # Annual cancellation must not mask a monthly deviation; an unavailable
    # upstream vector remains unavailable, not a passed zero comparison.
    a=first_thermal_divergence([row('USEFUL',None),row('GENERATOR_FINAL',[2.,-2.]+zero[2:])],'HEATING')
    assert a['layer']==4 and a['differences'][0]['annual_delta_kwh']==0
    assert a['differences'][0]['first_month']==1 and 'SYS.HEATING.USEFUL' in a['earlier_unavailable']
    b=first_thermal_divergence([row('GENERATION_LOSS',[1.]*12),row('USEFUL',[0.]*11+[1.])],'HEATING')
    assert b['layer']==0 and b['differences'][0]['first_month']==12
    c=first_thermal_divergence([row('USEFUL',zero)],'HEATING')
    assert c['status']=='NO_OBSERVED_DIFFERENCE' and c['earlier_unavailable']

verify_first_thermal_divergence()
def check_national(actual, expected, group, stem):
    run=actual['National']
    states=run['States']
    if run.get('FromCalculate') is not True or run['Route']!='Native' or len(states)!=6 or {s['Scenario'] for s in states}!={s['Scenario'] for s in expected['States']}:
        raise ValueError('Missing national state identities or comparison provider entered national execution')
    import math,re
    for s in states:
        s['OpenHeatingComponents']=sorted(set(re.findall(r':COMPONENT:([A-Za-z0-9_=]+)',s.get('Note') or '')))
        if s['SourceClosed'] and s['OpenHeatingComponents']:
            raise ValueError('National state admitted with a rejected thermal component')
        if s['Published']:
            if not (0<=s['Residual']<=1e-8) or len(s['Annual'])!=6 or not all(map(math.isfinite,s['Annual'])):
                raise ValueError('Invalid national carrier balance or annual indicator')
            s['Delta']=[a-b for a,b in zip(s['Annual'],s['Baseline'],strict=True)]
            s['EnergyParity']=all(abs(d)<=0.01 for d in s['Delta'][:5])
            rows=s['MonthlyServiceDeltas']
            if not rows or len({(r['Use'],r['Carrier'],r['IsExport']) for r in rows})!=len(rows):
                raise ValueError('Missing or duplicate monthly physical comparison keys')
            for row in rows:
                if any(len(row[k])!=12 or not all(map(math.isfinite,row[k])) for k in ('Current','Baseline','Delta')):
                    raise ValueError('Invalid monthly service comparison vector')
                if any(abs(a-b-d)>1e-8 for a,b,d in zip(row['Current'],row['Baseline'],row['Delta'])):
                    raise ValueError('Monthly service discrepancy arithmetic failed')
            stages=s['ThermalStageDeltas']
            if stages is None or len({r['Stage'] for r in stages})!=len(stages):
                raise ValueError('Missing or duplicate thermal component evidence')
            for row in stages:
                for k in ('Current','Baseline','Delta'):
                    if row[k] is not None and (len(row[k])!=12 or not all(map(math.isfinite,row[k]))):
                        raise ValueError('Invalid thermal stage vector')
                paired=row['Current'] is not None and row['Baseline'] is not None
                if paired!=(row['Delta'] is not None) or (paired and any(
                    abs(a-b-d)>1e-8 for a,b,d in zip(row['Current'],row['Baseline'],row['Delta']))):
                    raise ValueError('Thermal stage comparison must preserve unavailable source rows')
            final_stages={r['Stage']:r for r in stages if r['Stage'] in ('SYS.HEATING.GENERATOR_FINAL','SYS.DHW.GENERATOR_FINAL')}
            if len(final_stages)!=2 or any(r['Delta'] is None for r in final_stages.values()):
                raise ValueError('Missing settled generator service comparison')
            owner=s.get('ReferenceHeatingOwner') or ''
            if owner.startswith('B12I_REFERENCE_ONLY:') and s.get('StateFirstHeating'):
                if (owner!=s.get('ReferenceWaterOwner') or s['SourceClosed'] or
                    not s['StateFirstCoupledRecovery'] or s['RecoveryPasses']<2 or
                    not all(0<=s[k]<=1e-6 for k in ('RecoveryResidualKwh','HeatingResidualKwh'))):
                    raise ValueError('Absorption reference lost independent recovery or common generator ownership')
                water,=s['IndependentDhwPhysicalOperands']
                if (water['StorageUnitCount']!=1 or water['StorageMeanTemperatureCelsius']!=60 or
                    water['CirculationDistributionLengthPerSystemMetres']+water['CirculationRiserLengthPerSystemMetres']<=0):
                    raise ValueError('Absorption reference lost central circulating storage')
                current={r['Stage']:r['Current'] for r in stages}
                for service in ('SYS.HEATING.', 'SYS.DHW.'):
                    for inlet,fuel,ambient,loss in zip(*(current[service+k] for k in
                            ('GENERATOR_USEFUL','GENERATOR_FINAL','ENVIRONMENTAL_YIELD','GENERATION_LOSS')),strict=True):
                        if max(abs(fuel-.65*inlet),abs(ambient-.40*inlet),abs(fuel+ambient-inlet-loss))>1e-6:
                            raise ValueError('Absorption reference conversion or conservation failed')
            s['GeneratorSettlementMetrics']=True
            s['ComparableThermalStages']=sum(r['Delta'] is not None for r in stages)
            s['NativeThermalStages']=sum(r['Current'] is not None for r in stages)
            s['FirstObservedThermalDivergence']={service:first_thermal_divergence(stages,service)
                for service in ('HEATING','DHW')}
            # Diagnostic only: distinguish opposing component deltas from a
            # genuine aggregate loss discrepancy. Never use baseline in execution.
            loss_rows={r['Stage']:r for r in stages}
            s['DhwLossCancellationProbe']=None
            distribution=loss_rows.get('SYS.DHW.DISTRIBUTION_LOSS')
            storage=loss_rows.get('SYS.DHW.STORAGE_LOSS')
            if distribution and storage and distribution['Delta'] is not None and storage['Delta'] is not None:
                d,t=distribution['Delta'],storage['Delta']
                gross=sum(abs(x)+abs(y) for x,y in zip(d,t,strict=True))
                net=[x+y for x,y in zip(d,t,strict=True)]
                s['DhwLossCancellationProbe']=dict(
                    distribution_delta_kwh=d,storage_delta_kwh=t,
                    combined_delta_kwh=net,
                    gross_absolute_delta_kwh=gross,
                    combined_absolute_delta_kwh=sum(map(abs,net)),
                    cancellation_fraction=None if gross==0 else 1-sum(map(abs,net))/gross,
                    opposite_sign_months=[i+1 for i,(x,y) in enumerate(zip(d,t,strict=True)) if x*y<0],
                    interpretation='Component cancellation is evidence, not proof of misclassification or physical equivalence')
            if s['InstalledNetwork'] is not None:
                net=s['InstalledNetwork']
                if net['UsesLocalBranches']:
                    losses=[r for r in stages if r['Stage'] in ('SYS.HEATING.DISTRIBUTION_LOSS','SYS.DHW.DISTRIBUTION_LOSS')]
                    if len(losses)!=2 or any(r['Delta'] is None or max(map(abs,r['Delta']))>1e-7 for r in losses):
                        raise ValueError('Local pipe losses changed relative to validated service geometry')
                    s['LocalDistributionParity']=True
                if not math.isfinite(net['UnitWeight']) or net['UnitWeight']<=0 or any(
                    abs(a*net['UnitWeight']-b)>1e-8 for service in ('Heating','Dhw')
                    for a,b in zip(net['MeanUnit'+service],net[service],strict=True)):
                    raise ValueError('Annex D graph inlet scale failed')
            s['MaxMonthlyServiceDeltaKwh']=max(abs(v) for row in rows for v in row['Delta'])
            s['MonthlyServiceParity']=s['MaxMonthlyServiceDeltaKwh']<=1e-6
            if s.get('ConditionalCoolingCalendar') and (s['SourceClosed'] or not any(
                row['Use']=='Cooling' and not row['IsExport'] and sum(row['Current'])>0 for row in rows)):
                raise ValueError('Conditional cooling calendar has no positive cooling posting or was promoted to normative closure')
        elif not s['ServiceHolds'] or s['SourceClosed'] or s['Annual'] is not None or s['Residual'] is not None:
            raise ValueError('Unpublished national state claims results')
    if run['AllSixPublished']!=all(s['Published'] for s in states) or run['AllSixSourceClosed']!=all(s['SourceClosed'] for s in states):
        raise ValueError('National aggregate differs from state roster')
    national.append(dict(group=group,configuration=stem,**run))
for group in ('conventional','local','nwg'):
    baseline=a.baseline/group/'direct'
    folder=a.replay/group/'physical'
    names={f.name for f in baseline.glob('*.receipt.json')}
    for name in sorted(names|{f.name for f in folder.glob('*.receipt.json')}):
        stem=name.removesuffix('.receipt.json')
        key=dict(group=group,mode='physical',configuration=stem)
        try:
            expected=json.loads((baseline/name).read_text())['Receipt']
            actual=json.loads((folder/name).read_text())
            receipt=actual['Receipt']
            check_national(actual,expected,group,stem)
            balances=actual['CarrierResiduals']
            if actual['FinalServiceGraph'].get('Source')!='Calculate' or actual['FinalServiceGraph']['DispatchPathCount']<1:
                raise ValueError('Missing installed dispatch from live Calculate')
            if len(balances)!=6 or not all(0<=value<=1e-8 for value in balances.values()):
                raise ValueError('Missing or inconsistent physical carrier balance')
            if actual['WasCacheHit'] or actual['CatalogueInput'] or actual['HeatingRows']==0 or actual.get('UnmodifiedModelInput') is not True:
                raise ValueError('Missing unmodified physical model, physical heating definition, legacy input or cache hit')
            if actual.get('FinalAdapterHeatingParity') is not True or actual.get('FinalAdapterHeatingRows')!=actual['HeatingRows']:
                raise ValueError('Final numerical adapter did not release physical heating rows')
            if (actual['PhysicalSelection'] or actual['FuelCell']) and actual.get('GraphBindingStatus')!='FINAL_IMPORTED_PHYSICAL_HEATING_OWNER_VALIDATED':
                raise ValueError('Imported heating final numerical ownership missing')
            record_receipt(key,expected,receipt)
            for suffix in ('.json','-states.csv','-requirements.csv'):
                if (folder/'reports'/(stem+suffix)).read_bytes()!=(a.replay/group/'reports'/(stem+suffix)).read_bytes():
                    raise ValueError('Changed report '+suffix)
            physical.append({**key,**{k:v for k,v in actual.items() if k!='Receipt'},
                 'states':len(receipt['States']),'historical_family':receipt['Route']})
        except Exception as ex:
            discrepancies.append({**key,'status':'PHYSICAL_EXECUTION_ERROR','error':str(ex)})
national_states=[s for r in national for s in r['States']]
national_summary=dict(models=len(national),ordinary_calculate_models=sum(r["FromCalculate"] for r in national),requested=len(national_states),
    published=sum(s['Published'] for s in national_states),
    partial_models=sum(0<sum(s['Published'] for s in r['States'])<6 for r in national),
    fully_published_models=sum(r['AllSixPublished'] for r in national),
    held_states=sum(not s['Published'] for s in national_states),
    heating_component_holds=dict(sorted(Counter(component for s in national_states
        for component in s['OpenHeatingComponents']).items())),
    calculated_reference_plants=sum(bool(s['ReferenceHeatingOwner'] and s['ReferenceWaterOwner']) for s in national_states),
    fixed_rk_design_states=sum(s.get('FixedRkDesignRating',False) for s in national_states),
    reference_hp_capacity_design_states=sum(s.get('ReferenceHpCapacity') is not None for s in national_states),
    reference_hp_capacity_holds=sum(bool(s.get('ReferenceHpCapacityHold')) for s in national_states),
    reference_hp_capacity_executed_states=sum(bool(s.get('ReferenceHpCapacityExecuted')) for s in national_states),
    reference_hp_capacity_execution_holds=sum(bool(s.get('ReferenceHpCapacityExecutionHold')) for s in national_states),
    reference_hp_paired_capacity_states=sum(s.get('ReferenceHpPairedCapacityKw') is not None for s in national_states),
    reference_hp_pair_holds=sum(bool(s.get('ReferenceHpPairHold')) for s in national_states),
    mixed_space_hp_paired_capacity_states=sum(s.get('MixedSpaceHpPairedCapacityKw') is not None for s in national_states),
    mixed_space_hp_pair_holds=sum(bool(s.get('MixedSpaceHpPairHold')) for s in national_states),
    physical_nwg_reference_heating_states=sum(bool(s.get('PhysicalNwgReferenceHeating')) for s in national_states),
    residential_fan_calendar_states=sum(bool(s.get('ResidentialFanCalendar')) for s in national_states),
    solar_service_allocation_states=sum(bool((s['InstalledNetwork'] or s.get('InstalledSolarComparison') or {}).get('SolarAllocation')) for s in national_states),
    independent_solar_replacement_states=sum(bool(s.get('InstalledSolarComparison')) for s in national_states),
    shared_boiler_states=sum(bool(s['InstalledNetwork'] and s['InstalledNetwork']['BoilerCycles']) for s in national_states),
    # Continue exercising the displaced, tankless exchanger on the same
    # state in validation. Never count the reference cylinder as an exchanger.
    shared_secondary_exchanger_states=sum(bool((s['InstalledNetwork'] or {}).get('SharedSecondaryExchangerOwner')
        or s.get('InstalledProcessComparisonOwner')) for s in national_states),
    installed_process_comparisons=sum(bool(s.get('InstalledProcessComparisonOwner')) for s in national_states),
    local_distribution_parity=sum(bool(s.get('LocalDistributionParity')) for s in national_states),
    mixed_plant_attempts=sum(bool(s['MixedStatus']) for s in national_states),
    mixed_age_studies=sum(bool(s['AgeAlternatives']) and all(a['Rows'] for a in s['AgeAlternatives']) for s in national_states),
    mixed_service_selections=sum(bool(s['SelectedServices']) for s in national_states),
    independent_heating_attempts=sum(bool(s['SeparateHeating']) for s in national_states),
    local_operating_states=sum(bool((s['InstalledNetwork'] or {}).get('LocalHeatingDays')) for s in national_states),
    local_infrared_states=sum((s['InstalledNetwork'] or {}).get('LocalInfraredFactor') is not None for s in national_states),
    local_absorption_states=sum(bool((s['InstalledNetwork'] or {}).get('LocalCylinderBank')) for s in national_states),
    groundwater_runtime_states=sum(any(m['HeatPumpActualRuntimeHours'] is not None
        for m in ((s['InstalledNetwork'] or {}).get('LocalAuxiliaries') or [])) for s in national_states),
    independent_water_states=sum(s['InstalledNetwork'] is not None and s['InstalledNetwork']['WaterElectricity'] is not None for s in national_states),
    local_water_conversions=sum(r['LocalWater'] is not None for r in national),
    water_prebalances=sum(r['WaterDemand'] is not None and len(r['WaterDemand'])==len(r['WaterRecovery'])==12 for r in national),
    independent_water_dispatch_models=sum(r['IndependentWaterDispatchCount']>0 for r in national),
    independent_water_dispatch_receipts=sum(r['IndependentWaterDispatchCount'] for r in national),
    independent_water_heating_technologies=sorted({d['HeatingTechnology'] for r in national for d in r['IndependentWaterDispatch']}),
    state_first_heating_states=sum(bool(s['StateFirstHeating']) for s in national_states),
    state_first_natural_air_states=sum(bool(s['StateFirstNaturalAir']) for s in national_states),
    state_first_physical_auxiliary_authority_states=sum(bool(s['StateFirstPhysicalAuxiliaryAuthority']) for s in national_states),
    installed_coupled_states=sum(s['InstalledNetwork'] is not None for s in national_states),
    max_service_passes=max((s['InstalledNetwork']['Passes'] for s in national_states if s['InstalledNetwork']),default=0),
    max_service_residual_kwh=max((s['InstalledNetwork']['ServiceResidualKwh'] for s in national_states if s['InstalledNetwork']),default=0),
    max_recovery_residual_kwh=max((s['InstalledNetwork']['RecoveryResidualKwh'] for s in national_states if s['InstalledNetwork']),default=0),
    state_first_coupled_recovery_states=sum(bool(s['StateFirstCoupledRecovery']) for s in national_states),
    state_first_absorption_states=sum(s['AbsorptionProvision'] is not None for s in national_states),
    state_first_cooling_states=sum(bool(s['StateFirstCooling']) for s in national_states),
    state_first_pv_states=sum(bool(s['StateFirstPv']) for s in national_states),
    state_first_installed_renewables_excluded=sum(bool(s.get('InstalledRenewablesExcluded')) for s in national_states),
    state_first_mixed_services_states=sum(bool(s.get('MixedServicesPosted')) for s in national_states),
    mixed_water_recovery_owner_states=sum(bool(s.get('MixedWaterRecoveryOwner')) for s in national_states),
    mixed_space_recovery_handoffs=sum(bool(s.get('MixedSpaceSelectedRecoveryOwner')) for s in national_states),
    mixed_age_recovery_handoffs=sum(s.get('MixedAgeRecoveryHandoffs',0) for s in national_states),
    mixed_recovery_holds=sum(bool(s.get('MixedRecoveryHold')) for s in national_states),
    source_closed=sum(s['SourceClosed'] for s in national_states),
    stored_reference_states=sum(s.get('StoredReference') is not None for s in national_states),
    stored_reference_monthly_parity=sum(s.get('StoredReference') is not None and
        s.get('MonthlyServiceParity',False) for s in national_states),
    energy_parity=sum(s.get('EnergyParity',False) for s in national_states),
    monthly_service_comparisons=sum(s.get('MonthlyServiceDeltas') is not None for s in national_states),
    monthly_service_parity=sum(s.get('MonthlyServiceParity',False) for s in national_states),
    thermal_stage_evidence_states=sum(s.get('ThermalStageDeltas') is not None for s in national_states),
    generator_settlement_metric_states=sum(s.get('GeneratorSettlementMetrics',False) for s in national_states),
    comparable_thermal_stage_rows=sum(s.get('ComparableThermalStages',0) for s in national_states),
    native_thermal_stage_rows=sum(s.get('NativeThermalStages',0) for s in national_states),
    mean_unit_graph_states=sum(s.get('InstalledNetwork') is not None and s['InstalledNetwork']['UnitWeight']!=1 for s in national_states),
    physical_nwg_reference_cooling_states=sum(s.get('PhysicalNwgReferenceCooling',False) for s in national_states),
    conditional_cooling_calendar_states=sum(s.get('ConditionalCoolingCalendar',False) for s in national_states),
    conditional_site_actual_cooling_states=sum(s.get('ConditionalCoolingCalendar',False) and s['Scenario']==3 for s in national_states),
    max_monthly_service_delta_kwh=max((s.get('MaxMonthlyServiceDeltaKwh',0) for s in national_states),default=0),
    fully_closed_models=sum(r['AllSixSourceClosed'] and r['SourceSurfaceClosed'] is True and not r['Errors'] and not r['Failure'] for r in national))
# Check the national ledger at its own boundary even if thermal parity is open.
for use in ('Lighting', 'OperationalElectricity'):
    vectors = [(case['configuration'], state['Scenario'], row)
               for case in national for state in case['States'] if state['Published']
               for row in state['MonthlyServiceDeltas'] if row['Use'] == use and not row['IsExport']]
    coverage = Counter(scenario for _, scenario, _ in vectors)
    if any(coverage[i] < 6 for i in range(6)):
        discrepancies.append(dict(status='NWG_ELECTRICITY_COVERAGE', use=use, coverage=dict(coverage)))
    errors = 0
    for model, scenario, row in vectors:
        for month, delta in enumerate(row['Delta'], 1):
            if abs(delta) > 1e-6:
                errors += 1
                discrepancies.append(dict(status='NWG_ELECTRICITY_MISMATCH', configuration=model,
                    scenario=scenario, use=use, carrier=row['Carrier'], month=month,
                    baseline=row['Baseline'][month-1], current=row['Current'][month-1], delta=delta))
    print('NWG electricity', use, 'vectors', len(vectors), 'mismatched months', errors)
# State-identity regression lock from the supplied 2379fe74 / Actions 50393439693
# national receipt. Validation only: never used to materialize equipment or
# generate values. Masks are (published, annual parity, monthly parity), with
# bit i = independent scenario i. Aggregate counts alone could conceal swaps.
# Extended with recovered independent states from Actions 50618813362 and room DX comparison.
prior_state_masks = {
    ('conventional', '1--base'): (63, 63, 63),
    ('conventional', '10--base'): (63, 63, 63),
    ('conventional', '11--base'): (63, 27, 27),
    ('conventional', '12--base'): (63, 27, 27),
    ('conventional', '13--base'): (63, 63, 63),
    ('conventional', '14--base'): (63, 63, 63),
    ('conventional', '15--base'): (63, 63, 63),
    ('conventional', '16--base'): (63, 63, 63),
    ('conventional', '17--base'): (63, 63, 63),
    ('conventional', '18--base'): (36, 36, 36),
    ('conventional', '19--base'): (63, 63, 63),
    ('conventional', '2--base'): (63, 63, 63),
    ('conventional', '21--base'): (63, 63, 63),
    ('conventional', '22--base'): (63, 63, 63),
    ('conventional', '23--base'): (63, 63, 63),
    ('conventional', '24--base'): (36, 36, 36),
    ('conventional', '25--base'): (63, 63, 63),
    ('conventional', '27--base'): (63, 63, 63),
    ('conventional', '28--base'): (63, 63, 63),
    ('conventional', '29--base'): (63, 63, 63),
    ('conventional', '3--base'): (63, 63, 63),
    ('conventional', '30--base'): (63, 63, 63),
    ('conventional', '31--base'): (63, 63, 63),
    ('conventional', '4--base'): (63, 27, 27),
    ('conventional', '5--base'): (63, 63, 63),
    ('conventional', '6--base'): (63, 63, 63),
    ('conventional', '7--base'): (63, 63, 63),
    ('conventional', '9--base'): (63, 63, 63),
    ('local', '20--base'): (63, 63, 63),
    ('local', '26--base'): (63, 63, 63),
    ('local', '32--base'): (63, 63, 63),
    ('local', '33--base'): (36, 36, 36),
    ('local', '34--base'): (63, 63, 63),
    ('local', '35-monthly-conversion-factors--ap-monthly'): (63, 63, 63),
    ('local', '35-with-storage--base'): (63, 63, 63),
    ('local', '35-with-storage-and-solar-mandate--ap-pv'): (63, 63, 63),
    ('local', '35-without-storage--base'): (63, 63, 63),
    ('local', 'fuel-cell--full-physical'): (0, 0, 0),
    ('nwg', '36--ordinary-editor'): (63, 63, 63),
    ('nwg', '37--ordinary-editor'): (0, 0, 0),
    ('nwg', '40--ordinary-editor'): (63, 63, 63),
    ('nwg', '41--ordinary-editor'): (0, 0, 0),
    ('nwg', '42--ordinary-editor'): (63, 0, 0),
    ('nwg', '43--ordinary-editor'): (63, 0, 0),
}

def lost_prior_states(cases, required):
    actual = {}
    for case in cases:
        for state in case['States']:
            key = (case['group'],case['configuration'],state['Scenario'])
            if key in actual:
                raise ValueError('Duplicate national state identity')
            actual[key] = state
    for (group,configuration),masks in required.items():
        for scenario in range(6):
            state = actual.get((group,configuration,scenario),{})
            for metric,mask in zip(('Published','EnergyParity','MonthlyServiceParity'),masks):
                if mask & (1 << scenario) and state.get(metric) is not True:
                    yield dict(status='NATIONAL_STATE_REGRESSION',group=group,
                        configuration=configuration,scenario=scenario,metric=metric)

# A newly passing state may never compensate for a lost previously passed state.
_test_cases=[dict(group='control',configuration='swap',States=[
    dict(Scenario=0,Published=True,EnergyParity=False,MonthlyServiceParity=False),
    dict(Scenario=1,Published=True,EnergyParity=True,MonthlyServiceParity=True)])]
assert len(list(lost_prior_states(_test_cases,{('control','swap'):(3,1,1)}))) == 2
discrepancies.extend(lost_prior_states(national,prior_state_masks))

# Identity checks supplement the aggregate minima. All energy targets
# still come exclusively from the frozen validation receipts.
def required_states(roster):
    return {(case,i) for case,indices in roster.items() for i in indices}
qualified_before=required_states({'1--base': (0, 1, 2, 3, 4, 5),
    '10--base': (0, 1, 2, 3, 4, 5),
    '11--base': (0, 1, 3, 4, 5),
    '12--base': (0, 1, 3, 4, 5),
    '13--base': (0, 1, 2, 3, 4, 5),
    '14--base': (0, 1, 2, 3, 4, 5),
    '15--base': (0, 1, 2, 3, 4, 5),
    '16--base': (0, 1, 2, 3, 4, 5),
    '17--base': (0, 1, 2, 3, 4, 5),
    '18--base': (2, 5),
    '19--base': (0, 1, 2, 3, 4, 5),
    '2--base': (0, 1, 2, 3, 4, 5),
    '20--base': (0, 1, 2, 3, 4, 5),
    '21--base': (0, 1, 2, 3, 4, 5),
    '22--base': (0, 1, 2, 3, 4, 5),
    '23--base': (0, 1, 2, 3, 4, 5),
    '24--base': (2, 5),
    '25--base': (0, 1, 2, 3, 4, 5),
    '26--base': (0, 1, 2, 3, 4, 5),
    '27--base': (0, 1, 2, 3, 4, 5),
    '28--base': (0, 1, 2, 3, 4, 5),
    '29--base': (0, 1, 2, 3, 4, 5),
    '3--base': (0, 1, 2, 3, 4, 5),
    '30--base': (0, 1, 2, 3, 4, 5),
    '31--base': (0, 1, 2, 3, 4, 5),
    '32--base': (0, 1, 2, 3, 4, 5),
    '33--base': (2, 5),
    '34--base': (0, 1, 2, 3, 4, 5),
    '35-monthly-conversion-factors--ap-monthly': (0, 1, 2, 3, 4, 5),
    '35-with-storage--base': (0, 1, 2, 3, 4, 5),
    '35-with-storage-and-solar-mandate--ap-pv': (0, 1, 2, 3, 4, 5),
    '35-without-storage--base': (0, 1, 2, 3, 4, 5),
    '36--ordinary-editor': (0, 1, 2, 3, 4, 5),
    '4--base': (0, 1, 2, 3, 4, 5),
    '40--ordinary-editor': (0, 1, 2, 3, 4, 5),
    '5--base': (0, 1, 2, 3, 4, 5),
    '6--base': (0, 1, 2, 3, 4, 5),
    '7--base': (0, 1, 2, 3, 4, 5),
    '9--base': (0, 1, 2, 3, 4, 5)})
secondary_before=required_states({'10--base': (0, 1, 3, 4),
    '16--base': (0, 1, 3, 4),
    '22--base': (0, 1, 3, 4),
    '28--base': (0, 1, 3, 4),
    '3--base': (0, 1, 3, 4),
    '30--base': (0, 1, 3, 4),
    '31--base': (0, 1, 3, 4),
    '36--ordinary-editor': (0, 1, 3, 4),
    '40--ordinary-editor': (0, 1, 3, 4),
    '42--ordinary-editor': (0, 1, 2, 3, 4, 5),
    '43--ordinary-editor': (0, 1, 3, 4),
    '7--base': (0, 1, 3, 4)})
qualified_now=set()
secondary_now=set()
for case in national:
    for state in case['States']:
        key=(case['configuration'],state['Scenario'])
        if state['Published'] and state['EnergyParity'] and state['MonthlyServiceParity']:
            qualified_now.add(key)
        installed=(state['InstalledNetwork'] or {}).get('SharedSecondaryExchangerOwner')
        comparison=state.get('InstalledProcessComparisonOwner')
        if installed and comparison:
            discrepancies.append(dict(status='DOUBLE_EXCHANGER_OWNER',identity=key))
        if installed or (comparison and state['StateFirstHeating'] and state['StateFirstCooling']):
            secondary_now.add(key)
for key in sorted(qualified_before-qualified_now):
    discrepancies.append(dict(status='PRIOR_NUMERICAL_STATE_LOST',identity=key))
for key in sorted(secondary_before-secondary_now):
    discrepancies.append(dict(status='PRIOR_EXCHANGER_EXECUTION_LOST',identity=key))

# A successful historical replay must never conceal a loss of ordinary execution.
for metric, minimum in dict(published=234,energy_parity=216,monthly_service_parity=216,
        local_operating_states=40,local_infrared_states=16,local_absorption_states=8,groundwater_runtime_states=4,
        physical_nwg_reference_heating_states=12,reference_hp_capacity_executed_states=18,
        reference_hp_paired_capacity_states=18,mixed_space_hp_paired_capacity_states=2,
        stored_reference_states=56,stored_reference_monthly_parity=46,
        shared_boiler_states=56,shared_secondary_exchanger_states=50,solar_service_allocation_states=6,independent_solar_replacement_states=2).items():
    if national_summary[metric]<minimum:
        discrepancies.append(dict(status='NATIONAL_REGRESSION',metric=metric,minimum=minimum,actual=national_summary[metric]))
for case in national:
    for state in case['States']:
        # A service can regress even while other services keep the state divergent.
        if state['Published']:
            for row in state['MonthlyServiceDeltas']:
                if row['Use']=='Humidification' and max(map(abs,row['Delta']))>1e-6:
                    discrepancies.append(dict(status='HUMIDIFICATION_CALENDAR_REGRESSION',
                        configuration=case['configuration'],scenario=state['Scenario'],delta=row['Delta']))
            if case['group']=='local' and state.get('ReferenceHpCapacityExecuted'):
                stages={x['Stage']:x['Delta'] for x in state['ThermalStageDeltas']}
                for stage in ('SYS.HEATING.USEFUL','SYS.HEATING.GENERATOR_USEFUL','SYS.DHW.GENERATOR_USEFUL'):
                    delta=stages.get(stage)
                    if not delta or max(map(abs,delta))>1e-6:
                        discrepancies.append(dict(status='HP_REFERENCE_HEATING_BALANCE_REGRESSION',
                            configuration=case['configuration'],scenario=state['Scenario'],stage=stage,delta=delta))
        if state['Published'] and any(row['Use']=='Lighting' for row in state['MonthlyServiceDeltas']):
            for row in state['MonthlyServiceDeltas']:
                if row['Use']=='Ventilation' and not row['IsExport'] and max(map(abs,row['Delta']))>1e-6:
                    discrepancies.append(dict(status='NWG_FAN_REGRESSION', configuration=case['configuration'],
                        scenario=state['Scenario'], carrier=row['Carrier'], delta=row['Delta']))
        network=state.get('InstalledNetwork') or {}
        if network.get('BoilerCycles'):
            for row in state['MonthlyServiceDeltas']:
                if row['Use'] in ('SpaceHeating','DomesticHotWater','HeatingAuxiliary') and (
                    len(row['Current'])!=12 or len(row['Baseline'])!=12 or
                    not all(abs(v-b)<=1e-7 for v,b in zip(row['Current'],row['Baseline']))):
                    discrepancies.append(dict(status='BOILER_SERVICE_REGRESSION',configuration=case['configuration'],
                        scenario=state['Scenario'],service=row['Use']))
        comparison=state.get('InstalledSolarComparison')
        if comparison:
            if network or not state['StateFirstHeating'] or not state['StateFirstCoupledRecovery'] or not state['InstalledRenewablesExcluded']:
                discrepancies.append(dict(status='SOLAR_REFERENCE_OWNERSHIP',configuration=case['configuration'],scenario=state['Scenario']))
            network=comparison
        if network.get('SolarAllocation') and (len(network.get('SolarAuxiliary') or [])!=12 or
            any(abs(m['ResidualKwh'])>1e-8 or min(m['HeatingKwh'],m['WaterKwh'],m['TotalKwh'])<0
                for m in network['SolarAuxiliary'])):
            discrepancies.append(dict(status='SOLAR_AUXILIARY_BALANCE',configuration=case['configuration'],scenario=state['Scenario']))
        for month in network.get('SolarAllocation') or []:
            if state['SourceClosed'] or abs(month['ResidualKwh'])>1e-8 or any(month[k]<0 for k in
                ('RuntimeHours','GrossKwh','PipeLossKwh','RecoverablePipeKwh','AvailableKwh','HeatingNeedKwh',
                 'WaterNeedKwh','HeatingKwh','WaterKwh','UnusedKwh')):
                discrepancies.append(dict(status='SOLAR_SERVICE_BALANCE',configuration=case['configuration'],
                    scenario=state['Scenario'],month=month['Month']))
        for month in network.get('SolarBackup') or []:
            if month['DisplacedHotReadinessKwh'] is not None and (state['SourceClosed'] or
                not month['DeliveredSolarKwh']>0 or not month['DisplacedCalendarCyclingKwh']>=0 or not month['DisplacedHotReadinessKwh']>=0 or
                any(month[k]!=0 for k in ('RequiredHeatingKilowattHours','RequiredDhwKilowattHours',
                    'RuntimeHours','StandbyHours','AvailableHours','BoilerOrHeatExchangerLossKilowattHours',
                    'CombinedCyclingLossKilowattHours'))):
                discrepancies.append(dict(status='SOLAR_BACKUP_BOUNDARY',configuration=case['configuration'],
                    scenario=state['Scenario'],month=month['Month']))
# Independently materialized age hypotheses must share a boiler, a tank,
# a design and selected thermal loads. Only the space auxiliary can vary.
# A comparison can retain an open statutory attribution while still
# requiring both selected services to reach the ordinary monthly ledger.
mixed_keys={(case['configuration'],s['Scenario']) for case in national for s in case['States']
            if s.get('MixedServicesPosted') and s['Published'] and s.get('MixedWaterRecoveryOwner')
            and s.get('MixedSpaceTank') and s.get('MixedWaterTank')
            and s['MixedSpaceTank']!=s['MixedWaterTank']}
for key in ('4--base','11--base','12--base','32--base'):
    for scenario in (2,5):
        if (key,scenario) not in mixed_keys:
            discrepancies.append(dict(status='MIXED_SERVICE_PUBLICATION',configuration=key,scenario=scenario))
paired_designs=0
for case in national:
    designs=[]
    for state in case['States']:
        trials=state.get('AgeAlternatives') or []
        if not trials or not all(t['Rows'] for t in trials):
            continue
        def equipment(t):
            return tuple(t[k] for k in ('HeatingRatingKw','DhwRatingKw','CombinedRatingKw',
                'ActualHeatingBufferLitres','ActualStorageLitres'))
        first=trials[0]
        if len(trials)!=2 or any(equipment(t)!=equipment(first) or
                t['HeatingOwner']!=first['HeatingOwner'] or t['HeatingTank']!=first['HeatingTank'] or
                any(t['Rows'][i]!=first['Rows'][i] for i in (0,1,3)) for t in trials):
            discrepancies.append(dict(status='MIXED_PLANT_AGE_OWNERSHIP',configuration=case['configuration'],
                scenario=state['Scenario']))
        designs.append((equipment(first),all(t['FixedRkDesignRating'] for t in trials)))
    if len(designs)==2:
        if designs[0][0]!=designs[1][0] or sum(fixed for _,fixed in designs)!=1:
            discrepancies.append(dict(status='MIXED_PLANT_DESIGN_DRIFT',configuration=case['configuration']))
        else:
            paired_designs+=1
national_summary['paired_mixed_conventional_designs']=paired_designs
national_summary['qualified']=(national_summary['fully_closed_models']==44 and
    national_summary['energy_parity']==264 and national_summary['monthly_service_parity']==264)
(a.output/'44-case-national.json').write_text(json.dumps(dict(summary=national_summary,
    indicators=['HEB','EEB','PEB','PEBnr','PEBr','CO2eq'],cases=national),indent=2,allow_nan=False)+'\n')
print('National monthly execution',national_summary)
# Compact actionable evidence for the exact checkout; all 264 identities
# retained, including held states. Do not change any qualification gate.
first_divergence_rows=[]
for case in national:
    for state in case['States']:
        first_divergence_rows.append(dict(group=case['group'],configuration=case['configuration'],
            scenario=state['Scenario'],published=state['Published'],
            holds=state['ServiceHolds'],annual_parity=state.get('EnergyParity'),
            monthly_parity=state.get('MonthlyServiceParity'),
            design_denominator_kwh=state.get('AllowableDesignDenominatorKwh'),
            historical_design_denominator_kwh=state.get('HistoricalAllowableDesignDenominatorKwh'),
            thermal=state.get('FirstObservedThermalDivergence')))
first_counts=Counter()
useful_heating_deltas=Counter()
for row in first_divergence_rows:
    if not row['published']:
        first_counts['HELD']+=1
        continue
    for service,diagnostic in row['thermal'].items():
        if diagnostic['differences']:
            for difference in diagnostic['differences']:
                first_counts[difference['stage']]+=1
                if difference['stage']=='SYS.HEATING.USEFUL':
                    useful_heating_deltas[(row['scenario'],round(difference['annual_delta_kwh'],3))]+=1
        else:
            first_counts[service+'.NO_OBSERVED_DIFFERENCE']+=1
useful_groups=[dict(scenario=scenario,annual_delta_kwh=delta,states=count)
    for (scenario,delta),count in sorted(useful_heating_deltas.items())]
(a.output/'44-case-first-divergence.json').write_text(json.dumps(dict(
    scope='Observed monthly thermal comparison; coupled dependency layers are not causal proof',
    tolerance_kwh=1e-6,counts=dict(sorted(first_counts.items())),
    useful_heating_delta_groups=useful_groups,states=first_divergence_rows),
    indent=2,allow_nan=False)+'\n')
print('FIRST OBSERVED THERMAL DIVERGENCE',dict(sorted(first_counts.items())))
print('USEFUL HEATING FIRST DIFFERENCE GROUPS',useful_groups)

(a.output/'44-case-physical.json').write_text(json.dumps(physical,indent=2)+'\n')
blocking_findings = [f for f in discrepancies if f.get('blocking_count', 1)]
material_states = [s for s in national_states if s['Published'] and
                   (s.get('MonthlyServiceParity') is not True or s.get('EnergyParity') is not True)]
(a.output/'44-case-failure-matrix.json').write_text(json.dumps({'status':'FAIL' if blocking_findings or material_states else 'PASS','findings':discrepancies,
    'blockingReceiptAndInvariantFindings':len(blocking_findings),'publishedStatesOutsideHistoricalCriteria':len(material_states)},indent=2)+'\n')
if discrepancies:print('Historical discrepancies:',len(discrepancies),file=sys.stderr)
# Exact oracle remains mandatory via the accumulated discrepancy gate below.
# Continue downstream contract checks even when receipt equality fails.
for group in ('conventional','local','nwg'):
    for mode in ('receipts','direct'):
        old={f.name:f for f in (a.baseline/group/mode).glob('*.receipt.json')};new={f.name:f for f in (a.replay/group/mode).glob('*.receipt.json')};assert old and old.keys()==new.keys()
        for name,f in sorted(new.items()):
            prev=json.loads(old[name].read_text())['Receipt'];cur=json.loads(f.read_text())['Receipt'];receipt_exact=(group,mode,name) in exact_receipts;assert cur['AllSixPublished'] and len(cur['States'])==6 and cur['RkRequirement'] is not None
            state_records+=6
            if mode!='direct':continue
            stem=name.removesuffix('.receipt.json');d=a.replay/group/'reports';rep=json.loads((d/(stem+'.json')).read_text());assert len(rep['States'])==6 and rep['RkRequirement']==cur['RkRequirement'];assert len(list(csv.DictReader((d/(stem+'-states.csv')).open())))>=6;assert len(list(csv.DictReader((d/(stem+'-requirements.csv')).open())))==1
            for row in rep['States']:
                assert not row['AutomaticCompliance'] and row['Eeb'] is not None and row['MethodologyAdmission']!='NOT_PUBLISHED'
                report_states+=1;categories[row['MethodologyAdmission']]+=1
            route=cur.get('Route')
            assert isinstance(route,str) and route,(group,stem,'missing runtime route')
            routes[route]+=1
            closed=sum(s.get('SourceClosed') is True for s in cur['States'])
            closed_states+=closed
            route_rows.append({'configuration':stem,'group':group,'route':route,
                'published_states':len(cur['States']),'source_closed_states':closed,
                'states':[{'scenario':s['Scenario'],'status':s['Status'],
                    'methodology':s.get('MethodologyAdmission'),'plant_authority':s.get('PlantAuthority'),
                    'source_closed':s.get('SourceClosed',False),'holds':s.get('Holds',[])} for s in cur['States']]})
            rows.append({'configuration':stem,'group':group,'published_states':6,'report_states':6,'receipt_exact':receipt_exact,'requirement_boundary':True,'managed_equipment_chunk_roundtrip':'PASS' if group!='nwg' else 'NOT_RUN','native_manual_ui':'NOT_RUN','native_populated_document':'NOT_RUN','report_path':f'{group}/reports/{stem}-states.csv'})
assert len(rows)==44 and state_records==528 and report_states==264
assert categories=={'COMPARATIVE_METHOD_RESULT':241,'HISTORICALLY_VALIDATED_ACCOUNTING':2,'ENGINEERING_SITE_SIZING_EXTENSION':9,'EQUIPMENT_ENERGY_WITH_SHORTFALL':6,'DECLARED_PHYSICAL_ENGINEERING':6}
a.output.mkdir(parents=True,exist_ok=True)
with (a.output/'44-case-component-chain.csv').open('w',newline='') as f:w=csv.DictWriter(f,fieldnames=rows[0]);w.writeheader();w.writerows(rows)
result={'monthly_carrier_checks':sum(12*len(r['CarrierResiduals']) for r in physical),
        'max_carrier_residual_kwh':max(max(r['CarrierResiduals'].values()) for r in physical),'fresh_physical_cases':len(physical),'fresh_physical_states':sum(r['states'] for r in physical),'managed_configurations':44,'exact_full_receipts':len(exact_receipts),'exact_state_records_both_paths':exact_states,'direct_report_states':report_states,'direct_report_annual_indicator_comparisons':report_states*6,'rk_requirement_exports':44,'equipment_chunk_roundtrips':38,'methodology_admission':dict(categories),'native_original_cases':0,'native_manual_ui':'NOT_RUN','statutory_source_closed_states':closed_states}
(a.output/'managed-comparison.json').write_text(json.dumps(result,indent=2)+'\n')
# Distinguish typed external owners from graph-authored service rows.
# The adapter can validate an external owner even when it does not own its
# numerical inputs. Neither presence nor row counts prove numerical dispatch.
physical_by_key={(r['group'],r['configuration']):r for r in physical}
for row in route_rows:
    witness=physical_by_key.get((row['group'],row['configuration']))
    if witness is None:
        row['physical_evidence_missing']=True
        continue
    row['final_service_graph']=witness['FinalServiceGraph']
    row['ordinary_route']=witness['National']['Route']
    row['ordinary_published_states']=sum(s['Published'] for s in witness['National']['States'])
    row['input_ownership']={
        'adapter_present':witness.get('CanonicalAdapterPresent',False),
        'binding_status':witness.get('GraphBindingStatus'),
        'graph_heating_rows':witness.get('GraphHeatingRows'),
        'final_adapter_heating_rows':witness.get('FinalAdapterHeatingRows'),
        'final_adapter_heating_parity':witness.get('FinalAdapterHeatingParity'),
        'graph_air_rows':witness.get('GraphAirRows'),
        'graph_cooling_rows':witness.get('GraphCoolingRows'),
        'final_heating_rows':witness['HeatingRows'],
        'final_air_rows':witness['AirRows'],
        'final_cooling_rows':witness['CoolingRows'],
        'external_physical_heating':witness['PhysicalSelection'],
        'external_fuel_cell':witness['FuelCell']}
# The existing fixtures are comparative witnesses. Do not equate exact
# replay with canonical qualification or native host execution.
census={'national':national_summary,'configuration_count':len(route_rows),'published_states':report_states,
    'source_closed_states':closed_states,'routes':dict(routes),
    'unmodified_model_cases':sum(r.get('UnmodifiedModelInput') is True for r in physical),
    'canonical_adapter_cases':sum(r.get('CanonicalAdapterPresent') is True for r in physical),
    'final_adapter_heating_parity_cases':sum(r.get('FinalAdapterHeatingParity') is True for r in physical),
    'imported_heating_final_binding_cases':sum(r.get('GraphBindingStatus')=='FINAL_IMPORTED_PHYSICAL_HEATING_OWNER_VALIDATED' for r in physical),
    'external_physical_heating_cases':sum(r['PhysicalSelection'] for r in physical),
    'external_fuel_cell_cases':sum(r['FuelCell'] for r in physical),
    'graph_heating_row_count_cases':sum(r.get('GraphHeatingRows')==r['HeatingRows'] and not r['PhysicalSelection'] and not r['FuelCell'] for r in physical),
    'canonical_qualification':'NOT_ESTABLISHED_BY_HISTORICAL_REPLAY',
    'historical_inlet_cases':sum(bool(r['FinalServiceGraph']['ConnectedInlets']) for r in physical),
    'ordinary_inlet_cases':sum(bool(r['FinalServiceGraph']['NationalInlets']) for r in physical),
    'ordinary_routes':dict(Counter(r['Route'] for r in national)),
    'ordinary_inlet_families':dict(Counter(r['historical_family'] for r in physical if r['FinalServiceGraph']['NationalInlets'])),
    'runtime_graph_cases':sum(r['FinalServiceGraph']['Source']=='Calculate' for r in physical),
    'bound_dispatch_paths':sum(r['FinalServiceGraph']['DispatchPathCount'] for r in physical),
    'valid_final_graph_projections':sum(r['FinalServiceGraph']['IsValid'] for r in physical),
    'cases_with_shared_heating_dhw_generator':sum(r['FinalServiceGraph']['SharedHeatingDhw'] for r in physical),
    'cases_with_complete_dhw_service_paths':sum(r['FinalServiceGraph']['CompleteDhwPaths']>0 for r in physical),
    'cases_with_unconnected_generator_outputs':sum(any(g['ConnectedOutputs']==0 for g in r['FinalServiceGraph']['Generators']) for r in physical),
    'native_rhino':'NOT_RUN','cases':route_rows}
(a.output/'44-case-route-census.json').write_text(json.dumps(census,indent=2)+'\n')
kinds=Counter()
physical_kinds=Counter()
for finding in discrepancies:
    (physical_kinds if finding.get('mode')=='physical' else kinds).update(finding.get('difference_kinds',{}))
qualification=dict(exactReceipts=len(exact_receipts),exactStates=exact_states,
    differenceKinds=dict(kinds), physicalReceiptKinds=dict(physical_kinds), published=sum(bool(s['Published']) for s in national_states),
    monthlyEquivalent=sum(s.get('MonthlyServiceParity') is True for s in national_states),
    annualEquivalent=sum(s.get('EnergyParity') is True for s in national_states),
    sourceClosed=sum(s.get('SourceClosed') is True for s in national_states))
(a.output/'receipt-qualification.json').write_text(json.dumps(qualification,indent=2,allow_nan=False))
(a.output/'receipt-leaf-differences.json').write_text(json.dumps(receipt_leaves,indent=2,allow_nan=False)+'\n')
print(json.dumps(qualification))
print(json.dumps(result,indent=2))
if blocking_findings or material_states or len(national_states)!=264 or len(physical)!=44 or sum(r['states'] for r in physical)!=264:
    raise RuntimeError(f"Scientific replay failed: {len(blocking_findings)} receipt or invariant findings, {len(material_states)} published states outside historical criteria")
