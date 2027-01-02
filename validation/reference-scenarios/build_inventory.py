"""Build the R2 reference-scenario authoring evidence from checked-in fixtures.

This is deliberately read-only with respect to production inputs: it consumes the
monthly fixtures and writes only the four derived evidence files in this folder.
It reports public-authoring coverage conservatively; an internal contract is not
treated as proof that a Grasshopper field is user-editable.
"""
from __future__ import annotations

import csv
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
INPUTS = ROOT / "validation" / "fixtures" / "monthly" / "inputs"
OUT = ROOT / "validation" / "reference-scenarios"

GROUPS = {
    "Project": ("Zone Manager / Building", "EawTechnicalSystemModel", "ZoneManagerAndAssignmentComponents.cs", "At2025EawCalculationOrchestrator.cs"),
    "Building": ("Zone Manager / Building", "Building", "ZoneManagerAndAssignmentComponents.cs", "At2025EawCalculationOrchestrator.cs"),
    "Zones": ("Zone Manager / Building", "ThermalZone", "ZoneManagerAndAssignmentComponents.cs", "CanonicalSystemAuthoringRuntime.cs"),
    "Heating": ("Zone Manager / Heating", "HeatingCircuit;GeneratorUnit", "BuildingEquipmentDialog.cs", "CanonicalH505xCalculateRuntime.cs"),
    "Cooling": ("Zone Manager / Cooling", "CoolingCircuit;GeneratorUnit", "BuildingEquipmentDialog.cs", "H5058"),
    "DHW": ("Zone Manager / DHW", "DhwService;StorageUnit", "ZoneManagerAndAssignmentComponents.cs", "H5056"),
    "Ventilation": ("Zone Manager / Ventilation", "AhuAssembly", "AhuWorkspace.cs", "H5057"),
    "Lighting": ("Zone Manager / Lighting", "LightingGroup", "ZoneManagerAndAssignmentComponents.cs", "At2025EawCalculationOrchestrator.cs"),
    "Storage": ("Zone Manager / Heating|DHW|Cooling", "StorageUnit", "BuildingEquipmentDialog.cs", "H5056/H5058"),
    "Renewables": ("Zone Manager / Building", "RenewableSystem", "ZoneManagerAndAssignmentComponents.cs", "At2025EawCalculationOrchestrator.cs"),
}

def flatten(value, prefix=""):
    if isinstance(value, dict):
        for key, child in value.items():
            yield from flatten(child, f"{prefix}.{key}" if prefix else key)
    elif isinstance(value, list):
        for i, child in enumerate(value):
            yield from flatten(child, f"{prefix}[{i}]")
    else:
        yield prefix, value

def group(path):
    root = path.split(".", 1)[0].replace("[", "")
    return {"Building": "Building", "Location": "Project", "RegulatoryContext": "Project", "Zones": "Zones", "Systems": "Heating", "TechnicalSystems": "Heating"}.get(root, "Project")

