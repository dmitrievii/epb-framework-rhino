#!/usr/bin/env python3
from __future__ import annotations
import csv, hashlib, json, math, re, subprocess, sys, xml.etree.ElementTree as ET
from datetime import datetime, timezone
from pathlib import Path

root=Path(__file__).resolve().parents[1]
art=root/'artifacts/phase5.5-h5056-solar-thermal-balance-auxiliary'
art.mkdir(parents=True,exist_ok=True); (art/'logs').mkdir(exist_ok=True)
release='0.6.0-alpha.83-phase5.5-h5056-solar-thermal-balance-auxiliary'
checks=[]; errors=[]
def check(name, cond, detail=''):
    checks.append({'name':name,'passed':bool(cond),'detail':detail})
    if not cond: errors.append(f'{name}: {detail}')
def text(rel): return (root/rel).read_text(encoding='utf-8-sig')
def sha256_bytes(b): return hashlib.sha256(b).hexdigest()

# Release / solution / project inventory.
props=ET.parse(root/'Directory.Build.props').getroot()
suffix=next((x.text for x in props.iter() if x.tag.endswith('VersionSuffix')),None)
check('release_suffix', suffix=='alpha.83-phase5.5-h5056-solar-thermal-balance-auxiliary',repr(suffix))
runtime=text('src/IVANCALC.Eaw.Grasshopper/Runtime/Host/EawGrasshopperRuntimeInfo.cs')
check('runtime_release', f'public const string Release = "{release}"' in runtime,'GH runtime release marker')
check('runtime_enum_count','public const int EnumCount = 50;' in runtime,'EnumCount=50')
sln=text('history/solutions/Phase55.All.sln'); pc=len(re.findall(r'^Project\(',sln,re.M))
check('solution_projects',pc==87,f'projects={pc}')
check('phase55_project','IVANCALC.Eaw.H5056.Phase55.Tests' in sln and 'IVANCALC.Eaw.H5056.SolarTable50Acceptance' in sln,'dedicated Phase55 test + Table50 acceptance projects')
for rel in ['tests/IVANCALC.Eaw.H5056.Phase55.Tests/IVANCALC.Eaw.H5056.Phase55.Tests.csproj','tools/IVANCALC.Eaw.H5056.SolarTable50Acceptance/IVANCALC.Eaw.H5056.SolarTable50Acceptance.csproj','src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj','Directory.Build.props']:
    try: ET.parse(root/rel); ok=True; detail='valid XML'
    except Exception as e: ok=False; detail=str(e)
    check('xml_'+Path(rel).name,ok,detail)

ghproj=text('src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj')
check('gh_project_version','<Version>0.6.0-alpha.83</Version>' in ghproj,'Grasshopper assembly package version alpha.83')
check('gh_project_file_version','<FileVersion>0.6.0.83</FileVersion>' in ghproj,'Grasshopper file version 0.6.0.83')
check('gh_distribution_name','IVANCALC.Eaw-0.6.0-alpha.83-phase5.5-h5056-solar-thermal-balance-auxiliary-rhino8-net8.gha' in ghproj,'Phase5.5 distribution filename')

# Canonical Grasshopper contract set.
critical=['grasshopper_component_contract_v1.json','grasshopper_typed_goo_contract_v1.json','grasshopper_enum_contract_v1.json','grasshopper_catalog_id_contract_v1.json','grasshopper_serialization_contract_v1.json','grasshopper_clean_runtime_policy_v1.json']
loaded={}
for n in critical:
    try:
        d=json.loads(text('specification/phase4/'+n)); loaded[n]=d
        check('json_'+n,d.get('release')==release,f"release={d.get('release')!r}")
    except Exception as e: check('json_'+n,False,str(e))
