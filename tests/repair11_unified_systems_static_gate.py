#!/usr/bin/env python3
"""Repair11 source contract gate (NOT a .NET/Rhino build or numerical regression)."""
from pathlib import Path
import json, re, sys
root=Path(__file__).resolve().parents[1]
component=(root/'src/IVANCALC.Eaw.Grasshopper/Components/Systems/ZoneManagerAndAssignmentComponents.cs').read_text()
resolver=(root/'src/IVANCALC.Eaw.Grasshopper/Runtime/Authoring/Systems/ZoneAssignmentRuntime.cs').read_text()
physical=(root/'src/IVANCALC.Eaw.Grasshopper/Runtime/Authoring/Systems/PhysicalSystemLibraryRuntime.cs').read_text()
contracts=(root/'src/IVANCALC.Eaw.Grasshopper/Goo/ZoneAssignmentContracts.cs').read_text()
program=(root/'tests/IVANCALC.Eaw.Grasshopper.MonolithicColdLoad.Tests/Program.cs').read_text()
snapshot=json.loads((root/'specification/phase7_23/phase7_23_12_repair11_unified_systems_parameters_monolithic_component_snapshot.json').read_text())
prev=json.loads((root/'specification/phase7_23/phase7_23_12_repair10_complete_dhw_authoring_monolithic_component_snapshot.json').read_text())
checks={
 'six column header':all(x in component for x in ['"Parameter","Effective value","Losses / Effect","Value","Calculation","Origin"']),
 'one normalized UI row': 'private sealed record SystemDisplayRow(' in component and 'new SystemDisplayRow(parameter.Label,parameter.Effective' in component,
 'no duplicated source readout in active table': 'foreach(var value in _owner.HeatingNumericalReadouts(section))' not in component,
 'no OIB reference readout in active table': 'foreach(var value in _owner.DhwReferenceReadouts(section))' not in component,
 'Default reset enabled':'_owner.ActiveSystemBinding() is not null' in component,
 'Default physical authoring':'if(state.IsDefault)return null;\n        string emission' not in component,
 'Default lowest priority binding':'Priority=int.MinValue,Provenance="ZONE_MANAGER_DEFAULT_PROJECT_OVERRIDES"' in component,
 'No duplicated Default physical registry':'SystemSetId!=StageGSystemSetIdentity.Default' in resolver,
 'Default ownership recognition':'System Set \'Default\' (priority' in physical,
 'custom physical-only selection materialized':'hp is not null?ManagedService("Heating",defaultState.Heating):null' in component,
 'default ventilation enabled':'if(state.IsDefault || state.Ventilation' not in component,
 'default lighting enabled':'if(state.IsDefault || state.LightingMethod' not in component,
 'default DHW enabled':'if(state.IsDefault)return null;\n        var value=new EawDhw' not in component,
 'default system assignment still immutable':'if(IsSystemMode){var active=ActiveSystemState();if(active is null||active.IsDefault)return;' in component,
 'default delete still blocked':'if(IsSystemMode){var a=ActiveSystemState();if(a is null||a.IsDefault)return;_systemSets.Remove(a)' in component,
 'heating emitter sourced from numerical payload':'H5056ExactDefaultCatalog.EmitterLossWattsPerSquareMetre(e.EmitterType)' in component,
 'heating control sourced from numerical payload':'H5056ExactDefaultCatalog.RoomControlLossWattsPerSquareMetre(e.RoomControlType)' in component,
 'heating accounting sourced from numerical payload':'H5056ExactDefaultCatalog.HeatingCostAccountingLossWattsPerSquareMetre' in component,
 'heating insulation typed':'public H5056PipeInsulationRatio? HeatingPipeInsulation { get; init; }' in contracts,
 'heating storage numeric':'HeatingStorageAuthoring = c.HeatingStorageLitres' in resolver,
 'heating generator efficiency numeric':'GeneratorEfficiencyAtFullLoad = c.GeneratorEfficiency' in resolver,
 'heat pump f0 numeric':'HeatPumpThermodynamicQualityFactor = c.HeatPumpQualityFactor' in resolver,
 'new parameter serialization write':'StageGSystemSet{i}HeatingHeatPumpF0",s.HeatingHeatPumpF0.Value' in component,
 'new parameter serialization read':'StageGSystemSet{i}HeatingHeatPumpF0")?reader.GetDouble' in component,
 'all section callbacks present':all(x in component for x in ['"HeatingAccounting":ShowStringMenu','"HeatingPipeInsulation":ShowStringMenu','case "HeatingGeneratorEfficiency":case "HeatingGeneratorMaxAvailable":case "HeatingHeatPumpF0":case "HeatingStorageVolume"']),
 'ventilation temperature HR metric':'Temperature and moisture recovery' in component and 'VentSourceValue(key)' in component,
 'ventilation SFP metric':'Supply / extract SFP' in component,
 'DHW storage metric':'Storage standing loss' in component,
 'cooling H5058 metric':'H5058: distribution losses, static/RLT pump auxiliaries' in component,
 'lighting H5059 metric':'H5059 Tables 2–3; yearly BelEB after control/daylight/usage' in component,
 'preserved count 133':snapshot['concreteComponentCount']==prev['concreteComponentCount']==133,
 'preserved component identities':snapshot['concreteComponentTypes']==prev['concreteComponentTypes'],
 'strict measured source census':snapshot['sourceTypeCount']==1939,
 'Repair11 cold load selected':'File.Exists(phase72312Repair11Census)' in program and 'PHASE7.23.12-REPAIR11-UNIFIED-SYSTEM-PARAMETERS-SOURCE-CANDIDATE' in program,
 'legacy Repair10 census retained':'phase72312Repair10Census' in program,
 'source-defined count strict': 'sourceDefinedTypes.Length != declaredSourceTypeCount' in program,
 'GUID check retained':'component GUID' in program.lower() or 'ComponentGuid' in program,
}
failed=[name for name,ok in checks.items() if not ok]
for name,ok in checks.items():print(('PASS' if ok else 'FAIL')+': '+name)
print(f'Repair11 static gate: {len(checks)-len(failed)}/{len(checks)} PASS')
sys.exit(1 if failed else 0)
