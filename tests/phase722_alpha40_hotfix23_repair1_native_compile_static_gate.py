from pathlib import Path
import hashlib

ROOT=Path(__file__).resolve().parents[1]
src=(ROOT/'src/IVANCALC.Eaw.Grasshopper/Components/Systems/ZoneManagerAndAssignmentComponents.cs').read_text(encoding='utf-8')
engine=ROOT/'src/IVANCALC.Eaw.BuildingCreator.Rhino/BuildingCreatorEngine.cs'
checks=[]
def ck(name,cond):
    checks.append((name,bool(cond)))
    print(('PASS ' if cond else 'FAIL ')+name)

ck('native CS0819 multi-declarator removed', 'var col=i%2,row=i/2' not in src)
ck('native legend path contains no illegal implicit multi-declarator', 'var col=i%2,row=i/2' not in src)
ck('legend retained or Hotfix24 viewport legend promoted', ('LEGEND · {_owner.ViewName}' in src and 'LegendValues' in src) or ('DrawViewportLegend(args)' in src and 'Draw2dText($"Zone Manager · {_view}"' in src))
ck('scroll drag retained', (('_draggingThumb=true' in src) or ('_draggingThumb = true' in src)) and (('_draggingThumb=false' in src) or ('_draggingThumb = false' in src)))
ck('mouse wheel retained', 'CanvasMouseWheel' in src and (('.MouseWheel+=' in src) or ('.MouseWheel +=' in src)))
ck('deactivate retained', 'Deactivate active set' in src and 'DeactivateActiveSet' in src)
ck('functional/system tabs retained', 'Functional' in src and 'Systems' in src and (('SetMode("Systems")' in src) or ('SetSystemMode(true)' in src)))
ck('BuildingCreator/window engine unchanged', hashlib.sha256(engine.read_bytes()).hexdigest()=='b61730da72b85e6457b1fe9ef607de086a7abf60482aeac8312afbf4014539ab')

bad=[n for n,ok in checks if not ok]
if bad:
    raise SystemExit('HOTFIX23 REPAIR1 STATIC GATE FAIL: '+', '.join(bad))
print(f'HOTFIX23 REPAIR1 NATIVE COMPILE STATIC GATE PASS: {len(checks)}/{len(checks)}')
