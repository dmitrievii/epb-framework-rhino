#!/usr/bin/env python3
from pathlib import Path
import re, sys
root=Path(__file__).resolve().parents[1]
comp=root/'src/IVANCALC.Eaw.Grasshopper/Components'
files=sorted(p.name for p in comp.glob('*.cs'))
checks=[]
def add(name,ok,detail=''): checks.append((name,bool(ok),detail))
expected={
'EawCalculateComponent.cs','EawDhwRecoverableComponent.cs','EawLightingComponent.cs','EawLinearBridgeComponent.cs',
'EawLocationComponent.cs','EawOpaqueElementComponent.cs','EawOpaqueTableComponent.cs','EawPointBridgeComponent.cs',
'EawProjectComponent.cs','EawReportComponent.cs','EawThermalBridgeComponent.cs','EawVentilationComponent.cs',
'EawWindowComponent.cs','EawWindowTableComponent.cs','EawZoneComponent.cs'}
add('public/helper component file set unchanged',set(files)==expected,f'files={len(files)}')
lighting=(comp/'EawLightingComponent.cs').read_text(encoding='utf-8')
project=(comp/'EawProjectComponent.cs').read_text(encoding='utf-8')
calc=(comp/'EawCalculateComponent.cs').read_text(encoding='utf-8')
report=(comp/'EawReportComponent.cs').read_text(encoding='utf-8')
ghproj=(root/'src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj').read_text(encoding='utf-8')
build=(root/'scripts/BUILD_GHA.bat').read_text(encoding='utf-8')
props=(root/'Directory.Build.props').read_text(encoding='utf-8')
orch=(root/'src/IVANCALC.Eaw.Orchestration/National/AT/At2025EawCalculationOrchestrator.cs').read_text(encoding='utf-8')
request=(root/'src/IVANCALC.Eaw.Orchestration/Contracts/EawCalculationRequest.cs').read_text(encoding='utf-8')
add('EAW Lighting GUID preserved','51e3f54d-63ac-4bbf-a471-3768839049fb' in lighting)
for token in ['Calculation Method','Area Share [%]','Luminaire Construction','Lamp Type','Occupancy Control','Constant-Light System','Emergency Lighting','Specific Connected Power [W/m²]','Declared BelEB [kWh/m²a]','Room-Load Luminaire','Exhaust Air Path','Specific Airflow [m³/(h·W)]']:
    add('Lighting input '+token,token in lighting)
add('Lighting remains in EAW Input','"IVANCALC", "EAW Input"' in lighting)
add('no H5059 transfer GH component',not any('H5059' in name for name in files))
add('Project collects lighting definitions','lightingInputs.Select(x => x.Definition)' in project)
add('Project still one Lighting input','p.AddGenericParameter("Lighting"' in project)
input_block=calc.split('protected override void RegisterInputParams',1)[1].split('protected override void RegisterOutputParams',1)[0]
add('Complete only Project/bridge/Run',all(x in input_block for x in ['p.AddGenericParameter("Project"','p.AddTextParameter("Thermal Bridge Method"','p.AddBooleanParameter("Run Calculation"']) and input_block.count('p.Add')==3)
add('Complete calls central runner','B8110PipelineRunner.Run' in calc)
add('Report H5059 subreport choice','Lighting — H 5059-1' in report)
add('Orchestrator executes H5059 before preparation',orch.find('H 5059 Lighting pre-balance') < orch.find('01 Input preparation'))
add('Request carries typed lighting definitions','IReadOnlyList<EawLightingSystemDefinition> LightingDefinitions' in request)
add('release alpha.2','<Version>0.6.0-alpha.2</Version>' in ghproj and '<VersionSuffix>alpha.2</VersionSuffix>' in props and 'set "VERSION=0.6.0-alpha.2"' in build)
add('orchestration project reference','IVANCALC.Eaw.Orchestration.csproj' in ghproj)
add('single main EAW report category','"IVANCALC", "EAW"' in report)
# Public components must not reintroduce EAW Audit
public_text='\n'.join((comp/f).read_text(encoding='utf-8') for f in files)
add('no EAW Audit category','"EAW Audit"' not in public_text)
failed=[x for x in checks if not x[1]]
lines=[('PASS' if not failed else 'FAIL')+' — IVANCALC EAW v0.6.0-alpha.2 Grasshopper Stage 2 contract audit']
for n,ok,d in checks: lines.append(('PASS' if ok else 'FAIL')+' | '+n+((' | '+d) if d else ''))
lines.append(f'checks={len(checks)} failed={len(failed)}')
text='\n'.join(lines)+'\n'; print(text,end='')
(root/'artifacts/gha-stage2-static-audit.txt').write_text(text,encoding='utf-8')
sys.exit(1 if failed else 0)
