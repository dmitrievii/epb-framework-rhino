#!/usr/bin/env python3
from __future__ import annotations
from pathlib import Path
import json
import re
import sys
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[1]
FAIL: list[str] = []
PASS: list[str] = []

def text(rel: str) -> str:
    p = ROOT / rel
    if not p.is_file():
        FAIL.append(f"missing file: {rel}")
        return ""
    return p.read_text(encoding="utf-8")

def require(name: str, cond: bool, detail: str = "") -> None:
    (PASS if cond else FAIL).append(name + (f" — {detail}" if detail else ""))

def has(rel: str, *needles: str) -> None:
    s = text(rel)
    for n in needles:
        require(f"{rel}: contains {n}", n in s)

def balanced_csharp(source: str) -> tuple[bool, str]:
    # Lightweight lexical gate: ignore comments and ordinary/verbatim strings/chars, then require
    # balanced (), [], {}. This is deliberately not represented as a compiler. The pre-existing
    # ValueList helper has nested quoted strings inside an interpolation expression, which this
    # tiny scanner intentionally does not parse; replace only that known one-line helper body.
    source = re.sub(r'^\s*private static EawValueListItemSpec Item\([^\n]*$',
                    '    private static EawValueListItemSpec Item_PLACEHOLDER;', source, flags=re.M)
    stack: list[tuple[str,int]] = []
    pairs = {')':'(', ']':'[', '}':'{'}
    i, n = 0, len(source)
    line = 1
    state = 'code'
    while i < n:
        c = source[i]
        d = source[i+1] if i+1 < n else ''
        if c == '\n': line += 1
        if state == 'line':
            if c == '\n': state = 'code'
            i += 1; continue
        if state == 'block':
            if c == '*' and d == '/': state='code'; i += 2; continue
            i += 1; continue
        if state == 'char':
            if c == '\\': i += 2; continue
            if c == "'": state='code'
            i += 1; continue
        if state == 'str':
            if c == '\\': i += 2; continue
            if c == '"': state='code'
            i += 1; continue
        if state == 'verb':
            if c == '"' and d == '"': i += 2; continue
            if c == '"': state='code'
            i += 1; continue
        # code
        if c == '/' and d == '/': state='line'; i += 2; continue
        if c == '/' and d == '*': state='block'; i += 2; continue
        if c == "'": state='char'; i += 1; continue
        if c == '@' and d == '"': state='verb'; i += 2; continue
        if c == '$' and d == '@' and i+2 < n and source[i+2] == '"': state='verb'; i += 3; continue
        if c == '@' and d == '$' and i+2 < n and source[i+2] == '"': state='verb'; i += 3; continue
        if c == '$' and d == '"': state='str'; i += 2; continue
        if c == '"': state='str'; i += 1; continue
        if c in '([{': stack.append((c,line))
        elif c in ')]}':
            if not stack or stack[-1][0] != pairs[c]:
                return False, f"mismatched {c} at line {line}"
            stack.pop()
        i += 1
    if state in {'block','char','str','verb'}:
        return False, f"unterminated lexical state {state}"
    if stack:
        return False, f"unclosed {stack[-1][0]} from line {stack[-1][1]}"
    return True, "balanced lexical delimiters"

# 1) Trim-aware curved windows and downstream orientation.
geo_rel = 'src/IVANCALC.Eaw.BuildingCreator.Rhino/GeometryAlgorithms.cs'
geo = text(geo_rel)
for needle in ['FindTrimAwareUvPatch', 'EstimateTrimAwareUvArea', 'TrimAwareIsoCurve', 'face.Split(cutters',
               'AddIso(1, rect.MinX, du)', 'AddIso(0, rect.MinY, dv)',
               'if (exactArea > desiredArea * 1.10) continue;']:
    require(f'curved windows: {needle}', needle in geo)
start = geo.find('private static Brep? FindTrimAwareUvPatch')
end = geo.find('private static double UvCellNormalSpreadDegrees', start)
block = geo[start:end] if start >= 0 and end > start else ''
require('curved windows: finalist-only exact geometry block resolved', bool(block))
require('curved windows: no per-candidate BrepBrep intersection loop', 'Intersection.BrepBrep' not in block and 'IntersectsAny' not in block)
require('curved windows: UV blocker bbox scale hoisted', block.count('blocker.GetBoundingBox(true)') <= 1)
require('curved windows: nullable occupied UV rect is explicitly unwrapped after null guard',
        'occupiedUv.Add(occupiedRect.Value);' in geo and 'occupiedUv.Add(occupiedRect);' not in geo)

