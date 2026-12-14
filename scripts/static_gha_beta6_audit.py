#!/usr/bin/env python3
from __future__ import annotations
from pathlib import Path
import re, sys

root = Path(sys.argv[1]).resolve() if len(sys.argv) > 1 else Path(__file__).resolve().parents[1]
gh = root / 'src' / 'IVANCALC.Eaw.Grasshopper'
checks: list[tuple[str,bool,str]] = []

def add(name, ok, detail=''):
    checks.append((name, bool(ok), detail))

def text(rel):
    return (root / rel).read_text(encoding='utf-8')

auto = text('src/IVANCALC.Eaw.Grasshopper/Support/AutoControllerFactory.cs')
add('Value Lists clear GH defaults', 'list.ListItems.Clear()' in auto)
add('Default One/Two/Three/Four not authored by IVANCALC', not any(x in auto for x in ['"One"', '"Two"', '"Three"', '"Four"']))

ghdata = text('src/IVANCALC.Eaw.Grasshopper/Support/GhData.cs')
add('Typed EawGhContainer<T> exists', 'class EawGhContainer<T>' in ghdata and 'public T Value' in ghdata)
add('Typed unwrap path exists', 'Unwrap<T>' in ghdata or 'TryGetWrapped<T>' in ghdata)

required = [
 'Components/EawLocationComponent.cs', 'Components/EawVentilationComponent.cs',
 'Components/EawThermalBridgeComponent.cs', 'Components/EawOpaqueTableComponent.cs',
 'Components/EawWindowTableComponent.cs', 'Components/EawAuditStageComponents.cs',
 'Support/LocationNameResolver.cs', 'Support/TemperatureCorrectionCatalog.cs',
 'Support/B8110PipelineRunner.cs', 'Support/EawReportFormatter.cs'
]
for rel in required:
    add('Exists: ' + rel, (gh / rel).exists())

proj = text('src/IVANCALC.Eaw.Grasshopper/Components/EawProjectComponent.cs')
# Only RegisterInputParams area should be checked; output intentionally exposes inferred category.
input_block = proj.split('protected override void RegisterInputParams',1)[1].split('protected override void RegisterOutputParams',1)[0]
add('Project has no Building Category input', 'Building Category' not in input_block)
add('Project has no KGNR manual input', 'AddIntegerParameter("KG' not in input_block and 'AddTextParameter("KG' not in input_block)
add('Project takes dedicated Location input', 'AddGenericParameter("Location"' in input_block)
add('Project takes dedicated Ventilation input', 'AddGenericParameter("Ventilation"' in input_block)
add('Project infers building category', 'TryInferBuildingCategory' in proj)

calc = text('src/IVANCALC.Eaw.Grasshopper/Components/EawCalculateComponent.cs')
add('Complete calculator uses Report output', 'AddTextParameter("Report"' in calc)
add('No ResultJSON output in complete calculator', 'ResultJSON' not in calc and 'Result JSON' not in calc)
for opaque_label in ['Eq48','Eq62','Eq88','Eq91','Eq95']:
    add(f'No opaque selector label {opaque_label}', opaque_label not in calc)

pipeline = text('src/IVANCALC.Eaw.Grasshopper/Support/B8110PipelineRunner.cs')
add('Opaque solar inputs forwarded to production solar kernel', 'opaqueSolarInputs: input.OpaqueSolarInputs' in pipeline)

zone = text('src/IVANCALC.Eaw.Grasshopper/Components/EawZoneComponent.cs')
add('Zone reports effective heat capacity', 'Effective Heat Capacity' in zone and ('fBW' in zone or 'f_BW' in zone))
add('Zone reports usage-profile effects', 'USAGE PROFILE' in zone and 'Hygienic' in zone)

vent = text('src/IVANCALC.Eaw.Grasshopper/Components/EawVentilationComponent.cs')
add('Ventilation reports n50 -> nInf', 'n50' in vent and 'nInf' in vent and 'AIR TIGHTNESS -> INFILTRATION' in vent)
add('Ventilation reports summer bypass', 'Summer bypass' in vent)
add('Ventilation reports night ventilation', 'NIGHT VENTILATION' in vent)

