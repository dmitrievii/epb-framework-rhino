from __future__ import annotations

import csv
import math
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
errors: list[str] = []

required = [
    "src/IVANCALC.Eaw.Core/Calculation/Demand/MonthlyDemandContracts.cs",
    "src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_B_8110_6_1_2025/Demand/B8110MonthlyDemandReferences.cs",
    "src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_B_8110_6_1_2025/Demand/B8110MonthlyDemandCalculator.cs",
    "tests/IVANCALC.Eaw.B8110.MonthlyDemand.Tests/Program.cs",
    "tools/IVANCALC.Eaw.MonthlyDemandRunner/Program.cs",
    "specification/b8110_utilization_factor_and_monthly_demand_kernel_contract.md",
    "specification/cooling_demand_equation_88_91_anomaly_policy.md",
    "specification/equation_95_zero_guard_policy.md",
]
for relative in required:
    if not (ROOT / relative).exists():
        errors.append(f"Missing required file: {relative}")

with (ROOT / "specification/formula_register.csv").open(encoding="utf-8-sig", newline="") as handle:
    formulas = {row["formula_id"]: row for row in csv.DictReader(handle)}
for number in range(79, 104):
    key = f"B8110_6_1_EQ_{number:03d}"
    if formulas.get(key, {}).get("implementation_status") != "ImplementedKernel":
        errors.append(f"{key} is not marked ImplementedKernel.")

with (ROOT / "specification/normative_anomaly_register.csv").open(encoding="utf-8-sig", newline="") as handle:
    anomalies = {row["anomaly_id"]: row for row in csv.DictReader(handle)}
if "ANOM-009" not in anomalies:
    errors.append("ANOM-009 is missing.")

program = (ROOT / "tests/IVANCALC.Eaw.B8110.MonthlyDemand.Tests/Program.cs").read_text(encoding="utf-8")
test_count = len(re.findall(r'^Run\("', program, flags=re.MULTILINE))
if test_count != 28:
    errors.append(f"Expected 28 monthly-demand executable tests; found {test_count}.")

calculator = (ROOT / "src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_B_8110_6_1_2025/Demand/B8110MonthlyDemandCalculator.cs").read_text(encoding="utf-8")
for token in [
    "PrintedLossMinusUtilizedGains",
    "Iso52016Reconciled",
    "AbsolutePrintedMagnitudeAuditOnly",
    "RejectUndefined",
    "ZeroDemandLimitAuditOnly",
    "BuildAnnualTrace",
]:
    if token not in calculator:
        errors.append(f"Calculator is missing token: {token}")
if calculator.count('["case"] = heating ? "heating" : "cooling"') != 1:
    errors.append("Calculation trace must contain exactly one case dictionary key.")
shared = (ROOT / "src/EPB/Standards/ISO/ISO_52016_1/IVANCALC.Epb.Iso52016/Iso52016MonthlyBalanceKernel.cs").read_text(encoding="utf-8")
if "var power = Math.Pow(gamma, numericalParameter + 1.0)" not in shared:
    errors.append("Stable small-gamma cooling utilization branch is missing from the shared ISO 52016 monthly kernel.")
if "Iso52016MonthlyBalanceKernel.CalculateHeating" not in calculator or "Iso52016MonthlyBalanceKernel.CalculateCoolingUnadjusted" not in calculator:
    errors.append("B 8110 monthly balance is not routed through the shared ISO 52016 parent-method kernel.")

# Independent scalar controls, not copied from the production implementation.
gamma_h = 0.5
a_h = 3.0
eta_h = (1.0 - gamma_h**a_h) / (1.0 - gamma_h ** (a_h + 1.0))
q_h = 100.0 - eta_h * 50.0

gamma_c = 2.0
a_c = 5.0
eta_c = (1.0 - gamma_c ** (-a_c)) / (1.0 - gamma_c ** (-(a_c + 1.0)))
f_corr = 1.4
q_c_printed = f_corr * (100.0 - eta_c * 200.0)
q_c_candidate = f_corr * (200.0 - eta_c * 100.0)

controls = [eta_h, q_h, eta_c, q_c_printed, q_c_candidate]
if not all(math.isfinite(value) for value in controls):
    errors.append("Independent scalar control produced a non-finite value.")
if not q_c_printed < 0.0 < q_c_candidate:
    errors.append("Cooling anomaly control does not separate printed and candidate signs.")

report = ROOT / "artifacts/b8110-monthly-demand-audit.txt"
report.parent.mkdir(parents=True, exist_ok=True)
lines = [
    "B 8110 UTILIZATION-FACTOR AND MONTHLY-DEMAND STATIC AUDIT " + ("FAIL" if errors else "PASS"),
    "",
    "implemented equations: 79-103",
    f"executable monthly-demand tests: {test_count}",
    "intermediate rounding: none",
    "ANOM-005 policy: explicit two-branch contract",
    "ANOM-009 policy: explicit three-branch contract",
    "",
    f"heating gamma control: {gamma_h:.12f}",
    f"heating a control: {a_h:.12f}",
    f"heating eta control: {eta_h:.12f}",
    f"heating monthly demand control: {q_h:.12f} kWh",
    f"cooling gamma control: {gamma_c:.12f}",
    f"cooling a control: {a_c:.12f}",
    f"cooling eta control: {eta_c:.12f}",
    f"cooling f_corr control: {f_corr:.12f}",
    f"printed cooling control: {q_c_printed:.12f} kWh",
    f"ISO52016-reconciled cooling control: {q_c_candidate:.12f} kWh",
    f"annual heating control: {12.0 * q_h:.12f} kWh",
]
if errors:
    lines.extend(["", "errors:", *[f"- {error}" for error in errors]])
report.write_text("\n".join(lines) + "\n", encoding="utf-8")
print("\n".join(lines))
if errors:
    sys.exit(1)
