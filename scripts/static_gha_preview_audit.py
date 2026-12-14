from pathlib import Path
import re, xml.etree.ElementTree as ET, json, hashlib
root=Path(__file__).resolve().parents[1]
gh=root/'src/IVANCALC.Eaw.Grasshopper'
errors=[]
required=[
 'Components/EawZoneComponent.cs','Components/EawOpaqueElementComponent.cs','Components/EawWindowComponent.cs',
 'Components/EawLinearBridgeComponent.cs','Components/EawPointBridgeComponent.cs','Components/EawProjectComponent.cs',
 'Components/EawCalculateComponent.cs','Support/AutoControllerFactory.cs','Assembly/ManagedDependencyBootstrapper.cs',
 'IVANCALC.Eaw.Grasshopper.csproj'
]
for rel in required:
    if not (gh/rel).exists(): errors.append('missing '+rel)
try:
    ET.parse(gh/'IVANCALC.Eaw.Grasshopper.csproj')
except Exception as e: errors.append('invalid csproj XML: '+str(e))
csproj=(gh/'IVANCALC.Eaw.Grasshopper.csproj').read_text(encoding='utf-8')
for token in ['net8.0-windows','<TargetExt>.gha</TargetExt>','SelfContainedGhaBuild','IVANCALC.Eaw.Core.dll','IVANCALC.Eaw.Normative.At2025.dll','IVANCALC.Eaw.Serialization.dll']:
    if token not in csproj: errors.append('csproj token missing: '+token)
if 'RhinoCommon.dll' in csproj: errors.append('RhinoCommon must not be embedded')
components=sorted((gh/'Components').glob('*.cs'))
guids=[]
rows=[]
for f in components:
    s=f.read_text(encoding='utf-8')
    m=re.search(r'ComponentGuid\s*=>\s*new\("([0-9a-fA-F-]{36})"\)',s)
    if not m: errors.append(f'{f.name}: ComponentGuid missing')
    else: guids.append(m.group(1).lower())
    controls=len(re.findall(r'AutoControllerFactory\.(?:Slider|ValueList|Toggle|Panel|OutputPanel)\(',s))
    rows.append((f.name,controls))
    if f.name != 'EawCalculateComponent.cs' and 'AddedToDocument' not in s:
        errors.append(f'{f.name}: AddedToDocument missing')
if len(set(guids)) != len(guids): errors.append('duplicate component GUID')
calc=(gh/'Components/EawCalculateComponent.cs').read_text(encoding='utf-8')
for token in ['B8110GeometryCalculator','B8110TransmissionConductanceCalculator','B8110VentilationConductanceCalculator','B8110MonthlyHeatLossCalculator','B8110InternalHeatGainCalculator','B8110SolarHeatGainCalculator','B8110TotalHeatGainCalculator','B8110ThermalStorageCalculator','B8110MonthlyDemandCalculator','EawReportFormatter.Success','OutputPanel']:
    if token not in calc: errors.append('calculate pipeline token missing: '+token)
project=(gh/'Components/EawProjectComponent.cs').read_text(encoding='utf-8')
for token in ['GetLocationByCadastralCommunityNumber','AirTightnessDefinition','VentilationDefinition','ComputeCanonicalProjectSha256']:
    if token not in project: errors.append('project token missing: '+token)
for rel in ['build.bat','install.bat','scripts/BUILD_GHA.bat','scripts/INSTALL_GHA.bat','scripts/STAGE_GHA_PAYLOAD.ps1','GRASSHOPPER_QUICK_START.md']:
    if not (root/rel).exists(): errors.append('missing build/install file: '+rel)
# crude but useful delimiter preflight
for f in sorted(gh.rglob('*.cs')):
    s=f.read_text(encoding='utf-8')
    if s.count('{') != s.count('}'):
        errors.append(f'{f.relative_to(root)}: unbalanced brace count {s.count(chr(123))} != {s.count(chr(125))}')
# solution registration
sln=(root/'IVANCALC.Eaw.sln').read_text(encoding='utf-8')
if 'IVANCALC.Eaw.Grasshopper' not in sln: errors.append('Grasshopper project not registered in solution')
# write inventory
inv=root/'artifacts/component-inventory.csv'
inv.write_text('component_file,automatic_controller_calls\n'+'\n'.join(f'{a},{b}' for a,b in rows)+'\n',encoding='utf-8')
out=root/'artifacts/gha-preview-static-audit.txt'
lines=['IVANCALC EAW v0.4.0-beta.5 GHA PREVIEW STATIC AUDIT']
if errors:
    lines += ['STATUS: FAIL',''] + errors
else:
    lines += [
        'STATUS: PASS','',
        f'Grasshopper components: {len(components)}',
        f'Unique component GUIDs: {len(set(guids))}',
        f'Grasshopper C# files: {len(list(gh.rglob("*.cs")))}',
        f'Automatic controller calls: {sum(x[1] for x in rows)}',
        'Target framework: net8.0-windows',
        'Target extension: .gha',
        'Embedded managed dependencies: 3',
        'Root build.bat: present',
        'Root install.bat: present',
        'Automatic calculation report panel: present',
        '',
        'NOTE: this is a source/static preflight only. The packaging environment has no dotnet SDK or Rhino/Grasshopper runtime; compilation and runtime loading are not claimed.'
    ]
out.write_text('\n'.join(lines)+'\n',encoding='utf-8')
print(out.read_text())
raise SystemExit(1 if errors else 0)