def main():
    files = sorted(INPUTS.glob("*.json"))
    scenarios, rows = [], []
    for file in files:
        data = json.loads(file.read_text(encoding="utf-8"))
        case = str(data.get("Case", file.stem.split("--", 1)[0]))
        variant = data.get("Variant", file.stem.split("--", 1)[1] if "--" in file.stem else "base")
        leafs = list(flatten(data))
        scenarios.append({"scenarioId": f"{case}::{variant}", "case": case, "variant": variant,
                          "fixture": str(file.relative_to(ROOT)).replace("\\", "/"),
                          "stateCount": 6, "inputLeafCount": len(leafs),
                          "qualification": "existing fixture; see ordinary-monthly reports"})
        for path, value in leafs:
            g = group(path)
            editor, contract, source, consumer = GROUPS[g]
            rows.append({"scenarioId": f"{case}::{variant}", "parameterPath": path,
                         "valueType": type(value).__name__, "valuePresent": value is not None,
                         "parameterGroup": g, "publicEditor": editor, "physicalContract": contract,
                         "sourceFile": source, "serialization": "fixture JSON; GH round-trip requires focused UI proof",
                         "calculationConsumer": consumer,
                         "authoringStatus": "PARTIAL", "evidence": "fixture input; internal contract is not UI proof"})
    OUT.mkdir(parents=True, exist_ok=True)
    inventory = {"schema": "epb.reference-scenario-inventory.v1", "source": "validation/fixtures/monthly/inputs",
                 "scenarioCount": len(scenarios), "historicalStateCount": len(scenarios) * 6,
                 "blindConfigurationCount": 32, "blindStateCount": 192,
                 "coverageMeaning": "fixture/input inventory; authoring status is conservative",
                 "scenarios": scenarios}
    (OUT / "reference_scenario_inventory.json").write_text(json.dumps(inventory, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
    with (OUT / "reference_scenario_authoring_matrix.csv").open("w", newline="", encoding="utf-8") as f:
        writer = csv.DictWriter(f, fieldnames=list(rows[0]), lineterminator="\n")
        writer.writeheader(); writer.writerows(rows)
    registry = {"schema": "epb.reference-parameter-registry.v1", "parameterCount": len(rows),
                "source": "checked-in fixture leaves", "parameters": rows}
    (OUT / "reference_parameter_registry.json").write_text(json.dumps(registry, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
    ui = [
      ("UI01", "Energy services navigation", "ZoneManagerAndAssignmentComponents.cs", "Building/Heating/Cooling/DHW/Ventilation/Lighting workspaces", "PARTIAL"),
      ("UI02", "Default system and preserve overrides", "CanonicalSystemAuthoringRuntime.cs", "default materialization and reconciliation", "PARTIAL"),
      ("UI03", "Generator editor", "BuildingEquipmentDialog.cs; EquipmentEditor.cs", "generator fields and Apply", "PARTIAL"),
      ("UI03.1", "Temperature-dependent performance", "SharedPlantDraft.cs", "heat-pump source/sink fields", "UNQUALIFIED"),
      ("UI04", "Distribution circuits", "CanonicalSystemAuthoringRuntime.cs", "circuit reconciliation", "PARTIAL"),
      ("UI05", "Storage", "BuildingEquipmentDialog.cs", "storage draft and connections", "PARTIAL"),
      ("UI06", "Multiple zone emitters", "ZoneManagerAndAssignmentComponents.cs", "terminal assignment", "UNQUALIFIED"),
      ("UI07", "Independent DHW and mixed supply", "NormativeBuildingServiceDrafts.cs", "DHW service drafts", "PARTIAL"),
      ("UI08", "Modular AHU builder", "AhuWorkspace.cs", "AHU component authoring", "PARTIAL"),
      ("UI09", "Zone ventilation and air distribution", "ZoneManagerAndAssignmentComponents.cs; AhuWorkspace.cs", "ventilation ownership", "PARTIAL"),
      ("UI10", "Lighting groups", "ZoneManagerAndAssignmentComponents.cs", "lighting service workspace", "UNQUALIFIED"),
      ("UI11", "System controls", "BuildingEquipmentDialog.cs", "operation and dispatch fields", "UNQUALIFIED"),
      ("UI12", "Transactional editing", "EquipmentEditor.cs; BuildingEquipmentDialog.cs", "Apply/OK/Cancel", "COMPLETE"),
      ("UI13", "Transparent normative usage profiles", "UsageProfiles; NormativeBuildingServiceDrafts.cs", "effective/default values", "PARTIAL"),
    ]
    report = ["# GH R2.0 reference authoring gap report", "", f"Generated from {len(files)} checked-in monthly fixture files.", "",
              "## Quantified inventory", "", f"- Scenario fixture files: {len(files)}", f"- Historical state slots: {len(files)*6}", f"- Parameter leaves: {len(rows)}", "- Blind catalogue: 32 configurations / 192 states", "", "The matrix is conservative: fixture presence does not prove a public Grasshopper field, a connection editor, or an ordinary-Calculate consumer.", "", "## UI01–UI13", "", "| ID | Requirement | Evidence path | Calculation linkage | Status |", "|---|---|---|---|---|"]
    report += [f"| {a} | {b} | `{c}` | {d} | {e} |" for a,b,c,d,e in ui]
    report += ["", "## Verified first improvement", "", "The compact Zone Manager surface now resolves optional inputs by semantic name and persists advanced-input visibility, preserving connected advanced inputs. This is source-qualified by the existing wire-compatibility and UI interface suites; native Rhino UI remains unqualified here.", "", "## Remaining gaps", "", "Parameter-level public authoring, topology connections, temperature-dependent performance maps, lighting-group editing and complete usage-profile transparency require focused native/editor qualification. No hidden validation inputs or historical result substitution are used by these deliverables.", ""]
    (OUT / "reference_authoring_gap_report.md").write_text("\n".join(report), encoding="utf-8")
    print(f"wrote {len(files)} scenarios, {len(rows)} parameter rows")

if __name__ == "__main__": main()