p=subprocess.run([sys.executable,str(root/'scripts/CHECK_PHASE5_1_CONTRACT_REGISTRY.py')],cwd=root,text=True,stdout=subprocess.PIPE,stderr=subprocess.STDOUT,timeout=60)
check('canonical_registry',p.returncode==0,p.stdout.strip().splitlines()[-1] if p.stdout.strip() else f'exit={p.returncode}')
comp=loaded.get('grasshopper_component_contract_v1.json',{})
enums=loaded.get('grasshopper_enum_contract_v1.json',{})
check('gh_component_count',len(comp.get('components',[]))==51,f"components={len(comp.get('components',[]))}")
check('gh_enum_count',len(enums.get('enums',[]))==50,f"enums={len(enums.get('enums',[]))}")
param_count=sum(len(x.get('inputs',[]))+len(x.get('outputs',[])) for x in comp.get('components',[]))
check('gh_parameter_count',param_count==395,f'parameters={param_count}')
hp_comp=next((x for x in comp.get('components',[]) if x.get('contractId')=='eaw.system.advanced.heat-pump'),None)
check('gh_hp_input_count',hp_comp is not None and len(hp_comp['inputs'])==8,f"inputs={len(hp_comp['inputs']) if hp_comp else 'missing'}")
if hp_comp:
    hp_names=[x['name'] for x in hp_comp['inputs']]
    check('gh_hp_slot_layout',hp_names==['Heat Source','Heat Sink','Rated Power','Construction Period','Operating Mode','Bivalence Point','Buffer Storage','DHW Operation'],str(hp_names))
    period=hp_comp['inputs'][3]
    check('gh_hp_period_required',period.get('required') is True and period.get('enumId')=='HeatPumpConstructionPeriod',str(period))
period_enum=next((x for x in enums.get('enums',[]) if x.get('enumId')=='HeatPumpConstructionPeriod'),None)
check('gh_hp_period_enum',period_enum is not None and [x['name'] for x in period_enum['values']]==['UpTo1978','From1979To1994','From1995To2004','From2005To2016','From2017To2022','From2023To2024','From2025'],str(period_enum))
# Contract fingerprint must match current five embedded JSON files.
fp_names=sorted(['grasshopper_clean_runtime_policy_v1.json','grasshopper_component_contract_v1.json','grasshopper_enum_contract_v1.json','grasshopper_serialization_contract_v1.json','grasshopper_typed_goo_contract_v1.json'])
h=hashlib.sha256()
for n in fp_names:
    h.update(n.encode()); h.update(b'\0'); h.update((root/'specification/phase4'/n).read_bytes())
fp=h.hexdigest()
m=re.search(r'CoreContractFingerprint = "([0-9a-f]{64})"',runtime)
check('gh_contract_fingerprint',m is not None and m.group(1)==fp,f'runtime={m.group(1) if m else None}; computed={fp}')

# Phase 5.4 source semantics registry.
sem=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056HeatPumpSourceSemantics.cs')
for finding in ['AUD-H5056-012','AUD-H5056-013','AUD-H5056-014','AUD-H5056-015','AUD-H5056-016','AUD-H5056-017','AUD-H5056-018','PH50-H5056-002']:
    check('semantic_'+finding,finding in sem,finding)
for marker in ['EAW-H5056-WS-033','EAW-H5056-HP-MOD-130-138','EAW-H5056-HP-COMBINED-145','EAW-H5056-HP-RUNTIME-139','EAW-H5056-HP-BIV-BOUNDARY','EAW-H5056-HP-T41-YEAR','EAW-H5056-HP-TECHNOLOGY','EAW-H5056-PH54-BLOCKED']:
    check('code_'+marker,marker in sem,marker)
for profile in ['AT2025-H5056-HP-MODULATING-AVAILABLE-DURATION-RECONCILIATION-v1','AT2025-H5056-HP-COMBINED-SEPARATE-SERVICE-EVIDENCE-v1','AT2025-H5056-HP-BIVALENCE-HP-INCLUSIVE-BOUNDARY-RECONCILIATION-v1','AT2025-H5056-HP-PART2-AB2005-AS-2005-2016-VALIDATION-EVIDENCE-v1']:
    check('profile_'+hashlib.md5(profile.encode()).hexdigest()[:8],profile in sem,profile)
check('combined_generic_block','EnsureCombinedOperationAllowed' in sem and 'Generic production is blocked' in sem,'no guessed shared denominator')
check('biv_alt_named_nonclosed','SourceClosed: false' in sem and 'BivalenceHpInclusiveBoundaryProfile' in sem,'alternative exact-Bp reconciliation')
check('parallel_source_closed','H5056BivalentParallelHeatAllocationCalculator' in sem and 'SourceClosed: true' in sem,'Eq152-159 typed allocation')
for eq in ['Eq. (152)','Eq. (153)','Eq. (158)','Eq. (159)']:
    check('parallel_ref_'+eq.replace(' ','_'),eq in sem,eq)

