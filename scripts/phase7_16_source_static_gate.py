#!/usr/bin/env python3
from pathlib import Path
import csv, hashlib, re

ROOT=Path(__file__).resolve().parents[1]
RELEASE='0.7.16-alpha.1-phase7.16-iso52016-part3-interactive-adaptive-control'
issues=[]
def req(ok,msg):
    if not ok: issues.append(msg)
def txt(rel):
    p=ROOT/rel; req(p.is_file(),f'missing:{rel}'); return p.read_text(encoding='utf-8') if p.is_file() else ''
def sha(p): return hashlib.sha256(p.read_bytes()).hexdigest()
def tree_hash(d):
    fs=[p for p in d.rglob('*') if p.is_file() and not any(x in {'bin','obj','__pycache__','.pytest_cache'} for x in p.relative_to(d).parts)]
    h=hashlib.sha256()
    for p in sorted(fs,key=lambda x:x.relative_to(d).as_posix()):
        h.update(p.relative_to(d).as_posix().encode()+b'\0'+sha(p).encode()+b'\n')
    return len(fs),h.hexdigest()
def q(s): return '"'+s.replace('\\','\\\\').replace('"','\\"')+'"'
def num(s):
    v=str(s).strip()
    if not v: return 'null'
    if 'e' in v.lower():
        z=format(float(v),'.17g')
    else: z=v
    if '.' not in z: z += '.0'
    return z+'d'

props=txt('Directory.Build.props'); ghp=txt('src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj')
req('<VersionPrefix>0.7.16</VersionPrefix>' in props,'version-prefix')
req('<VersionSuffix>alpha.1-phase7.16-iso52016-part3-interactive-adaptive-control</VersionSuffix>' in props,'version-suffix')
req('<Version>0.7.16-alpha.1</Version>' in ghp,'gh-version')
req(RELEASE in ghp,'gh-informational-version')

# Frozen-national invariance: generic adaptive work must not alter AT2025 or the shared monthly kernel.
at=ROOT/'src/IVANCALC.Eaw.Normative.At2025'; n_at,h_at=tree_hash(at)
req(n_at==130,f'at2025-file-count:{n_at}')
req(h_at=='774ee722acdb5853b0ddc1feeca9e509ac702d3f58e62d8d741a58a0e705c8fa',f'at2025-tree-hash:{h_at}')
monthly=ROOT/'src/EPB/Standards/ISO/ISO_52016_1/IVANCALC.Epb.Iso52016/Iso52016MonthlyBalanceKernel.cs'
req(monthly.is_file(),'missing:monthly-kernel')
if monthly.is_file(): req(sha(monthly)=='0b98f96843bf2ad5a15841e26b71f549c38e19cbf9018bd6ad6c30441859a231','monthly-kernel-hash')

# Annex-C / Table-34 native transcription: every frozen CSV row must have an exact native constructor row.
data_root=ROOT/'src/EPB/Standards/ISO/ISO_52016_3/python_reference/standard_package/data'
native=txt('src/EPB/Standards/ISO/ISO_52016_3/IVANCALC.Epb.Iso52016Part3/Iso52016Part3AnnexCData.cs')
def rows(name):
    with (data_root/name).open(newline='',encoding='utf-8-sig') as f:return list(csv.DictReader(f))
r1=rows('annex_c_radiation_levels.csv'); rs=rows('annex_c_state_positions.csv'); rext=rows('annex_c_state_extension_mapping.csv'); ravf=rows('avf_default_rules.csv')
req(len(r1)==12,f'annex-c1-count:{len(r1)}'); req(len(rs)==184,f'annex-state-count:{len(rs)}'); req(len(rext)==4,f'annex-extension-count:{len(rext)}'); req(len(ravf)==8,f'avf-count:{len(ravf)}')
for r in r1:
    line='new('+','.join([q(r['scenario_id']),q(r['element_family']),q(r['control_abbreviation']),q(r['space_category'])]+[num(r[k]) for k in ['ne_th_rl_klux','ne_th_rh_klux','ne_tv_rl_klux','ne_tv_rh_klux','co_th_rl_klux','co_th_rh_klux','co_tv_rl_klux','co_tv_rh_klux']]+[q(r['source_page'])])+')'
    req(line in native,f'annex-c1-native-row:{r["scenario_id"]}')
for r in rs:
    line='new('+','.join([q(r['table_number']),q(r['element_family']),q(r['space_category']),q(r['control_mode']),q(r['occupancy_case']),str(int(r['state_number'])),q(r['state_identifier']),num(r['fraction_extended_by_rule']),num(r['occupant_correction_fraction']),str(int(r['state_extension_number_for_extended_part'])),q(r['manual_unoccupied_rule']),q(r['automated_unoccupied_rule']),q(r['source_page'])])+')'
    req(line in native,f'annex-state-native-row:{r["table_number"]}/{r["control_mode"]}/{r["state_number"]}')
for r in rext:
    angle='null' if not r['slat_angle_deg'].strip() else num(r['slat_angle_deg'])
    line='new('+','.join([q(r['element_family']),str(int(r['state_extension_number'])),q(r['table18_dimension_id']),q(r['extension_description']),angle,q(r['source_reference'])])+')'
    req(line in native,f'annex-extension-native-row:{r["element_family"]}/{r["state_extension_number"]}')
