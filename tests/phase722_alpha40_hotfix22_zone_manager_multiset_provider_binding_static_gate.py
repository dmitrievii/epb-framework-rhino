from pathlib import Path
root=Path(__file__).resolve().parents[1]
comp=(root/'src/IVANCALC.Eaw.Grasshopper/Components/Systems/ZoneManagerAndAssignmentComponents.cs').read_text(encoding='utf-8')
contracts=(root/'src/IVANCALC.Eaw.Grasshopper/Goo/ZoneAssignmentContracts.cs').read_text(encoding='utf-8')
runtime=(root/'src/IVANCALC.Eaw.Grasshopper/Runtime/Authoring/Systems/ZoneAssignmentRuntime.cs').read_text(encoding='utf-8')
providers=(root/'src/IVANCALC.Eaw.Grasshopper/Runtime/Building/Context/IndoorConditionsProviders.cs').read_text(encoding='utf-8')
checks={
'provider-neutral binding contract':'record EawZoneUseBinding' in contracts,
'AT2025 provider':'"AT2025"' in providers and 'At2025UsageProfileService' in providers,
'SIA2024 provider':'"SIA2024"' in providers and 'Sia2024UserCodeProfileLibrary' in providers,
'no EN16798 active provider':'ProviderIds { get; } = new[]{"AT2025","SIA2024"}' in providers,
'functional sets output':('"Zone Sets","Zone Sets"' in comp) or ('"Functional Sets","Functional Sets"' in comp),
'use bindings output':'"Use Bindings","Use Bindings"' in comp,
'unassigned output':'"Unassigned Set","Unassigned"' in comp,
'compact fixed row viewport':('private const int RowCount=11' in comp) or ('private const int RowCount = 11' in comp),
'AT/SIA selectors':'StageGIndoorConditionsProviders.ProviderIds' in comp,
'zone override terminology':'"Zone Set","Zone Set"' in comp and '"Indoor Conditions","Indoor Conditions"' in comp,
'default terminology':'"Default Indoor Conditions","Default Indoor Conditions"' in comp,
'known ventilation semantic colors':'"NATURAL"=>Color.SeaGreen' in comp and '"MECHANICAL_AIR_RENEWAL"=>Color.SteelBlue' in comp,
'use bindings below sparse overrides':('bindingPriority=int.MinValue+1' in runtime) or ('ManagerLayer = 1' in runtime and 'ExplicitOverrideLayer = 2' in runtime),
'heating DHW fail closed retained':'EAW-STAGEG-ASSIGN-033' in runtime and 'SHARED_HEATING_GENERATOR' in runtime,
}
failed=[name for name,ok in checks.items() if not ok]
for name,ok in checks.items(): print(('PASS ' if ok else 'FAIL ')+name)
if failed: raise SystemExit('HOTFIX22 STATIC GATE FAIL: '+', '.join(failed))
print(f'HOTFIX22 STATIC GATE PASS: {len(checks)} checks')