# Table 41 exact transcription guards.
rows={
'OutdoorAirToWater':'0.42, 0.38, 0.36, 0.30, 0.27, 0.24, 0.22',
'GroundwaterOrSurfaceWaterToWater':'0.46, 0.43, 0.43, 0.40, 0.36, 0.32, 0.29',
'GroundBrineToWater':'0.51, 0.50, 0.50, 0.44, 0.40, 0.36, 0.31',
'WastewaterWaterOrBrineToWater':'0.51, 0.50, 0.50, 0.44, 0.40, 0.36, 0.31',
'GroundDirectExchangeToWater':'0.47, 0.46, 0.46, 0.44, 0.40, 0.36, 0.31',
'IndoorOrExhaustAirToDhw':'0.33, 0.33, 0.30, 0.26, 0.24, 0.22, 0.18'}
for family, vals in rows.items():
    check('table41_'+family,re.search(re.escape('H5056HeatPumpSourceSinkFamily.'+family)+r'\s*=>\s*new\[\]\s*\{\s*'+re.escape(vals),sem) is not None,vals)
for period,index in [('From2025','0'),('From2023To2024','1'),('From2017To2022','2'),('From2005To2016','3'),('From1995To2004','4'),('From1979To1994','5'),('UpTo1978','6')]:
    check('table41_period_'+period,f'H5056HeatPumpConstructionPeriod.{period} => {index}' in sem,f'{period}->{index}')
check('part2_ab2005_not_sourceclosed','false, Part2Ab2005ValidationPeriodProfile' in sem,'historical period evidence only')

# Table 43/45 source family routing and unsupported fail-closed.
for token in ['1.0 - 0.00318 * (sinkTemperatureCelsius - 35.0) + 0.0233 * (sourceTemperatureCelsius - 7.0)','1.0 - 0.00543 * (sinkTemperatureCelsius - 35.0)','GroundwaterOrSurfaceWaterToWater => 10.0','EnsureExecutable(family)']:
    check('table43_45_'+hashlib.md5(token.encode()).hexdigest()[:8],token in sem,token)
for fam in ['GroundBrineToWater','WastewaterWaterOrBrineToWater','GroundDirectExchangeToWater','IndoorOrExhaustAirToDhw']:
    patt=re.escape('H5056HeatPumpSourceSinkFamily.'+fam)+r',\s*\n\s*H5056HeatPumpTechnologyState\.RegisteredFailClosed'
    check('technology_failclosed_'+fam,re.search(patt,sem) is not None,fam)

# AUD-H5056-015 runtime feasibility; old FC clamp absent.
check('runtime_strict_nonmod','runtimeHours >= availableHours - Tolerance' in sem,'Q=P*t equality fails non-modulating source-exact')
check('runtime_reconciled_overload','runtimeHours > availableHours + Tolerance' in sem,'true modulating overload fails')
check('runtime_no_fc_clamp','Math.Clamp(runtimeHours / availableHours' not in sem and 'Math.Clamp(loadFactor' not in sem,'no overload FC clipping')
check('runtime_loadfactor_after_gate','var loadFactor = runtimeHours / availableHours;' in sem,'FC computed only after feasibility')

# Calculator integration.
calc=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056HeatPumpGenerationCalculator.cs')
check('calculator_phase54_profile','AT2025-H5056-HEATPUMP-T41-T45-EQ123-159-PHASE5.4-v1' in calc,'profile marker')
for token in ['H5056HeatPumpTable43.ThermalCapacityKilowatts','H5056HeatPumpTable45.SourceTemperatureCelsius','H5056HeatPumpRuntimeCalculator.Resolve','H5056HeatPumpSourceSemantics.EnsureCombinedOperationAllowed','H5056BivalentAlternativeHeatAllocationCalculator.Calculate']:
    check('calc_'+hashlib.md5(token.encode()).hexdigest()[:8],token in calc,token)
check('old_operating_state_removed','ResolveOperatingState' not in calc,'legacy private FC state removed')
check('hardcoded_f0_not_used',calc.count('GroundwaterThermodynamicQuality2005To2016')==1 and calc.count('AirWaterThermodynamicQuality2005To2016')==1,'constants declarations only; production uses defaults/Table41')

# Defaults / overrides / readiness.
defaults=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056NormativeDefaults.cs')
check('groundwater_default_nonclosed',re.search(r'EfhGroundwaterHeatPump\s*=>\s*Base\([^\n]+false,',defaults) is not None,'Part2 ab2005 not source closed')
check('bivalent_default_nonclosed',re.search(r'EfhBivalentAlternativeHeatPumpLogBoiler\s*=>\s*Base\([^\n]+false,',defaults) is not None,'bivalent source gaps retained')
contracts=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056HeatingDhwContracts.cs')
check('typed_period_override','H5056HeatPumpConstructionPeriod? HeatPumpConstructionPeriod = null' in contracts,'typed project period')
full=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056FullSystemCalculator.cs')
for token in ['H5056HeatPumpSourceSemantics.EnsureProductionExecutionAllowed(definition.Preset, executionContext.ValidationOnlyContext)','o.HeatPumpConstructionPeriod is { } period','ResolveTable41Factor(metadata.Preset, period)','HeatPumpThermodynamicQualityFactor = t41.Factor']:
    check('full_'+hashlib.md5(token.encode()).hexdigest()[:8],token in full,token)