has('src/IVANCALC.Eaw.BuildingCreator.Core/ModelContracts.cs', 'public double TiltDegrees', 'public double AzimuthDegrees')
has('src/IVANCALC.Eaw.BuildingIntegration/Building/BuildingPhysicsIntegration.cs', 'element.AzimuthDegrees', 'element.TiltDegrees')

# 2) Independent generator identity must survive service-topology preset routing.
p43_rel = 'src/IVANCALC.Eaw.Grasshopper/Runtime/Host/BuildingModelComponentRuntime.cs'
p43 = text(p43_rel)
for needle in ['var generatorClassification = definition.GeneratorClassification;',
               'productionGeneratorRouteChanged',
               'if (productionGeneratorRouteChanged || generatorClassification is null)',
               'GeneratorClassification = generatorClassification']:
    require(f'carrier routing: {needle}', needle in p43)
renewable_tail = p43[p43.find('private static void ApplyRenewableRoutes'):p43.find('private static', p43.find('private static void ApplyRenewableRoutes')+20)]
require('carrier routing: no unconditional final metadata overwrite',
        'GeneratorClassification = new H5056GeneratorClassification(finalMetadata' not in renewable_tail)

# 3) Ventilation-fan provenance remains inside H5056 total but is separately carried to H5050.
has('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056HeatingDhwContracts.cs', 'VentilationFanAuxiliaryElectricity')
has('src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056RltCoupling.cs',
    'AuxiliaryEnergyHeating = Sum(ledger.AuxiliaryEnergyHeating, fan.Energy)',
    'VentilationFanAuxiliaryElectricity = Sum(ledger.VentilationFanAuxiliaryElectricity, fan.Energy)')
h5050_rel = 'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5050_1_2025/H5050EnergyFlowFactory.cs'
h5050 = text(h5050_rel)
for needle in ['ClampSubset(zone.Ledger.VentilationFanAuxiliaryElectricity, aux)',
               'H5050EnergyUse.Ventilation, H5050EnergyCarrier.Electricity, ventilationFanAux',
               'H5050EnergyUse.HeatingAuxiliary, H5050EnergyCarrier.Electricity, heatingDhwSystemAux']:
    require(f'ventilation provenance: {needle}', needle in h5050)

# 4) PV Brep/BrepFace geometry and explicit diagnostics.
p42 = text('src/IVANCALC.Eaw.Grasshopper/Runtime/Building/Geometry/GrasshopperGeometryAndFingerprintInfrastructure.cs')
for needle in ['GetProperty("Faces"', 'DuplicateFace', 'ResolveRepresentativeNormal', 'OrientationIsReversed']:
    require(f'PV Brep adapter: {needle}', needle in p42)
require('PV surface diagnostics: explicit REN-401', 'EAW-GH-REN-401' in p43)
require('PV surface diagnostics: generic no-valid-surface throw removed', 'throw new ArgumentException($"No valid {label} surface' not in p43)

# 5) Orientation Rose uses semantic surface class, not impossible signed tilt.
p44 = text('src/IVANCALC.Eaw.Grasshopper/Runtime/National/AT/AustrianEnergyAssessmentCoordinator.cs')
for needle in ['SurfaceClass.Equals("Roof"', 'SurfaceClass.Equals("Floor over outdoor"', 'SurfaceClass.Equals("Window"', 'SurfaceClass.Equals("Wall"']:
    require(f'orientation rose: {needle}', needle in p44)

# 6) Charts requested by the user + stack labels + all former summary metrics.
chart_rel = 'src/IVANCALC.Eaw.Grasshopper/Components/Results/EnergyChartsComponent.cs'
charts = text(chart_rel)
for needle in ['"PV Flows"', '"Environmental Indicators"', '"Summary Indicators"', 'DrawSegmentValue',
               '"PV grid out (technical)"', '"PV export (legal)"', '"Primary non-renewable"',
               '"Primary renewable"', '"CO₂e uncompensated"', '"CO₂e offset by PV"', '"PV SCR"', '"PV SSR"',
               '"Mechanical ventilation motors"', '"Heating/DHW system auxiliaries"']:
    require(f'charts: {needle}', needle in charts)
summary_metrics = ['HWB','KB','HEB','HTEB','KEB','KTEB','BelEB','BefEB','EEB','PEB','PEBnr','PEBr',
                   'CO2eq','PVExport','PVGeneration','PVSelfConsumed','PVTechnicalExport','GridElectricityImport','CO2eqTechnical']
for metric in summary_metrics:
    require(f'charts summary mirrors metric {metric}', f'"{metric}"' in charts)
require('charts summary includes compliance', 'scenario.AutomaticCompliance' in charts)

