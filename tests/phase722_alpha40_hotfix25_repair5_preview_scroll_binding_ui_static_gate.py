from pathlib import Path
import hashlib
ROOT = Path(__file__).resolve().parents[1]
stageg = (ROOT/'src/IVANCALC.Eaw.Grasshopper/Components/Systems/ZoneManagerAndAssignmentComponents.cs').read_text(encoding='utf-8')
build = (ROOT/'scripts/BUILD_GHA.bat').read_bytes()
engine = (ROOT/'src/IVANCALC.Eaw.BuildingCreator.Rhino/BuildingCreatorEngine.cs').read_bytes()
stageg_test = (ROOT/'tests/IVANCALC.Eaw.Grasshopper.Phase722.StageG1.Tests/Program.cs').read_text(encoding='utf-8')
checks=[]
def check(name, ok):
    checks.append((name,bool(ok)))
    print(('PASS' if ok else 'FAIL')+' '+name)
check('known-good BUILD_GHA retained', hashlib.sha256(build).hexdigest()=='597ac2e36e65b46ff55ee30ae8e0b7bb05fdf872291dd66306f29d5a9663c3bb')
check('Preview View is sole preview control in slot 3', 'p.AddTextParameter("Preview View","Preview View"' in stageg and 'EawDataAccess.Text(da,3,_previewView)' in stageg and 'AddBooleanParameter("Preview","Preview"' not in stageg)
check('Preview View auto Value List scheduled with None default', 'ScheduleValueList(document,this,3,"Preview View",PreviewViewItems(_previewView))' in stageg and 'new[]{"None"}.Concat(PublicPreviewViews)' in stageg)
check('Preview View exposes all canonical visualizations', all(x in stageg for x in ['"Functional Set"','"Use"','"Heating"','"Cooling"','"Ventilation"','"Lighting"','"Storey"','"Source Group"']))
check('panel View and viewport Preview View are independent', 'private string _view="Use";' in stageg and 'private string _previewView="None";' in stageg)
check('renewable inputs shifted after Preview removal', 'ContractList<EawSolarThermalSystem>(da,1)' in stageg and 'ContractList<EawPhotovoltaicSystem>(da,2)' in stageg)
check('set scrollbar remembers manual offset', '_lastActiveSetName' in stageg and '_lastSetMode' in stageg and 'if(_lastSetMode != _owner.SystemMode || !string.Equals(_lastActiveSetName,activeName,StringComparison.Ordinal))' in stageg)
check('set arrows still execute ScrollSets', 'ScrollSets(canvas, -1);' in stageg and 'ScrollSets(canvas, 1);' in stageg)
check('set thumb drag retained', '_draggingSetThumb = true;' in stageg and 'DragSetThumb' in stageg)
check('set track paging retained', 'point.Y < _setScrollThumb.Top ? -VisibleSetRowCount : VisibleSetRowCount' in stageg)
check('functional binding label moved upward', '"ACTIVE FUNCTIONAL BINDING", font, text, left, y - 15' in stageg)
check('system binding label moved upward', '"ACTIVE SYSTEM BINDING", font, text, left, y - 15' in stageg)
check('Stage G1 contract updated to four Zone Manager inputs', 'Component(new ZoneManagerComponent(),"Zone Manager","03 Assignments",4,12);' in stageg_test)
check('BuildingCreator later adjacency repair remains explicit', b'AdjacentBuilding is never assigned from a one-sided shell coincidence score.' in engine)
failed=[n for n,ok in checks if not ok]
if failed:
    raise SystemExit('HOTFIX25 REPAIR5 STATIC GATE FAIL: '+', '.join(failed))
print(f'HOTFIX25 REPAIR5 PREVIEW/SCROLL/BINDING UI STATIC GATE PASS: {len(checks)}/{len(checks)}')