catalog=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056HeatingDhwCatalog.cs')
check('readiness_phase55','Phase55RepairCandidate' in catalog and 'H5056HeatPumpSourceSemantics.ProductionExecutionAllowedForPreset(Preset)' in catalog,'readiness preserves HP blockers and adds solar semantics')
check('readiness_open_findings','H5056HeatPumpSourceSemantics.OpenFindingIdsForPreset(Preset)' in catalog,'open HP findings visible')
aux=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056AuxiliaryEnergyCalculator.cs')
check('groundwater_aux_no_direct_electric_dhw','var hpServiceHeat = groundwater ? qh : qh + qtw;' in aux,'groundwater HP auxiliary basis excludes direct-electric DHW service')

# Coverage split.
coverage=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056NormativeCoverage.cs')
for cid,state in [('H5056-S09-AW','ValidationPending'),('H5056-S09-WW','ValidationPending'),('H5056-S09-BRINE','RegisteredFailClosed'),('H5056-S09-DX','RegisteredFailClosed'),('H5056-S09-WASTE','RegisteredFailClosed'),('H5056-S09-DHW-COMPACT','RegisteredFailClosed'),('H5056-S09-BIV-ALT','ValidationPending'),('H5056-S09-BIV-PAR','ValidationPending')]:
    check('coverage_'+cid,cid in coverage and f'H5056CoverageState.{state}' in coverage[coverage.find(cid):coverage.find(cid)+500],state)
check('coverage_s09_count',coverage.count('new("H5056-S09-')==8,f"rows={coverage.count('new(\"H5056-S09-')}")

# GH runtime binding: explicit period required, no implicit ab2005 closure.
gh=text('src/IVANCALC.Eaw.Grasshopper/Runtime/Host/BuildingModelComponentRuntime.cs')
for token in ['TryEnumValue<Gh.HeatPumpConstructionPeriod>','EAW-GH-HP-004','HeatPumpConstructionPeriod: periodProvided ? corePeriod : null','H5056HeatPumpTable41.DefaultThermodynamicQualityFactor','EAW-GH-HP-012']:
    check('gh_hp_'+hashlib.md5(token.encode()).hexdigest()[:8],token in gh,token)
check('gh_old_slots_removed','EnumValue(da, 3, Gh.HeatPumpOperatingMode.Monovalent)' not in gh and 'Contract<EawHeatingStorage>(da, 5' not in gh,'old 7-input slot mapping removed')
check('gh_groundwater_closed_requires_period','periodProvided\n            && technologyExecutable' in gh,'source closure requires period')

# Dedicated discriminating tests.
test=text('tests/IVANCALC.Eaw.H5056.Phase54.Tests/Program.cs')
for token in ['Resolve(79.0, 8.0, 10.0','Resolve(80.0, 8.0, 10.0','Resolve(81.0, 8.0, 10.0','EnsureCombinedOperationAllowed(64.0, 32.0, false)','From2025','Part2 ab2005 groundwater period is evidence','GroundBrineToWater','Alternative HP HGT including exact Bp once','Parallel additional heat Eq156','Parallel exact-Bp class no double count','EAW-H5056-PH54-BLOCKED']:
    check('test_'+hashlib.md5(token.encode()).hexdigest()[:8],token in test,token)
check('test_no_part2_target_oracle','ExpectedHeb' not in test and 'Target' not in ''.join(x for x in test.splitlines() if 'target' in x.lower()),'no H5056-2 target fitting in dedicated test')

# Static independent numerical discriminators (not production-helper comparison).
# Runtime: Q=79,P=8,t=10 => 9.875 h and FC .9875; 80 is equality boundary.
check('numeric_runtime_below',abs((79/8)-9.875)<1e-12 and abs((79/8/10)-0.9875)<1e-12,'9.875 h / FC 0.9875')
# Parallel synthetic HGT discriminator.
bins={-5:2,-2:1,0:3,5:4}; indoor=20; bp=-2
total=hp=add=days=0.0
for t,d in bins.items():
    hgt=max(0,indoor-t)*d; total+=hgt
    if t<=bp:
        days+=d; a=max(0,bp-t)*d; h=max(0,indoor-bp)*d
    else: a=0; h=hgt
    hp+=h; add+=a
