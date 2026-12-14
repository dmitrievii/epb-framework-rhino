#!/usr/bin/env python3
from __future__ import annotations
import csv, hashlib, json, math, re, subprocess, sys, xml.etree.ElementTree as ET
from datetime import datetime, timezone
from pathlib import Path

root=Path(__file__).resolve().parents[1]
art=root/'artifacts/phase5.4-h5056-heat-pumps-bivalent-generation'
art.mkdir(parents=True,exist_ok=True); (art/'logs').mkdir(exist_ok=True)
release='0.6.0-alpha.82-phase5.4-h5056-heat-pumps-bivalent-generation'
checks=[]; errors=[]
def check(name, cond, detail=''):
    checks.append({'name':name,'passed':bool(cond),'detail':detail})
    if not cond: errors.append(f'{name}: {detail}')
def text(rel): return (root/rel).read_text(encoding='utf-8-sig')
def sha256_bytes(b): return hashlib.sha256(b).hexdigest()

# Release / solution / project inventory.
props=ET.parse(root/'Directory.Build.props').getroot()
suffix=next((x.text for x in props.iter() if x.tag.endswith('VersionSuffix')),None)
check('release_suffix', suffix=='alpha.82-phase5.4-h5056-heat-pumps-bivalent-generation',repr(suffix))
runtime=text('src/IVANCALC.Eaw.Grasshopper/Runtime/Host/EawGrasshopperRuntimeInfo.cs')
check('runtime_release', f'public const string Release = "{release}"' in runtime,'GH runtime release marker')
check('runtime_enum_count','public const int EnumCount = 50;' in runtime,'EnumCount=50')
sln=text('history/solutions/Phase54.All.sln'); pc=len(re.findall(r'^Project\(',sln,re.M))
check('solution_projects',pc==85,f'projects={pc}')
check('phase54_project','IVANCALC.Eaw.H5056.Phase54.Tests' in sln,'dedicated Phase54 project')
for rel in ['tests/IVANCALC.Eaw.H5056.Phase54.Tests/IVANCALC.Eaw.H5056.Phase54.Tests.csproj','src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj','Directory.Build.props']:
    try: ET.parse(root/rel); ok=True; detail='valid XML'
    except Exception as e: ok=False; detail=str(e)
    check('xml_'+Path(rel).name,ok,detail)

ghproj=text('src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj')
check('gh_project_version','<Version>0.6.0-alpha.82</Version>' in ghproj,'Grasshopper assembly package version alpha.82')
check('gh_project_file_version','<FileVersion>0.6.0.82</FileVersion>' in ghproj,'Grasshopper file version 0.6.0.82')
check('gh_distribution_name','IVANCALC.Eaw-0.6.0-alpha.82-phase5.4-h5056-heat-pumps-bivalent-generation-rhino8-net8.gha' in ghproj,'Phase5.4 distribution filename')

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
check('readiness_phase54','Phase54RepairCandidate' in catalog and 'H5056HeatPumpSourceSemantics.ProductionExecutionAllowedForPreset(Preset)' in catalog,'readiness reflects HP semantic blockers')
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

# Lightweight C# delimiter state check for all changed Phase5.4 files.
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
'tests/IVANCALC.Eaw.Grasshopper.Phase44.Tests/Program.cs']
for rel in changed:
    try:
        stripped,state=strip_cs(text(rel)); ok=balanced(stripped) and state in {'code','line'}
        check('delim_'+hashlib.md5(rel.encode()).hexdigest()[:8],ok,f'{rel}; end_state={state}')
    except Exception as e: check('delim_'+hashlib.md5(rel.encode()).hexdigest()[:8],False,str(e))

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
    'release':release,'generatedUtc':datetime.now(timezone.utc).isoformat(),'gate':'PHASE5_4_SOURCE_STATIC',
    'checksPassed':sum(c['passed'] for c in checks),'checksTotal':len(checks),'errors':errors,'checks':checks,
    'solutionProjects':pc,'grasshopper':{'components':51,'goo':43,'enums':50,'parameters':param_count,'fingerprint':fp},
    'freshDotnetCompile':'NOT_EXECUTED_DOTNET_SDK_NOT_PRESENT',
    'freshRhino8WindowsGate':'NOT_EXECUTED_IN_THIS_RUNTIME',
    'normativeClaim':'SOURCE/STATIC HEAT-PUMP HARDENING; NOT H5056-2 NUMERICAL RECERTIFICATION; unresolved author questions remain fail-closed or named reconciliation.'}
(art/'PHASE5_4_SOURCE_AUDIT.json').write_text(json.dumps(result,indent=2,ensure_ascii=False)+'\n',encoding='utf-8')
with (art/'logs/source-static-gate.log').open('w',encoding='utf-8') as f:
    for c in checks: f.write(('PASS' if c['passed'] else 'FAIL')+' | '+c['name']+' | '+c['detail']+'\n')
    if errors: f.write('\nERRORS\n'+'\n'.join(errors)+'\n')
print(f"PHASE 5.4 SOURCE GATE {'PASS' if not errors else 'FAIL'} | {sum(c['passed'] for c in checks)}/{len(checks)} checks")
if errors:
    for e in errors: print('FAIL | '+e)
    sys.exit(1)
