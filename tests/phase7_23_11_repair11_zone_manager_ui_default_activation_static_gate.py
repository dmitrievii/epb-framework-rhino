from pathlib import Path
import re, sys
ROOT=Path(__file__).resolve().parents[1]
manager=(ROOT/'src/IVANCALC.Eaw.Grasshopper/Components/Systems/ZoneManagerAndAssignmentComponents.cs').read_text(encoding='utf-8')
stageg=(ROOT/'tests/IVANCALC.Eaw.Grasshopper.Phase722.StageG1.Tests/Program.cs').read_text(encoding='utf-8')
checks=[]
def ck(name, cond): checks.append((name,bool(cond)))

ck('fresh Functional selection remains inactive','private string? _activeSetName=null;' in manager)
ck('fresh System selection remains inactive','private string? _activeSystemSetName=null;' in manager)
ck('Default is explicitly activatable in either mode',
   'if(_systemSets.Any(x=>x.Name==name))' in manager and
   'else if(_sets.Any(x=>x.Name==name))' in manager and
   'state.IsDefault?null:' not in manager)
ck('normalization only clears stale selections',
   'if(_activeSetName is not null&&ActiveFunctionalState() is null)_activeSetName=null;' in manager and
   'if(_activeSystemSetName is not null&&ActiveSystemState() is null)_activeSystemSetName=null;' in manager)
ck('new/missing persisted selection remains inactive',
   'StageGActiveSet")?NullIfEmpty(reader.GetString("StageGActiveSet")):null' in manager and
   'StageGActiveSystemSet")?NullIfEmpty(reader.GetString("StageGActiveSystemSet")):null' in manager)
ck('custom delete returns editor to inactive',
   '_systemSets.Remove(a);_activeSystemSetName=null;' in manager and
   '_sets.Remove(a);_activeSetName=null;' in manager)

m=re.search(r'private const float MinPanelHeight = ([0-9.]+)f;',manager)
min_h=float(m.group(1)) if m else 0
ck('panel has safe minimum height for full Systems editor', min_h>=480)
ck('initial layout uses minimum panel height','Math.Max(900, _panelWidth), MinPanelHeight)' in manager)
ck('adaptive layout cannot shrink below minimum',
   'Math.Max(MinPanelHeight, visibleBottom - _component.Top - 18f)' in manager and
   'Math.Max(MinPanelHeight, Math.Min(availableHeight, contentHeight))' in manager)
ck('minimum contains lowest physical control', min_h >= 274+160+18+20)

# Every visible interactive family must still have an explicit click route.
handlers={
 'mode tabs': ['_tabFunctional.Contains(point)','_tabSystems.Contains(point)'],
 'service tabs': ['_serviceHeating.Contains(point)','_serviceCooling.Contains(point)','_serviceVentilation.Contains(point)'],
 'physical tabs': ['_tabEmissions.Contains(point)','_tabCircuits.Contains(point)','_tabPlants.Contains(point)','_tabGenerators.Contains(point)','_tabAirTreatment.Contains(point)','_tabAdvanced.Contains(point)'],
 'set commands': ['_add.Contains(point)','_rename.Contains(point)','_delete.Contains(point)','_deactivate.Contains(point)'],
 'set row activation': ['_owner.ActivateSet(row.Name)'],
 'functional binding': ['_provider.Contains(point)','_profile.Contains(point)','_scenario.Contains(point)'],
 'system binding': ['_priority.Contains(point)','_heating.Contains(point)','_cooling.Contains(point)','_ventilation.Contains(point)','_dhw.Contains(point)'],
 'physical editor': ['_layerEdit.Contains(point)','_controlEdit.Contains(point)','_templateInfo.Contains(point)'],
 'zone selection': ['_all.Contains(point)','_none.Contains(point)','_invert.Contains(point)'],
 'zone menus': ['_viewButton.Contains(point)','_scopeButton.Contains(point)','_filterButton.Contains(point)'],
 'set scrollbar': ['_setScrollThumb.Contains(point)','_setScrollUp.Contains(point)','_setScrollDown.Contains(point)','_setScrollTrack.Contains(point)'],
 'zone scrollbar': ['_scrollThumb.Contains(point)','_scrollUp.Contains(point)','_scrollDown.Contains(point)','_scrollTrack.Contains(point)'],
}
for family,tokens in handlers.items(): ck(f'click route: {family}',all(t in manager for t in tokens))

ck('Functional Default profile edit has runtime regression coverage',
   'Functional Default can be explicitly activated after starting inactive' in stageg and
   'explicitly active Functional Default profile is editable' in stageg)
ck('Systems Default edit has runtime regression coverage',
   'Systems Default follows the same editor semantics' in stageg and
   'SetSystemService' in stageg)
ck('Default fallback survives editor deactivation',
   'deactivating Default does not remove HOTEL fallback functional ownership' in stageg)

for name,ok in checks: print(('PASS' if ok else 'FAIL'),name)
failed=[name for name,ok in checks if not ok]
print(f'PHASE 7.23.11 REPAIR11 ZONE MANAGER UI + DEFAULT ACTIVATION STATIC GATE: {len(checks)-len(failed)}/{len(checks)} PASS')
sys.exit(1 if failed else 0)
