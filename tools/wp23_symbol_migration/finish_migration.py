#!/usr/bin/env python3
"""Finish 8-source-qualified internal renames; preserve all GH public identifiers.
Requires RoslynSymbolRewrite to have completed. Deterministic and fail-closed.
"""
from pathlib import Path
import json,re,sys
root=Path(__file__).resolve().parents[2]
plan=json.loads((Path(__file__).parent/'rename_plan.json').read_text())
nsroot='IVANCALC.Eaw.Grasshopper.Runtime'
for entry in plan:
    old,new=entry['oldName'],entry['newName']
    p=root/entry['declaringFile']
    if not re.search(r'\binternal\s+(?:static\s+)?class\s+'+re.escape(new)+r'\b',p.read_text(encoding='utf-8-sig')):
        raise RuntimeError('Target declaration not found or public: '+new)
    ns=entry.get('namespace')
    if ns:
        t=p.read_text(encoding='utf-8-sig')
        if t.count(f'namespace {nsroot};')!=1:raise RuntimeError('Unexpected namespace: '+str(p))
        t=t.replace(f'namespace {nsroot};',f'namespace {ns};')
        t='using '+nsroot+';\n'+t
        p.write_text(t,encoding='utf-8')
        q=p.parent/ns.split('.')[-1]/(new+'.cs')
        q.parent.mkdir(exist_ok=True,parents=True)
        p.rename(q)
    else:
        pass

imports={
 'src/IVANCALC.Eaw.Grasshopper/Runtime/Coupling/BuildingEnergyCalculationCoordinator.cs':nsroot+'.Coupling',
 'src/IVANCALC.Eaw.Grasshopper/Runtime/Authoring/Systems/CanonicalSystemAuthoringRuntime.cs':nsroot+'.Authoring',
 'src/IVANCALC.Eaw.Grasshopper/Runtime/Authoring/Systems/ZoneAssignmentRuntime.cs':nsroot+'.Authoring',
}
for file,namespace in imports.items():
 p=root/file;t=p.read_text(encoding='utf-8-sig')
 if not t.startswith('using '):raise RuntimeError('Unexpected file preamble '+file)
 t='using '+namespace+';\n'+t
 p.write_text(t,encoding='utf-8')

# Introduce the canonical physical model, preserving a source- and signature-equivalent public legacy adapter.
oldpath=root/'src/IVANCALC.Eaw.Grasshopper/Runtime/Standards/EN15316/En15316Part2LargeRoomEquations.cs'
t=oldpath.read_text(encoding='utf-8-sig')
assert 'public static class StageGEn15316Part2LargeRoomEquations' in t
canonical=t.replace('namespace '+nsroot+';', 'namespace '+nsroot+'.Physics;').replace(
 'public static class StageGEn15316Part2LargeRoomEquations','public static class En15316LargeRoomTemperatureEquations')
newpath=root/'src/IVANCALC.Eaw.Grasshopper/Runtime/Physics/En15316LargeRoomTemperatureEquations.cs'
newpath.parent.mkdir(exist_ok=True)
newpath.write_text(canonical,encoding='utf-8')
oldpath.write_text('''using IVANCALC.Eaw.Grasshopper.Runtime.Physics;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

/// <summary>Binary-compatible historical entry point. New implementation and call sites use
/// En15316LargeRoomTemperatureEquations. Do not delete until downstream public API migration.</summary>
public static class StageGEn15316Part2LargeRoomEquations
{
    public static double StratificationEq6(double roomHeightM, double gradientKPerM)
        => En15316LargeRoomTemperatureEquations.StratificationEq6(roomHeightM, gradientKPerM);

    public static double RadiantEq7(double radiantFactor, double roomHeightM, double specificPowerWPerM2)
        => En15316LargeRoomTemperatureEquations.RadiantEq7(radiantFactor, roomHeightM, specificPowerWPerM2);
}
''',encoding='utf-8')
consumer=root/'src/IVANCALC.Eaw.Grasshopper/Runtime/Standards/EN15316/En15316Part2AnnexBResolver.cs'
s=consumer.read_text(encoding='utf-8-sig')
assert s.count('StageGEn15316Part2LargeRoomEquations.')==2
consumer.write_text('using '+nsroot+'.Physics;\n'+s.replace('StageGEn15316Part2LargeRoomEquations.','En15316LargeRoomTemperatureEquations.'),encoding='utf-8')

print('WP23 R4 semantic domains: 8 internal names + one public canonical implementation with preserved legacy adapter')
