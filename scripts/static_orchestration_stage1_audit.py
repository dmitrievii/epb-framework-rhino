from pathlib import Path
import hashlib, re, sys, xml.etree.ElementTree as ET

ROOT=Path(__file__).resolve().parents[1]
ART=ROOT/'artifacts'/'orchestration-stage1-static-audit.txt'
checks=[]
def add(name, ok, detail=''): checks.append((name,bool(ok),detail))
def text(p): return p.read_text(encoding='utf-8')

orch=ROOT/'src/IVANCALC.Eaw.Orchestration'
add('orchestration project exists',(orch/'IVANCALC.Eaw.Orchestration.csproj').exists())
if (orch/'IVANCALC.Eaw.Orchestration.csproj').exists():
    csproj=text(orch/'IVANCALC.Eaw.Orchestration.csproj')
    add('orchestration references Core','IVANCALC.Eaw.Core.csproj' in csproj)
    add('orchestration references AT2025 normative','IVANCALC.Eaw.Normative.At2025.csproj' in csproj)

for f in ['EawCalculationPolicies.cs','EawPreBalanceTransfers.cs','EawCalculationRequest.cs','EawModuleStatus.cs','EawOrchestrationResult.cs','At2025EawCalculationOrchestrator.cs']:
    add('orchestration source '+f,(orch/f).exists())

orcht=text(orch/'At2025EawCalculationOrchestrator.cs')
for stage in ['01 Input preparation','02 Geometry','03 Climate','04 Transmission','05 Ventilation','06 Monthly heat transfer','07 Internal heat gains','08 Solar heat gains','09 Total heat gains','10 Thermal storage','11 Monthly demand','12 Energy indicators']:
    add('B8110 stage '+stage,stage in orcht)
for calc in ['B8110GeometryCalculator','B8110TransmissionConductanceCalculator','B8110VentilationConductanceCalculator','B8110MonthlyHeatLossCalculator','B8110InternalHeatGainCalculator','B8110SolarHeatGainCalculator','B8110TotalHeatGainCalculator','B8110ThermalStorageCalculator','B8110MonthlyDemandCalculator','B8110ExternalCoolingDemandCalculator','B8110EnergyIndicatorCalculator']:
    add('orchestrator owns '+calc,calc in orcht)

plant=text(orch/'EawModuleStatus.cs')
for phase in ['H5059LightingPreBalance','H5056DhwPreBalance','H5057RltPreBalance','B8110BuildingDemand','H5057RltPostBalance','H5056HeatingAndDhwSystems','H5058CoolingSystems','H5050FinalAggregation']:
    add('future phase '+phase,phase in plant)

trans=text(orch/'EawPreBalanceTransfers.cs')
for s in ['LightingInputs','RltAirChangeTransfers','ExternalBalanceTransfers']:
    add('typed internal transfer '+s,s in trans)

runner=ROOT/'src/IVANCALC.Eaw.Grasshopper/Support/B8110PipelineRunner.cs'
rt=text(runner)
add('GH runner calls central orchestrator','At2025EawCalculationOrchestrator' in rt and 'EawCalculationRequest' in rt)
add('GH runner has no B8110 calculator implementations',not re.search(r'new\s+B8110(?:Geometry|Transmission|Ventilation|MonthlyHeatLoss|InternalHeatGain|SolarHeatGain|TotalHeatGain|ThermalStorage|MonthlyDemand|ExternalCoolingDemand|EnergyIndicator)Calculator',rt))

# Public GH canvas must be byte-for-byte unchanged from v0.5.0-beta.1 component files.
baseline=ROOT/'artifacts/stage1-gh-component-hashes-baseline.txt'
expected={}
for line in text(baseline).splitlines():
    h, rel=line.split(None,1); expected[rel.strip()]=h
actual={}
for p in sorted((ROOT/'src/IVANCALC.Eaw.Grasshopper/Components').glob('*.cs')):
    rel=str(p.relative_to(ROOT))
    actual[rel]=hashlib.sha256(p.read_bytes()).hexdigest()
add('GH component file set unchanged',set(actual)==set(expected),f'expected={len(expected)}, actual={len(actual)}')
changed=[rel for rel,h in actual.items() if expected.get(rel)!=h]
add('GH component source byte-identical',not changed,', '.join(changed))

# Packaging/build integration.
ghproj=text(ROOT/'src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj')
add('GH references orchestration project','IVANCALC.Eaw.Orchestration.csproj' in ghproj)
add('GHA embeds orchestration payload','IVANCALC.Eaw.Orchestration.dll' in ghproj)
boot=text(ROOT/'src/IVANCALC.Eaw.Grasshopper/Assembly/ManagedDependencyBootstrapper.cs')
add('dependency resolver includes orchestration','"IVANCALC.Eaw.Orchestration"' in boot)
stage=text(ROOT/'scripts/STAGE_GHA_PAYLOAD.ps1')
add('payload stager includes orchestration',"Name = 'IVANCALC.Eaw.Orchestration'" in stage)
build=text(ROOT/'scripts/BUILD_GHA.bat')
add('build compiles orchestration','Building IVANCALC.Eaw.Orchestration' in build)
add('release version is 0.6.0-alpha.1','0.6.0-alpha.1' in ghproj and '0.6.0-alpha.1' in build)

sln=text(ROOT/'IVANCALC.Eaw.sln')
add('solution contains orchestration','src\\IVANCALC.Eaw.Orchestration\\IVANCALC.Eaw.Orchestration.csproj' in sln)

ok=all(p for _,p,_ in checks)
lines=[('PASS' if ok else 'FAIL')+' — IVANCALC EAW v0.6.0-alpha.1 Stage 1 orchestration audit']
for name,passed,detail in checks:
    lines.append(('PASS' if passed else 'FAIL')+' | '+name+((' | '+detail) if detail else ''))
ART.write_text('\n'.join(lines)+'\n',encoding='utf-8')
print('\n'.join(lines))
sys.exit(0 if ok else 1)
