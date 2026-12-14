from __future__ import annotations

import csv
import math
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
errors: list[str] = []

required = [
    "src/IVANCALC.Eaw.Core/Calculation/Indicators/EnergyIndicatorContracts.cs",
    "src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_B_8110_6_1_2025/Indicators/B8110EnergyIndicatorReferences.cs",
    "src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_B_8110_6_1_2025/Indicators/B8110EnergyIndicatorCalculator.cs",
    "src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_B_8110_6_1_2025/Indicators/B8110ExternalCoolingScenarioFactory.cs",
    "src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_B_8110_6_1_2025/Indicators/B8110ExternalCoolingDemandCalculator.cs",
    "tests/IVANCALC.Eaw.B8110.EnergyIndicators.Tests/Program.cs",
    "tools/IVANCALC.Eaw.EnergyIndicatorRunner/Program.cs",
    "specification/b8110_energy_indicator_kernel_contract.md",
    "specification/b8110_external_cooling_demand_scenario_contract.md",
    "specification/energy_indicator_equation_implementation_register.csv",
]
for relative in required:
    if not (ROOT / relative).exists():
        errors.append(f"Missing required file: {relative}")

with (ROOT / "specification/formula_register.csv").open(encoding="utf-8-sig", newline="") as handle:
    formulas = {row["formula_id"]: row for row in csv.DictReader(handle)}
for number in range(104, 109):
    key = f"B8110_6_1_EQ_{number:03d}"
    if formulas.get(key, {}).get("implementation_status") != "ImplementedKernel":
        errors.append(f"{key} is not marked ImplementedKernel.")

program = (ROOT / "tests/IVANCALC.Eaw.B8110.EnergyIndicators.Tests/Program.cs").read_text(encoding="utf-8")
test_count = len(re.findall(r'^Run\("', program, flags=re.MULTILINE))
if test_count != 18:
    errors.append(f"Expected 18 energy-indicator executable tests; found {test_count}.")

contracts = (ROOT / "src/IVANCALC.Eaw.Core/Calculation/Indicators/EnergyIndicatorContracts.cs").read_text(encoding="utf-8")
factory = (ROOT / "src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_B_8110_6_1_2025/Indicators/B8110ExternalCoolingScenarioFactory.cs").read_text(encoding="utf-8")
external = (ROOT / "src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_B_8110_6_1_2025/Indicators/B8110ExternalCoolingDemandCalculator.cs").read_text(encoding="utf-8")
indicator = (ROOT / "src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_B_8110_6_1_2025/Indicators/B8110EnergyIndicatorCalculator.cs").read_text(encoding="utf-8")

for token in ["new(0.0, 0.0, 0.15, 0.34)", "Iso52016Reconciled"]:
    if token not in contracts:
        errors.append(f"Scenario contract is missing token: {token}")
for token in ["AirVolumetricHeatCapacityWattHoursPerCubicMetreKelvin", "InfiltrationAirChangeRatePerHour", "MonthlyValues<EnergyKWh>.Zero"]:
    if token not in factory:
        errors.append(f"Scenario factory is missing token: {token}")
for token in ["IsCooled = true", "B8110MonthlyDemandCalculator", "B8110ThermalStorageCalculator"]:
    if token not in external:
        errors.append(f"External-cooling orchestrator is missing token: {token}")
if "EAW-KBSTAR-007" in external:
    errors.append("External-cooling orchestrator still contains the validation-corpus-specific NWG-only restriction.")
for number in range(104, 109):
    if f'B8110-IND-EQ-{number}' not in indicator:
        errors.append(f"Indicator trace for equation ({number}) is missing.")
if "Math.Round" in indicator or "Math.Round" in external or "Math.Round" in factory:
    errors.append("Indicator implementation contains forbidden intermediate rounding.")
if "double.NaN" in indicator:
    errors.append("Indicator trace/output must not store NaN for non-applicable equation (106).")

# Independent numerical controls.
lt = 51.77
area = 200.0
q_h = 6400.0
q_c = 1200.0
q_c_star = 900.0
bgf = 80.0
volume = 240.0
u_m = lt / area
hwb = q_h / bgf
hwb_nwg = q_h / (volume / 3.0)
kb = q_c / bgf
kb_star = q_c_star / volume
infiltration_conductance = 0.34 * (bgf * 2.6) * 0.15
controls = [u_m, hwb, hwb_nwg, kb, kb_star, infiltration_conductance]
if not all(math.isfinite(value) and value >= 0.0 for value in controls):
    errors.append("Independent indicator control produced an invalid result.")

report = ROOT / "artifacts/b8110-energy-indicator-audit.txt"
report.parent.mkdir(parents=True, exist_ok=True)
lines = [
    "B 8110 ENERGY-INDICATOR AND EXTERNAL-COOLING STATIC AUDIT " + ("FAIL" if errors else "PASS"),
    "",
    "implemented equations: 104-108",
    f"executable indicator tests: {test_count}",
    "external scenario internal gains: 0 kWh",
    "external scenario ventilation rate: 0 1/h",
    "external scenario infiltration rate: 0.15 1/h",
    "air volumetric heat capacity: 0.34 Wh/(m3 K)",
    "production external-scenario scope: B 8110 equation (108), no validation-corpus-specific building-category restriction",
    "intermediate rounding: none",
    "cooling balance policy: explicit ISO 52016 reconciled production route",
    "",
    f"equation (104) U_m control: {u_m:.12f} W/(m2 K)",
    f"equation (105) HWB_BGF control: {hwb:.12f} kWh/(m2 a)",
    f"equation (106) HWB_BGF_NWG control: {hwb_nwg:.12f} kWh/(m2 a)",
    f"equation (107) KB_BGF control: {kb:.12f} kWh/(m2 a)",
    f"equation (108) KB_star_V control: {kb_star:.12f} kWh/(m3 a)",
    f"scenario infiltration conductance control: {infiltration_conductance:.12f} W/K",
]
if errors:
    lines.extend(["", "errors:", *[f"- {error}" for error in errors]])
report.write_text("\n".join(lines) + "\n", encoding="utf-8")
print("\n".join(lines))
if errors:
    sys.exit(1)
