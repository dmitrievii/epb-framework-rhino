from pathlib import Path
ROOT=Path(__file__).resolve().parents[1]
at=(ROOT/'src/IVANCALC.Eaw.Grasshopper/Runtime/National/AT/At2025AuthoringRuntime.cs').read_text()
hourly=(ROOT/'src/IVANCALC.Eaw.Grasshopper/Components/Building/EpbModelComponent.cs').read_text()
test=(ROOT/'tests/IVANCALC.Eaw.Grasshopper.Phase722.StageH.Tests/Program.cs').read_text()
checks=[]
def req(name,cond):
    checks.append((name,bool(cond)))
req('AT fingerprint owns materialized project', 'Project = project' in at)
req('AT fingerprint owns paired climate payload', 'Climate = climate' in at)
req('AT reduced ModelId-only fingerprint removed', 'buildingModel.ModelId,\n                climate.Provenance' not in at)
req('Hourly fingerprint owns complete resolved M2 payload', 'Resolved = resolved' in hourly)
req('Compiled regression varies opening area and checks needs', 'BuildWindowSensitivityModel(2.0)' in test and 'BuildWindowSensitivityModel(12.0)' in test and 'native MONTHLY heating need changes with opening area' in test and 'native MONTHLY cooling need changes with opening area' in test)
for n,ok in checks: print(('PASS' if ok else 'FAIL')+' | '+n)
failed=[n for n,ok in checks if not ok]
if failed: raise SystemExit('FAILED: '+', '.join(failed))
print(f'ALPHA40 WINDOW-AREA CACHE HOTFIX3 STATIC GATE PASS: {len(checks)}/{len(checks)}')