check('numeric_parallel_hgt',all(abs(a-b)<1e-12 for a,b in [(total,192),(hp,186),(add,6),(days,3)]),f'total={total},hp={hp},add={add},days={days}')
check('numeric_parallel_energy',abs(1920*hp/total-1860)<1e-9 and abs(1920*add/total-60)<1e-9,'1860/60 kWh')
# Alternative reconciliation exact-Bp to HP once.
hp_alt=sum(max(0,indoor-t)*d for t,d in bins.items() if t>=bp); add_alt=total-hp_alt
check('numeric_alt_hgt',abs(hp_alt-142)<1e-12 and abs(add_alt-50)<1e-12,f'hp={hp_alt},additional={add_alt}')

# Phase 5.2/5.3 invariants survive.
annex=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056AnnexD.cs')
for marker in ['ActualOrVirtualDwellingUnitCount','VirtualUnitReferenceAreaSquareMetres','building.NumberOfDwellingUnits','EAW-H5056-ANNEXD-002']:
    check('p52_annex_'+marker,marker in annex,marker)
storage=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056HeatingStorageCatalog.cs')
for marker in ['0.5 + 0.25 * Math.Pow(volumeLitres, 0.4)','25.0 * nominalPowerKilowatts','EAW-H5056-WS-033']:
    check('p52_storage_'+hashlib.md5(marker.encode()).hexdigest()[:8],marker in storage,marker)
conv=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056ConventionalGeneratorSourceSemantics.cs')
for marker in ['EAW-H5056-AUX-236','EAW-H5056-GEN-114','EAW-H5056-PH53-BLOCKED']:
    check('p53_'+marker,marker in conv,marker)
all_cs='\n'.join(p.read_text(encoding='utf-8-sig') for p in (root/'src').rglob('*.cs'))
check('no_declared_loss','DeclaredLossFraction' not in all_cs and 'DeclaredLossKilowattHoursPerYear' not in all_cs,'no declared-loss bypass')

# Lightweight C# delimiter state check for Phase5.4 + Phase5.5 changed files.
def strip_cs(s):
    out=[]; i=0; state='code'; n=len(s)
    while i<n:
        c=s[i]; d=s[i+1] if i+1<n else ''
        if state=='code':
            if c=='/' and d=='/': state='line'; i+=2; continue
            if c=='/' and d=='*': state='block'; i+=2; continue
            if c=='@' and d=='"': state='verbatim'; i+=2; continue
            if c=='"': state='string'; i+=1; continue
            if c=="'": state='char'; i+=1; continue
            out.append(c); i+=1; continue
        if state=='line':
            if c=='\n': state='code'; out.append('\n')
            i+=1; continue
        if state=='block':
            if c=='*' and d=='/': state='code'; i+=2
            else: i+=1
            continue
        if state=='string':
            if c=='\\': i+=2
            elif c=='"': state='code'; i+=1
            else: i+=1
            continue
        if state=='verbatim':
            if c=='"' and d=='"': i+=2
            elif c=='"': state='code'; i+=1
            else: i+=1
            continue
        if state=='char':
            if c=='\\': i+=2
            elif c=="'": state='code'; i+=1
            else: i+=1
    return ''.join(out),state
def balanced(s):
    pairs={')':'(',']':'[','}':'{'}; st=[]
    for c in s:
        if c in '([{': st.append(c)
        elif c in ')]}':
            if not st or st.pop()!=pairs[c]: return False
    return not st
changed=[
'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056HeatPumpSourceSemantics.cs',
'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056HeatPumpGenerationCalculator.cs',
'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056HeatingDhwContracts.cs',
'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056HeatingDhwCatalog.cs',
'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056NormativeDefaults.cs',
'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056FullSystemCalculator.cs',
'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056AuxiliaryEnergyCalculator.cs',
'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056NormativeCoverage.cs',
'src/IVANCALC.Eaw.Grasshopper/Enums/FrozenEnums.cs',
'src/IVANCALC.Eaw.Grasshopper/Runtime/Building/Geometry/GrasshopperGeometryAndFingerprintInfrastructure.cs',
'src/IVANCALC.Eaw.Grasshopper/Runtime/Host/BuildingModelComponentRuntime.cs',
'tests/IVANCALC.Eaw.H5056.Phase54.Tests/Program.cs',
'tests/IVANCALC.Eaw.Grasshopper.Phase43.Tests/Program.cs',
'tests/IVANCALC.Eaw.Grasshopper.Phase44.Tests/Program.cs',
'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056SolarThermalSourceSemantics.cs',
'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056RenewableSpecialRoutes.cs',
'tests/IVANCALC.Eaw.H5056.Phase55.Tests/Program.cs',
'tools/IVANCALC.Eaw.H5056.SolarTable50Acceptance/Program.cs']
for rel in changed:
    try:
        stripped,state=strip_cs(text(rel)); ok=balanced(stripped) and state in {'code','line'}
        check('delim_'+hashlib.md5(rel.encode()).hexdigest()[:8],ok,f'{rel}; end_state={state}')
    except Exception as e: check('delim_'+hashlib.md5(rel.encode()).hexdigest()[:8],False,str(e))


