from pathlib import Path
root=Path(__file__).resolve().parents[1]
snapshot_path=root/'specification/phase7_23/phase7_23_9_physical_system_library_monolithic_component_snapshot.json'
import json
snapshot=json.loads(snapshot_path.read_text(encoding='utf-8'))
checks={
"7.23.9 cold-load census": snapshot_path.exists() and snapshot.get("sourceTypeCount")==1896 and snapshot.get("assemblyTypeCount")==2974 and snapshot.get("concreteComponentCount")==133,
"library contracts": "record EawPhysicalSystemLibrary" in (root/'src/IVANCALC.Eaw.Grasshopper/Goo/PhysicalSystemLibraryContracts.cs').read_text(),
"immutable builtins": "bool ReadOnly" in (root/'src/IVANCALC.Eaw.Grasshopper/Goo/PhysicalSystemLibraryContracts.cs').read_text(),
"project instances": "record EawPhysicalSystemInstance" in (root/'src/IVANCALC.Eaw.Grasshopper/Goo/PhysicalSystemLibraryContracts.cs').read_text(),
"plan seam": "PhysicalSystemLibrary" in (root/'src/IVANCALC.Eaw.Grasshopper/Goo/ZoneAssignmentContracts.cs').read_text(),
"runtime resolver": "StageGPhysicalSystemLibraryRuntime.Resolve" in (root/'src/IVANCALC.Eaw.Grasshopper/Runtime/Authoring/Systems/ZoneAssignmentRuntime.cs').read_text(),
"preset catalog source": "StageDSystemPresetCatalog.HeatingIds" in (root/'src/IVANCALC.Eaw.Grasshopper/Runtime/Authoring/Systems/PhysicalSystemLibraryRuntime.cs').read_text(),
"no inherit fabrication": "sparse INHERIT is not a physical-system instance" in (root/'src/IVANCALC.Eaw.Grasshopper/Runtime/Authoring/Systems/PhysicalSystemLibraryRuntime.cs').read_text(),
"ui provenance": "ActivePhysicalTemplateOrigin" in (root/'src/IVANCALC.Eaw.Grasshopper/Components/Systems/ZoneManagerAndAssignmentComponents.cs').read_text(),
}
for k,v in checks.items(): print(('PASS' if v else 'FAIL'),k)
if not all(checks.values()): raise SystemExit(1)
print(f"PHASE 7.23.9 STATIC GATE: {len(checks)}/{len(checks)} PASS")
