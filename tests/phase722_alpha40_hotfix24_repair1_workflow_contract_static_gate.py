from pathlib import Path
import hashlib
import re

ROOT = Path(__file__).resolve().parents[1]
workflow = (ROOT / "src/IVANCALC.Eaw.Grasshopper/Components/Calculation/EawCreateWorkflowComponent.cs").read_text(encoding="utf-8")
engine_path = ROOT / "src/IVANCALC.Eaw.BuildingCreator.Rhino/BuildingCreatorEngine.cs"

checks = []
def check(name: str, ok: bool):
    checks.append((name, bool(ok)))
    print(("PASS" if ok else "FAIL"), name)

# The Hotfix24 public EPB Model boundary must never be addressed by the retired input names.
check("no workflow EPB link targets retired Construction Context input",
      not re.search(r'L\([^\n]*,"model","Construction Context"\)', workflow))
check("no workflow EPB link targets retired Indoor Conditions input",
      not re.search(r'L\([^\n]*,"model","Indoor Conditions"\)', workflow))
check("no workflow EPB link targets retired Systems input",
      not re.search(r'L\([^\n]*,"model","Systems"\)', workflow))

# Seven primary workflows contain the canonical EPB Model. Each must bind the new exact boundary.
check("all seven EPB workflows bind Constructions",
      len(re.findall(r'L\("constructions","Construction Context","model","Constructions"\)', workflow)) == 7)
check("all seven EPB workflows bind Assignment Plan",
      len(re.findall(r'L\("manager","Assignment Plan","model","Assignment Plan"\)', workflow)) == 7)

# All seven ordinary EPB workflows now use Zone Manager as the owner of default Functional/System resolution.
check("all seven workflows hand Zone Manager Assignment Plan to EPB Model",
      workflow.count('L("manager","Assignment Plan","model","Assignment Plan")') == 7)

# Systems & Renewables was migrated from legacy Zone Assignments to the canonical Zone Manager.
check("Systems & Renewables resolves renewables through Zone Manager",
      'L("pv","Photovoltaic","manager","Photovoltaic")' in workflow
      and 'L("solar-thermal","Solar Thermal","manager","Solar Thermal")' in workflow
      and 'L("zone","Roof","pv","PV Surfaces")' in workflow)

# Regression tests must express the same contract rather than the superseded pre-Hotfix24 topology.
hourly = (ROOT / "tests/IVANCALC.Eaw.Grasshopper.Phase721.HourlyFullWorkflow.Tests/Program.cs").read_text(encoding="utf-8")
staged = (ROOT / "tests/IVANCALC.Eaw.Grasshopper.Phase722.StageD.Tests/Program.cs").read_text(encoding="utf-8")
check("Phase721 workflow fixture expects calculation-ready Assignment Plan",
      'Assignment Plan' in hourly and 'ZoneManagerComponent' in hourly and 'StageDSystemsComponent' in hourly)
check("Phase722 Stage-D fixture expects Zone Manager ownership in hourly workflow",
      'Assignment Plan' in staged and 'ZoneManagerComponent' in staged)

engine_sha = hashlib.sha256(engine_path.read_bytes()).hexdigest()
check("BuildingCreator/window engine unchanged",
      engine_sha == "b61730da72b85e6457b1fe9ef607de086a7abf60482aeac8312afbf4014539ab")

failed = [name for name, ok in checks if not ok]
if failed:
    raise SystemExit(f"HOTFIX24 REPAIR1 WORKFLOW CONTRACT STATIC GATE FAIL: {len(failed)}/{len(checks)} failed: {failed}")
print(f"HOTFIX24 REPAIR1 WORKFLOW CONTRACT STATIC GATE PASS: {len(checks)}/{len(checks)}")