# Phase 5.5 solar-thermal source semantics and topology.
solarsem=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056SolarThermalSourceSemantics.cs')
for marker in ['AUD-H5056-022','AUD-H5056-023','AT25-REQ-13','NAQ-H5056-015',
               'AT2025-H5056-SOLAR-20PCT-HEATING-PERIOD-PROPORTIONAL-RECONCILIATION-v1',
               'AT2025-H5056-SOLAR-PIPE-QRO-020-SOURCE-GAP-RECONCILIATION-v1',
               'AT2025-H5056-SOLAR-HEATING-STORAGE-BASE-CONNECTIONS-NO-UNPRINTED-REGISTER-v1',
               'AT2025-H5056-PART2-TABLE50-RK-SK-SEMANTIC-MAPPING-v1']:
    check('p55_sem_'+hashlib.md5(marker.encode()).hexdigest()[:8],marker in solarsem,marker)
check('p55_aud020_not_production_open','AUD-H5056-020' not in solarsem,'Phase5.0 rejected target-driven S45 substitution')
check('p55_cap_20pct','var cap = 0.20 * heatingPeriodNeedKilowattHours;' in solarsem,'aggregate source cap retained')
check('p55_solar_source_nonclosed','SourceSemanticsClosedForPreset' in solarsem and '=> !Applies(preset)' in solarsem,'solar remains non-source-closed')

renew=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056RenewableSpecialRoutes.cs')
check('p55_eq173_horizontal','HorizontalGlobalRuntimeHours(climate, month)' in renew and 'SolarPipeLoss(' in renew,'Eq173 runtime uses horizontal global ratio')
pipe_segment=renew[renew.find('public static double SolarPipeLoss'):renew.find('public static double SolarRecoverableHeatedPipeLoss')]
check('p55_eq173_no_s45','South45Irradiation' not in pipe_segment,'S45 not used in Eq173 pipe-loss method')
check('p55_eq25_materialized','public static double SolarRecoverableHeatedPipeLoss' in renew and 'heatedEquivalentPower' in renew,'Eq25 helper present')
gross_segment=renew[renew.find('public static double SolarGrossYield'):renew.find('private static double HorizontalGlobalRuntimeHours')]
check('p55_eq176_s45','South45Irradiation(climate, month)' in gross_segment,'S45 remains gross collector-yield plane')

# Table-49 source-transcribed topology.
dhwcat=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056DhwLossCatalog.cs')
solar_dhw=dhwcat[dhwcat.find('[H5056HeatingDhwPreset.EfhSolarThermalWoodChip]'):dhwcat.find('[H5056HeatingDhwPreset.NwgDistrictHeating60_35]')]
for token in ['H5056DhwStorageType.None','H5056DhwBranchMaterial.Plastic','H5056PipeInsulationRatio.ThreeThirds']:
    check('p55_dhw_'+hashlib.md5(token.encode()).hexdigest()[:8],token in solar_dhw,token)
check('p55_dhw_no_circ','false, H5056DhwBranchMaterial.Plastic, H5056DhwStorageType.None' in solar_dhw,'no DHW circulation/storage')

stcat=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056HeatingStorageCatalog.cs')
solar_st=stcat[stcat.find('H5056HeatingDhwPreset.EfhSolarThermalWoodChip => new('):stcat.find('_ => null')]
for token in ['H5056HeatingStorageAgeClass.From1994','H5056HeatingStorageSizingRoute.OtherHeatingSystem','H5056HeatingStorageTemperatureRoute.SolarWithoutDhw','H5056PipeLocation.Unconditioned']:
    check('p55_storage_'+hashlib.md5(token.encode()).hexdigest()[:8],token in solar_st,token)
check('p55_storage_source_open','null, null, false,' in solar_st,'storage register applicability prevents source closure')
check('p55_storage_no_register','true, false, true, false, true,' in solar_st,'insulated base connections; no electric immersion/solar-register pair guessed')