opaque = text('src/IVANCALC.Eaw.Grasshopper/Components/EawOpaqueElementComponent.cs')
window = text('src/IVANCALC.Eaw.Grasshopper/Components/EawWindowComponent.cs')
add('Opaque has no arbitrary fH/fC input', 'AddNumberParameter("Heating Temperature Correction' not in opaque and 'AddNumberParameter("Cooling Temperature Correction' not in opaque)
add('Window has no arbitrary fH/fC input', 'AddNumberParameter("Heating Temperature Correction' not in window and 'AddNumberParameter("Cooling Temperature Correction' not in window)
add('Opaque reports ZON/fop', 'ZON' in opaque and 'fop' in opaque)
add('Window reports shading activation/effective g', 'activation' in window.lower() and 'effective cooling g' in window.lower())

bridges = text('src/IVANCALC.Eaw.Grasshopper/Components/EawThermalBridgeComponent.cs')
add('Unified bridge supports linear and point', 'Linear' in bridges and 'Point' in bridges)
for legacy in ['EawLinearBridgeComponent.cs','EawPointBridgeComponent.cs']:
    lt = text('src/IVANCALC.Eaw.Grasshopper/Components/' + legacy)
    add('Legacy bridge hidden: ' + legacy, 'GH_Exposure.hidden' in lt)

audit = text('src/IVANCALC.Eaw.Grasshopper/Components/EawAuditStageComponents.cs')
stages = sorted(set(int(x) for x in re.findall(r'class EawAudit(\d{2})', audit)))
add('12 audit-stage components', stages == list(range(1,13)), f'found {stages}')
add('Audit reports use Report name', audit.count('"Report", "Report"') >= 12)

# Component GUID uniqueness across all source files.
guid_re = re.compile(r'ComponentGuid\s*=>\s*new\("([0-9a-fA-F-]{36})"\)')
guids=[]
for p in (gh/'Components').glob('*.cs'):
    guids += [(g.lower(),p.name) for g in guid_re.findall(p.read_text(encoding='utf-8'))]
seen={}; dup=[]
for g,p in guids:
    if g in seen: dup.append((g,seen[g],p))
    else: seen[g]=p
add('Component GUID uniqueness', not dup, str(dup) if dup else f'{len(guids)} GUIDs')

props=text('Directory.Build.props')
csproj=text('src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj')
add('Package version beta.6', '<VersionSuffix>beta.6</VersionSuffix>' in props and '<Version>0.4.0-beta.6</Version>' in csproj)
add('GHA output name beta.6', 'IVANCALC.Eaw-0.4.0-beta.6-rhino8-net8.gha' in csproj)

# Lightweight source balance check (not a compiler): catches accidental truncation/unbalanced braces after stripping strings/comments approximately.
def balanced(path: Path):
    s=path.read_text(encoding='utf-8')
    # remove verbatim/regular strings, chars, line/block comments approximately
    s=re.sub(r'@"(?:[^"]|"")*"', '""', s, flags=re.S)
    s=re.sub(r'\$?"(?:\\.|[^"\\])*"', '""', s, flags=re.S)
    s=re.sub(r"'(?:\\.|[^'\\])'", "''", s)
    s=re.sub(r'/\*.*?\*/', '', s, flags=re.S)
    s=re.sub(r'//.*', '', s)
    return s.count('{')==s.count('}') and s.count('(')==s.count(')') and s.count('[')==s.count(']')
new_cs=list(gh.rglob('*.cs'))
bad=[str(p.relative_to(root)) for p in new_cs if not balanced(p)]
add('Grasshopper source delimiter balance', not bad, str(bad) if bad else f'{len(new_cs)} files')

passed=sum(ok for _,ok,_ in checks)
print('IVANCALC EAW beta.6 Grasshopper transparent-audit static audit')
print('='*72)
for name,ok,detail in checks:
    print(f"{'PASS' if ok else 'FAIL':4} | {name}" + (f' | {detail}' if detail else ''))
print('-'*72)
print(f'Checks: {len(checks)}')
print(f'Passed: {passed}')
print(f'Failed: {len(checks)-passed}')
if passed != len(checks):
    sys.exit(1)
print('STATUS: PASS')