# 7) Simplified workflow does not instantiate standalone Result Summary.
workflow = text('src/IVANCALC.Eaw.Grasshopper/Components/Calculation/EawCreateWorkflowComponent.cs')
require('standard workflow count is 10', 'public const int StandardComponentCount = 10;' in workflow)
# Limit check to the StandardNodes declaration, since advanced/manual library can retain Summary.
ns = workflow.find('private static readonly Node[] StandardNodes')
ls = workflow.find('private static readonly Link[] Links', ns)
standard_nodes = workflow[ns:ls]
require('standard workflow omits Result Summary node', 'eaw.result.summary' not in standard_nodes)

# 8) Release metadata.
has('src/IVANCALC.Eaw.Grasshopper/Runtime/Host/EawGrasshopperRuntimeInfo.cs',
    '0.6.0-alpha.93-phase6.10-curved-window-carrier-pv-environmental-charts-repair')
has('src/IVANCALC.Eaw.BuildingCreator.Core/ModelContracts.cs', '0.1.0-alpha.9')

# Frozen Grasshopper contract fingerprint must match the five embedded Phase-4 contract files.
import hashlib
contract_names = sorted(['grasshopper_clean_runtime_policy_v1.json','grasshopper_component_contract_v1.json',
                         'grasshopper_enum_contract_v1.json','grasshopper_serialization_contract_v1.json',
                         'grasshopper_typed_goo_contract_v1.json'])
h = hashlib.sha256()
for name in contract_names:
    h.update(name.encode()); h.update(b'\0'); h.update((ROOT/'specification/phase4'/name).read_bytes())
expected_fp = h.hexdigest()
runtime_info = text('src/IVANCALC.Eaw.Grasshopper/Runtime/Host/EawGrasshopperRuntimeInfo.cs')
m = re.search(r'CoreContractFingerprint = "([0-9a-f]{64})"', runtime_info)
require('Grasshopper frozen contract fingerprint matches', m is not None and m.group(1) == expected_fp, expected_fp)

# JSON/XML parse gates.
json_files = list((ROOT/'specification').rglob('*.json'))
json_ok = True
for p in json_files:
    try: json.loads(p.read_text(encoding='utf-8'))
    except Exception as e:
        json_ok=False; FAIL.append(f'JSON parse: {p.relative_to(ROOT)} — {e}')
require('all specification JSON parses', json_ok, f'{len(json_files)} files')
try:
    ET.parse(ROOT/'src/IVANCALC.Eaw.Grasshopper/IVANCALC.Eaw.Grasshopper.csproj')
    require('Grasshopper csproj XML parses', True)
except Exception as e:
    require('Grasshopper csproj XML parses', False, str(e))

# Lexical delimiter gate for every modified C# source file.
modified = [
 'src/IVANCALC.Eaw.BuildingCreator.Core/ModelContracts.cs',
 'src/IVANCALC.Eaw.BuildingCreator.Rhino/BuildingCreatorEngine.cs',
 'src/IVANCALC.Eaw.BuildingCreator.Rhino/GeometryAlgorithms.cs',
 'src/IVANCALC.Eaw.BuildingIntegration/Building/BuildingPhysicsIntegration.cs',
 'src/IVANCALC.Eaw.Grasshopper/Components/Calculation/EawCreateWorkflowComponent.cs',
 'src/IVANCALC.Eaw.Grasshopper/Components/Results/EnergyChartsComponent.cs',
 'src/IVANCALC.Eaw.Grasshopper/Runtime/Building/Geometry/GrasshopperGeometryAndFingerprintInfrastructure.cs',
 'src/IVANCALC.Eaw.Grasshopper/Runtime/Host/BuildingModelComponentRuntime.cs',
 'src/IVANCALC.Eaw.Grasshopper/Runtime/National/AT/AustrianEnergyAssessmentCoordinator.cs',
 'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5050_1_2025/H5050EnergyFlowFactory.cs',
 'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056HeatingDhwContracts.cs',
 'src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5056_1_2025/H5056RltCoupling.cs',
]
for rel in modified:
    ok, detail = balanced_csharp(text(rel))
    require(f'C# lexical structure: {rel}', ok, detail)

print('PHASE 6.10 SOURCE GATE')
print(f'PASS checks: {len(PASS)}')
for x in PASS: print('  PASS', x)
if FAIL:
    print(f'FAIL checks: {len(FAIL)}')
    for x in FAIL: print('  FAIL', x)
    sys.exit(1)
print('Status: PASS (source/static only; this is NOT a .NET/Rhino compile/runtime certification)')