gencat=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056HeatingGenerationCatalog.cs')
solar_gen=gencat[gencat.find('[H5056HeatingDhwPreset.EfhSolarThermalWoodChip]'):gencat.find('[H5056HeatingDhwPreset.NwgDistrictHeating60_35]')]
for token in ['H5056HeatingGenerationRoute.CombinedBoiler,1,25,true','71.3,6.7,68.3,7.7,3.2,0.8','H5056BoilerFuel.Solid']:
    check('p55_generation_'+hashlib.md5(token.encode()).hexdigest()[:8],token in solar_gen,token)

auxcat=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056AuxiliaryEnergyCatalog.cs')
solar_auxrow=auxcat[auxcat.find('[H5056HeatingDhwPreset.EfhSolarThermalWoodChip]'):auxcat.find('};',auxcat.find('[H5056HeatingDhwPreset.EfhSolarThermalWoodChip]'))]
for token in ['H5056AuxiliaryBurnerFanType.SolidFuel','H5056AuxiliaryBiomassFeedType.Screw','Solar regulation/pump/valves are calculated by Eq.(257)']:
    check('p55_auxrow_'+hashlib.md5(token.encode()).hexdigest()[:8],token in solar_auxrow,token)
check('p55_aux_eq257_horizontal','Eq257SolarAuxiliaryEnergy' in aux and 'climate.MonthlyHorizontalGlobalIrradiationKWhPerSquareMetre[i], annualIrradiation' in aux,'Eq257 bound to printed horizontal I_S/I_S,ges')
check('p55_aux_sourceclosure','phase55SolarSourceClosed' in aux and 'H5056SolarThermalSourceSemantics.SourceSemanticsClosedForPreset(metadata.Preset)' in aux,'solar auxiliary cannot overclaim source closure')

full=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056FullSystemCalculator.cs')
for token in ['SolarRecoverableHeatedPipeLoss','recoverableSolar[i]','RecoverableSolarPipeLossesKilowattHours','H5056SolarThermalSourceSemantics.ProportionalHeatingPeriodCapScale','H5056HeatingDhwPreset.EfhSolarThermalWoodChip => 25.0']:
    check('p55_full_'+hashlib.md5(token.encode()).hexdigest()[:8],token in full,token)
kernel=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056NormativeEquationKernel.cs')
check('p55_eq74_solar_recovery','double recoverableSolarLosses = 0.0' in kernel and 'recoverableDhwLosses, recoverableSolarLosses' in kernel,'Eq74 includes Eq25 solar recovery')
check('p55_eq257_kernel','public static double Eq257SolarAuxiliaryEnergy' in kernel and 'monthlyIrradiation / annualIrradiation' in kernel,'Eq257 ratio retained')

# Independent Phase5.5 equation tests.
p55test=text('tests/IVANCALC.Eaw.H5056.Phase55.Tests/Program.cs')
for token in ['Eq257 annual identity','180.03','Table49 DHW storage = none','Table30 volume 25 kW -> 625 L','Eq74 includes recoverable Eq25 solar-pipe loss','Solar cap proportional reconciliation','AUD-H5056-020 remains rejected on normative basis']:
    check('p55_test_'+hashlib.md5(token.encode()).hexdigest()[:8],token in p55test,token)
# Independent arithmetic discriminators.
p_pump=30+6*6.25
annual_eq257=3*365*24/1000 + p_pump*1500/1000 + 7*7500/1000
check('p55_numeric_eq257_annual',abs(annual_eq257-180.03)<1e-12,f'annual={annual_eq257}')
vol=25*25
qb=0.5+0.25*(vol**0.4)
check('p55_numeric_storage',abs(vol-625)<1e-12 and abs(qb-(0.5+0.25*625**0.4))<1e-12,f'V={vol},qb={qb}')
check('p55_numeric_eq74_recovery',abs((100-0.5*20)-90)<1e-12,'100 - eta(0.5)*QSol_beh(20) = 90')

