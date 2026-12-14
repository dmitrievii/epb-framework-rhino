from __future__ import annotations
import csv
import json
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
errors: list[str] = []

def rows(path: str):
    with (ROOT / path).open(encoding="utf-8-sig", newline="") as handle:
        return list(csv.DictReader(handle))

formulas = rows("specification/equation_transcription.csv")
formula_register = rows("specification/formula_register.csv")
validation = rows("specification/validation_case_register.csv")
diagnostics = rows("specification/diagnostic_code_register.csv")
projects = [p for p in ROOT.rglob("*.csproj") if not any(x in {"bin", "obj"} for x in p.parts)]
cs_files = [p for p in ROOT.rglob("*.cs") if not any(x in {"bin", "obj"} for x in p.parts)]

if len(formulas) != 116: errors.append(f"Expected 116 formulas; found {len(formulas)}.")
if len(validation) != 8: errors.append(f"Expected 8 validation cases; found {len(validation)}.")
if len(diagnostics) < 303: errors.append(f"Expected at least 303 diagnostics; found {len(diagnostics)}.")
if len(projects) != 30: errors.append(f"Expected 30 projects; found {len(projects)}.")
if len(cs_files) < 115: errors.append(f"Expected at least 115 C# files; found {len(cs_files)}.")

required = [
    "src/IVANCALC.Eaw.Core/Calculation/Indicators/EnergyIndicatorContracts.cs",
    "src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_B_8110_6_1_2025/Indicators/B8110EnergyIndicatorReferences.cs",
    "src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_B_8110_6_1_2025/Indicators/B8110EnergyIndicatorCalculator.cs",
    "src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_B_8110_6_1_2025/Indicators/B8110ExternalCoolingScenarioFactory.cs",
    "src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_B_8110_6_1_2025/Indicators/B8110ExternalCoolingDemandCalculator.cs",
    "tests/IVANCALC.Eaw.B8110.EnergyIndicators.Tests/Program.cs",
    "tools/IVANCALC.Eaw.EnergyIndicatorRunner/Program.cs",
    "scripts/ENERGY_INDICATOR_RELEASE_GATE.cmd",
    "scripts/VALIDATE_B8110_ENERGY_INDICATORS.cmd",
    "scripts/RUN_ENERGY_INDICATOR_EXAMPLE.cmd",
    "scripts/static_energy_indicator_audit.py",
    "specification/b8110_energy_indicator_kernel_contract.md",
    "specification/b8110_external_cooling_demand_scenario_contract.md",
    "specification/energy_indicator_equation_implementation_register.csv",
    "validation/B8110_6_2_2025/manifest.json",
    "normative-data/schemas/b8110-6-2-validation-fixture.schema.json",
    "normative-data/schemas/b8110-6-2-candidate-results.schema.json",
    "tools/IVANCALC.Eaw.B8110.ValidationRunner/Program.cs",
    "tests/IVANCALC.Eaw.B8110.ValidationFixture.Tests/Program.cs",
    "scripts/B8110_6_2_RELEASE_GATE.cmd",
    "scripts/VALIDATE_B8110_6_2_FIXTURES.cmd",
    "scripts/static_b8110_6_2_fixture_audit.py",
    "specification/b8110_6_2_validation_fixture_contract.md",
    "specification/b8110_6_2_release_gate_contract.md",
]
for rel in required:
    if not (ROOT / rel).exists(): errors.append(f"Missing required file: {rel}")

formula_by_id = {row["formula_id"]: row for row in formula_register}
for number in range(104, 109):
    key = f"B8110_6_1_EQ_{number:03d}"
    if formula_by_id.get(key, {}).get("implementation_status") != "ImplementedKernel":
        errors.append(f"{key} not ImplementedKernel.")

program = (ROOT / "tests/IVANCALC.Eaw.B8110.EnergyIndicators.Tests/Program.cs").read_text(encoding="utf-8")
test_count = len(re.findall(r'^Run\("', program, flags=re.MULTILINE))
if test_count != 16: errors.append(f"Expected 16 indicator tests; found {test_count}.")

manifest = json.loads((ROOT / "normative-data/AT-OIB6-2025/manifest.json").read_text(encoding="utf-8"))
if manifest.get("release") != "v0.4.0-beta.1": errors.append("Normative manifest release mismatch.")
if manifest.get("schemaVersion") != "1.5.0": errors.append("Normative manifest schema mismatch.")

embedded_manifest = json.loads((ROOT / "src/IVANCALC.Eaw.Normative.At2025/Resources/normative-package-manifest.json").read_text(encoding="utf-8"))
if embedded_manifest.get("release") != "v0.4.0-beta.1": errors.append("Embedded normative manifest release mismatch.")

completeness = json.loads((ROOT / "specification/specification_completeness.json").read_text(encoding="utf-8"))
if completeness.get("release") != "v0.4.0-beta.1": errors.append("Specification completeness release mismatch.")
if completeness.get("implementedEnergyIndicatorEquations") != "104-108": errors.append("Specification completeness indicator scope mismatch.")
if completeness.get("remainingIndicatorEquations") != "none": errors.append("Remaining indicator scope was not closed.")

props = (ROOT / "Directory.Build.props").read_text(encoding="utf-8")
if "<VersionSuffix>beta.1</VersionSuffix>" not in props: errors.append("Directory.Build.props version suffix mismatch.")

summary = {
    "release": "v0.4.0-beta.1",
    "formulaTranscriptions": len(formulas),
    "validationCaseContracts": len(validation),
    "diagnosticCodes": len(diagnostics),
    "csharpFiles": len(cs_files),
    "solutionProjects": len(projects),
    "validationFixtureExecutableTests": 1,
    "validationOracleMonthlyValues": 456,
    "validationOracleAnnualIndicators": 38,
    "transmissionExecutableTests": 18,
    "ventilationExecutableTests": 23,
    "monthlyHeatLossExecutableTests": 14,
    "internalHeatGainExecutableTests": 18,
    "solarHeatGainExecutableTests": 24,
    "totalGainAndThermalStorageExecutableTests": 21,
    "monthlyDemandExecutableTests": 26,
    "energyIndicatorExecutableTests": test_count,
    "implementedEquationsThisRelease": "104-108",
    "completeB8110EquationScope": "2-108",
    "projectSchema": "1.5.0",
    "compiledBaselineStatus": "PENDING_COMPILED_SOLVER_EVIDENCE",
}
(ROOT / "artifacts/release-summary.json").write_text(json.dumps(summary, indent=2) + "\n", encoding="utf-8")

if errors:
    print("STATIC PACKAGE AUDIT FAIL")
    for error in errors: print(error)
    sys.exit(1)

print("STATIC PACKAGE AUDIT PASS")
for key, value in summary.items(): print(f"{key}: {value}")