for r in ravf:
    candidates='new[]{'+','.join(q(x) for x in r['candidate_avf_modes'].split('|'))+'}'
    yes='true' if r['requires_iso52016_1_air_path_choice'].strip().lower()=='yes' else 'false'
    line='new('+','.join([q(r['rule_id']),q(r['day_mode']),q(r['hc_mode']),q(r['rad_mode']),q(r['heat_flow_mode']),q(r['main_function']),candidates,yes,q(r['source_table'])])+')'
    req(line in native,f'avf-native-row:{r["rule_id"]}')

std=txt('src/EPB/Standards/ISO/ISO_52016_3/IVANCALC.Epb.Iso52016Part3/Iso52016Part3Standard.cs')
for marker in ['NativeAnnexCReferenceDataComplete=true','AnnexC1ScenarioCount=12','AnnexC2ToC5StateRowCount=184','AnnexCStateExtensionCount=4','AvfTable34RuleCount=8','InteractivePart1SameHourFeedbackAvailable=true','IntegratedPredictiveReferenceAlgorithmAvailable=false','AvfAirflowPressureBuoyancyCavitySolverComplete=false','DetailedMultiNodeZoneCouplingComplete=false']:
    req(marker in std,f'coverage-marker:{marker}')

logic=txt('src/EPB/Standards/ISO/ISO_52016_3/IVANCALC.Epb.Iso52016Part3/Iso52016Part3ControlLogic.cs')
adapt=txt('src/EPB/Standards/ISO/ISO_52016_3/IVANCALC.Epb.Iso52016Part3/Iso52016Part3AdaptiveIntegration.cs')
contracts=txt('src/EPB/Standards/ISO/ISO_52016_1/IVANCALC.Epb.Iso52016/Iso52016Contracts.cs')
solver=txt('src/EPB/Standards/ISO/ISO_52016_1/IVANCALC.Epb.Iso52016/Iso52016HourlySolver.cs')
facade=txt('src/EPB/Standards/ISO/ISO_52016_1/IVANCALC.Epb.Iso52016/Iso52016ThermalBalanceFacade.cs')
req('IIso52016HourlyTransparentStateController' in contracts,'part1-controller-interface')
req('DynamicTransparentStatesByElementId is not null && InteractiveTransparentStateController is not null' in contracts,'exclusive-state-owner')
req('controller?.BeginSimulation(input)' in solver and 'controller.ResolveStates(observation)' in solver and 'controller?.CommitStep' in solver,'same-hour-controller-loop')
req('var provisional=SolveStep(state,step,0)' in solver and 'var free=controller is null?provisional:SolveStep(state,step,0)' in solver,'provisional-then-controlled-current-hour')
req('ToThermalBalanceResult(input, calculated, profileId)' in facade,'facade-transform-path')
req(adapt.count('Iso52016HourlySolver.Calculate(')==1,'interactive-integration-single-solver-call')
req('Iso52016ThermalBalanceFacade.ToThermalBalanceResult' in adapt,'interactive-no-second-facade-solve')
for marker in ['Manual or Iso52016Part3ControlType.Motorized','automated_office_unoccupied_no_glare_no_low_daylight_no_correction','automated_residential_same_as_occupied_without_occupant_correction','CNTRL_INTEGR has no ISO 52016-3 reference control scenario','OCC={modes.OccupancyMode};GLARE={modes.GlareMode}']:
    req(marker in logic+adapt,f'part3-semantics:{marker}')
req('Annex C statistical fractions are intentionally not converted to physical properties implicitly' in adapt,'state-property-separation')

# GH public adaptive surface + fail-closed routing.
gh_files={
'AdaptiveEnvelopeStatesComponent.cs':('Adaptive State Override','04 Adaptive'),
'AdaptiveEnvelopeControlComponent.cs':('Explicit Adaptive Control','04 Adaptive'),
'AdaptiveControlSettingsComponent.cs':('Adaptive Settings Override','04 Adaptive')}
guids=[]
for fn,(name,sub) in gh_files.items():
    s=txt('src/IVANCALC.Eaw.Grasshopper/Components/'+fn); req(name in s,f'gh-name:{fn}');req(sub in s,f'gh-subcategory:{fn}')
    m=re.search(r'ComponentGuid=>new\("([0-9A-Fa-f-]{36})"\)',s);req(m is not None,f'gh-guid:{fn}');
    if m: guids.append(m.group(1).lower())
req(len(guids)==3 and len(set(guids))==3,'gh-guid-uniqueness')
tb=txt('src/IVANCALC.Eaw.Grasshopper/Components/Calculation/EpbThermalBalanceComponent.cs')
for marker in ['AddGenericParameter("Adaptive Control"','generic ISO52016+HOURLY only','monthly ISO52016 intentionally fails closed','legacy ISO13790 5R1C route','Iso52016Part3InteractiveIntegration.Calculate']:
    req(marker in tb,f'thermal-balance-adaptive-route:{marker}')