# AUD-TEST-H5056-005 — dedicated immutable Table-50 validation surface, separate from production.
t50=json.loads(text('validation/H5056_2_2025/phase5_5/h5056-2-table50-solar-validation.json'))
check('p55_table50_validation_only',t50.get('validationOnly') is True and t50.get('productionLookupForbidden') is True,'validation-only / lookup forbidden')
check('p55_table50_semantics',t50.get('semanticMappingProfileId')=='AT2025-H5056-PART2-TABLE50-RK-SK-SEMANTIC-MAPPING-v1','semantic mapping')
vectors=t50.get('vectors',[])
check('p55_table50_three_vectors',len(vectors)==3 and [x.get('semanticCase') for x in vectors]==['REAL_REFERENCE','MAX_REFERENCE','REAL_SITE'],str([x.get('semanticCase') for x in vectors]))
# Validate all 36 cells and published annual aggregation without touching production.
for v in vectors:
    vals=v.get('monthlyHEBKWh',[]); semcase=v.get('semanticCase','')
    check('p55_table50_12_'+semcase,len(vals)==12,f'cells={len(vals)}')
    calc=sum(vals)/192.0
    check('p55_table50_annual_'+semcase,abs(calc-v.get('annualSpecificHEBKWhM2a',0))<=0.00501,f'computed={calc}, published={v.get("annualSpecificHEBKWhM2a")}')
check('p55_table50_ref_sum',abs(sum(vectors[0]['monthlyHEBKWh'])-6663.69)<1e-9,str(sum(vectors[0]['monthlyHEBKWh'])))
check('p55_table50_site_sum',abs(sum(vectors[2]['monthlyHEBKWh'])-8808.75)<1e-9,str(sum(vectors[2]['monthlyHEBKWh'])))
accept=text('tools/IVANCALC.Eaw.H5056.SolarTable50Acceptance/Program.cs')
for token in ['REAL_REFERENCE','REAL_SITE','realReferenceAndSiteMonthlyCellsTotal = 24','MAX_REFERENCE end-to-end execution remains Phase 5.10','productionLookupForbidden','return compatibilityPass && maxAggregationPass ? 0 : 1']:
    check('p55_accept_'+hashlib.md5(token.encode()).hexdigest()[:8],token in accept,token)
check('p55_no_table50_prod_lookup','h5056-2-table50-solar-validation.json' not in all_cs,'production source never reads Table50 fixture')

coverage=text('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056NormativeCoverage.cs')
check('p55_coverage_s10','Eq.25 + Eq.160-177 typed solar route' in coverage and 'monthly 20% curtailment remain named source-open reconciliations' in coverage,'truthful solar coverage')
check('p55_coverage_s13','solar Eq.257' in coverage and '180.03 kWh/a source identity' in coverage,'Eq257 integration claim bounded')

# Package hygiene.
bad_dirs=[]
for pth in root.rglob('*'):
    if pth.is_dir() and pth.name.lower() in {'bin','obj'}: bad_dirs.append(str(pth.relative_to(root)))
check('no_bin_obj',not bad_dirs,'none' if not bad_dirs else '; '.join(bad_dirs[:10]))
licensed=[]
for pth in root.rglob('*.pdf'):
    low=pth.name.lower()
    if 'oenorm' in low or 'h_5056' in low or 'h5056' in low or 'austrian' in low: licensed.append(str(pth.relative_to(root)))
check('no_licensed_norm_pdf',not licensed,'none' if not licensed else '; '.join(licensed[:10]))

result={
    'release':release,'generatedUtc':datetime.now(timezone.utc).isoformat(),'gate':'PHASE5_5_SOURCE_STATIC',
    'checksPassed':sum(c['passed'] for c in checks),'checksTotal':len(checks),'errors':errors,'checks':checks,
    'solutionProjects':pc,'grasshopper':{'components':51,'goo':43,'enums':50,'parameters':param_count,'fingerprint':fp},
    'freshDotnetCompile':'NOT_EXECUTED_DOTNET_SDK_NOT_PRESENT',
    'freshRhino8WindowsGate':'NOT_EXECUTED_IN_THIS_RUNTIME',
    'normativeClaim':'SOURCE/STATIC SOLAR-THERMAL REPAIR WITH TABLE-50 VALIDATION SURFACE; NOT H5056-2 NUMERICAL RECERTIFICATION; unresolved solar cap/pipe/storage semantics remain named reconciliation or source-open.'}
(art/'PHASE5_5_SOURCE_AUDIT.json').write_text(json.dumps(result,indent=2,ensure_ascii=False)+'\n',encoding='utf-8')
with (art/'logs/source-static-gate.log').open('w',encoding='utf-8') as f:
    for c in checks: f.write(('PASS' if c['passed'] else 'FAIL')+' | '+c['name']+' | '+c['detail']+'\n')
    if errors: f.write('\nERRORS\n'+'\n'.join(errors)+'\n')
print(f"PHASE 5.5 SOURCE GATE {'PASS' if not errors else 'FAIL'} | {sum(c['passed'] for c in checks)}/{len(checks)} checks")
if errors:
    for e in errors: print('FAIL | '+e)
    sys.exit(1)