mono=txt('tests/IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests/Program.cs')
for t in ['AdaptiveEnvelopeStatesComponent','AdaptiveEnvelopeControlComponent','AdaptiveControlSettingsComponent']:
    req(t in mono,f'monolithic-exact-type:{t}')
req('const int expectedComponentCount = 57 + 12;' in mono,'monolithic-component-count-69')

# Test contracts are mechanically countable even when an SDK is unavailable in packaging runtime.
p3test=txt('tests/IVANCALC.Epb.Iso52016Part3.Tests/Program.cs')
ghtest=txt('tests/IVANCALC.Eaw.Grasshopper.Phase716.AdaptiveControl.Tests/Program.cs')
req(set(map(int,re.findall(r'//\s*(\d+)\s*$',p3test,re.M)))==set(range(1,41)),'part3-native-test-40-markers')
req(set(map(int,re.findall(r'//\s*(\d+)\s*$',ghtest,re.M)))==set(range(1,11)),'gh-phase716-test-10-markers')
req('Phase716.AdaptiveControl.Tests' in txt('IVANCALC.Eaw.sln'),'phase716-test-in-solution')

# Lightweight lexical balance for every Phase7.16-touched C# file. This is a preflight, not a compiler substitute.
touched=[
'src/EPB/Standards/ISO/ISO_52016_3/IVANCALC.Epb.Iso52016Part3/Iso52016Part3AnnexCData.cs',
'src/EPB/Standards/ISO/ISO_52016_3/IVANCALC.Epb.Iso52016Part3/Iso52016Part3ControlLogic.cs',
'src/EPB/Standards/ISO/ISO_52016_3/IVANCALC.Epb.Iso52016Part3/Iso52016Part3AdaptiveIntegration.cs',
'src/EPB/Standards/ISO/ISO_52016_3/IVANCALC.Epb.Iso52016Part3/Iso52016Part3Standard.cs',
'src/EPB/Standards/ISO/ISO_52016_1/IVANCALC.Epb.Iso52016/Iso52016Contracts.cs',
'src/EPB/Standards/ISO/ISO_52016_1/IVANCALC.Epb.Iso52016/Iso52016HourlySolver.cs',
'src/EPB/Standards/ISO/ISO_52016_1/IVANCALC.Epb.Iso52016/Iso52016ThermalBalanceFacade.cs',
'src/IVANCALC.Eaw.Grasshopper/Components/Envelope/Adaptive/AdaptiveEnvelopeStatesComponent.cs',
'src/IVANCALC.Eaw.Grasshopper/Components/Envelope/Adaptive/AdaptiveEnvelopeControlComponent.cs',
'src/IVANCALC.Eaw.Grasshopper/Components/Envelope/Adaptive/AdaptiveControlSettingsComponent.cs',
'src/IVANCALC.Eaw.Grasshopper/Components/Calculation/EpbThermalBalanceComponent.cs',
'tests/IVANCALC.Epb.Iso52016Part3.Tests/Program.cs',
'tests/IVANCALC.Eaw.Grasshopper.Phase716.AdaptiveControl.Tests/Program.cs',
'tests/IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests/Program.cs']
def lexical_balance(s):
    s=re.sub(r'/\*.*?\*/','',s,flags=re.S);s=re.sub(r'//.*','',s)
    s=re.sub(r'@?\$?"(?:\\.|""|[^"\\])*"','""',s)
    s=re.sub(r"'(?:\\.|[^'\\])'","''",s)
    pairs={'}':'{',')':'(',']':'['};stack=[]
    for ch in s:
        if ch in '{([':stack.append(ch)
        elif ch in '})]':
            if not stack or stack.pop()!=pairs[ch]:return False
    return not stack
for rel in touched:req(lexical_balance(txt(rel)),f'lexical-balance:{rel}')

# Source-package hygiene (release artifacts/logs are allowed; compiled/cache/licensed documents are not).
for p in ROOT.rglob('*'):
    rel=p.relative_to(ROOT)
    if p.is_dir() and p.name in {'bin','obj','__pycache__','.pytest_cache'}:issues.append(f'generated-dir:{rel}')
    if p.is_file() and p.suffix.lower() in {'.dll','.pdb','.exe','.pyc'}:issues.append(f'compiled-or-cache-file:{rel}')
    if p.is_file() and p.suffix.lower() in {'.pdf','.docx'}:issues.append(f'licensed-document-in-source-release:{rel}')

if issues:
    print(f'FAIL phase7.16 source static gate: {len(issues)} issue(s)')
    for x in issues[:220]:print(' -',x)
    raise SystemExit(1)
print('PASS phase7.16 source static gate')
print(f'release={RELEASE}')
print(f'Annex C native rows={len(r1)} C.1 / {len(rs)} C.2-C.5 / {len(rext)} extensions / {len(ravf)} AVF rules')
print(f'AT2025 files={n_at} tree_sha256={h_at}')
print('monthly_kernel_sha256='+sha(monthly))
print('interactive_solver_call_count='+str(adapt.count('Iso52016HourlySolver.Calculate(')))
