#!/usr/bin/env python3
from __future__ import annotations

import argparse
import csv
import json
import math
import re
from pathlib import Path
from typing import Any

MONTHS = ["Jänner", "Februar", "März", "April", "Mai", "Juni", "Juli", "August", "September", "Oktober", "November", "Dezember"]
TOL_ID = 1e-8
TOL_VALIDATION = 0.011


def load(path: Path) -> Any:
    return json.loads(path.read_text(encoding="utf-8"))


def write_json(path: Path, value: Any) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(value, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")


def production_target_lookup_scan(root: Path) -> list[str]:
    hits: list[str] = []
    forbidden = [
        re.compile(r"h5058-2-alpha12-targets", re.I),
        re.compile(r"validation[/\\]H5058_2_2025", re.I),
        re.compile(r"FinalTargets"),
        re.compile(r"QC_AKM_heat|QC_KKM_electric"),
    ]
    for base in [root / "src/IVANCALC.Eaw.Normative.At2025/H5058_1", root / "src/IVANCALC.Eaw.Orchestration"]:
        for p in base.rglob("*.cs"):
            for lineno, line in enumerate(p.read_text(encoding="utf-8").splitlines(), 1):
                if any(rx.search(line) for rx in forbidden):
                    hits.append(f"{p.relative_to(root)}:{lineno}:{line.strip()}")
    return hits


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--root", required=True, type=Path)
    args = ap.parse_args()
    root = args.root.resolve()
    art = root / "artifacts/phase3.21-h5058-eq19-25"
    snapshot = load(art / "h5058-phase3.21-compiled-production-snapshot.json")
    targets = load(root / "validation/H5058_2_2025/h5058-2-alpha12-targets.json")
    branches = snapshot["branches"]
    target_by_variant = {int(x["variant"]): x for x in targets["variants"]}
    if len(branches) != 8:
        raise SystemExit(f"Expected 8 branches, got {len(branches)}")

    checks: list[dict[str, Any]] = []
    max_identity_delta = 0.0

    def check(name: str, actual: float, expected: float, b: dict[str, Any], month: int | None = None) -> None:
        nonlocal max_identity_delta
        delta = abs(actual - expected)
        max_identity_delta = max(max_identity_delta, delta)
        checks.append({
            "name": name, "variant": b["Variant"], "climate": b["Climate"],
            "monthIndex": None if month is None else month + 1,
            "month": None if month is None else MONTHS[month],
            "actual": actual, "expected": expected, "absoluteDelta": delta, "passed": delta <= TOL_ID,
        })

    localizations: list[dict[str, Any]] = []
    expected_selectors = {
        1: {"eer": 2.8, "zeta": None, "plv": 1.29, "fr": None},
        2: {"eer": 4.6, "zeta": None, "plv": 0.95, "fr": 0.93},
        4: {"eer": None, "zeta": 0.71, "plv": 1.20, "fr": 0.31},
    }

    for b in sorted(branches, key=lambda x: (int(x["Variant"]), 0 if x["Climate"] == "reference" else 1)):
        v = int(b["Variant"])
        monthly_useful = [float(x) for x in b["MonthlyGeneratorUsefulCooling"]]
        monthly_generation = [float(x) for x in b["MonthlyGenerationFinalEnergy"]]
        check("Eq19 annual total vs monthly sum", b["AnnualTotalGeneratorUsefulCooling"], sum(monthly_useful), b)
        check("Eq19 annual RLT+static", b["AnnualTotalGeneratorUsefulCooling"], b["AnnualRltGeneratorUsefulCooling"] + b["AnnualStaticGeneratorUsefulCooling"], b)

        machines = b["Machines"]
        check("Eq20 allocation fractions sum", sum(float(x["NominalCapacityAllocationFraction"]) for x in machines), 1.0, b)
        check("Eq20 annual allocated useful sum", sum(float(x["AnnualAllocatedGeneratorUsefulCooling"]) for x in machines), b["AnnualTotalGeneratorUsefulCooling"], b)
        check("Eq21/23/25 annual final machine sum", sum(float(x["AnnualFinalEnergy"]) for x in machines), b["AnnualGenerationFinalEnergy"], b)
        check("Eq21/23/25 annual final vs monthly sum", b["AnnualGenerationFinalEnergy"], sum(monthly_generation), b)

        for machine in machines:
            frac = float(machine["NominalCapacityAllocationFraction"])
            check("Eq20 machine annual allocation", machine["AnnualAllocatedGeneratorUsefulCooling"], b["AnnualTotalGeneratorUsefulCooling"] * frac, b)
            for i in range(12):
                allocated = float(machine["MonthlyAllocatedGeneratorUsefulCooling"][i])
                final = float(machine["MonthlyFinalEnergy"][i])
                check("Eq20 machine monthly allocation", allocated, monthly_useful[i] * frac, b, i)
                if machine["SystemKind"] == "AbsorptionActivatedSlab":
                    expected_final = allocated / (float(machine["AbsorptionThermalRatio"]) * float(machine["PartLoadFactor"]))
                elif machine["SystemKind"] == "DistrictCooling":
                    expected_final = allocated * 1.04
                else:
                    expected_final = allocated / (float(machine["EnergyEfficiencyRatio"]) * float(machine["PartLoadFactor"]))
                check("Eq21/23/25 machine monthly final", final, expected_final, b, i)
            check("Eq21/23/25 machine annual vs monthly", machine["AnnualFinalEnergy"], sum(float(x) for x in machine["MonthlyFinalEnergy"]), b)
        for i in range(12):
            check("Eq21/23/25 monthly generation machine sum", monthly_generation[i], sum(float(x["MonthlyFinalEnergy"][i]) for x in machines), b, i)

        machine = machines[0]
        if v == 3:
            total = float(b["AnnualTotalGeneratorUsefulCooling"])
            if total > 1e-12:
                expected_fr = (float(b["AnnualStaticGeneratorUsefulCooling"]) * 0.63 + float(b["AnnualRltGeneratorUsefulCooling"]) * 0.71) / total
            else:
                expected_fr = None
            selector = {"eer": 3.0, "zeta": None, "plv": 1.74, "fr": expected_fr}
        else:
            selector = expected_selectors[v]
        if selector["eer"] is not None:
            check("Table 7/10/11 EER selector", float(machine["EnergyEfficiencyRatio"]), float(selector["eer"]), b)
        if selector["zeta"] is not None:
            check("Table 8 zeta selector", float(machine["AbsorptionThermalRatio"]), float(selector["zeta"]), b)
        check("Table 9/12 PLVav selector", float(machine["PartLoadFactor"]), float(selector["plv"]), b)
        if selector["fr"] is not None:
            check("Table 9 fR selector", float(machine["HeatRejectionPartLoadFactor"]), float(selector["fr"]), b)

        target = target_by_variant[v]["finalTargets"][b["Climate"]]
        # The immutable target JSON retains the legacy generic key QKKM for both
        # compression and absorption generation. Preserve that storage contract,
        # but expose the printed H 5058-2 component name in human-readable evidence.
        generation_published_name = "QC,AKM(Wärme)" if v == 4 else "QC,KKM(Strom)"
        expected_generation = [float(x) for x in target["QKKM"]]
        first_generation = None
        generation_divergent = 0
        max_generation = 0.0
        for i, (actual, expected) in enumerate(zip(monthly_generation, expected_generation)):
            delta = actual - expected
            max_generation = max(max_generation, abs(delta))
            if abs(delta) > TOL_VALIDATION:
                generation_divergent += 1
                if first_generation is None:
                    first_generation = {"month": MONTHS[i], "monthIndex": i + 1, "actualKWh": actual, "expectedKWh": expected, "signedDeltaKWh": delta, "absoluteDeltaKWh": abs(delta)}

        final_components = [
            ("MonthlyGenerationFinalEnergy", monthly_generation, generation_published_name),
            ("QRejection", b["QRejection"], "QRejection"),
            ("QStaticPump", b["QStaticPump"], "QStaticPump"),
            ("QRltPump", b["QRltPump"], "QRltPump"),
            ("QRoomFan", b["QRoomFan"], "QRoomFan"),
            ("QLFc", b["QLFc"], "QLFc"),
            ("QKEB", b["QKEB"], "QKEB"),
        ]
        first_downstream = None
        final_divergent = 0
        max_final = 0.0
        for i, month in enumerate(MONTHS):
            for production_name, actual_values, target_name in final_components:
                actual = float(actual_values[i])
                target_storage_name = "QKKM" if production_name == "MonthlyGenerationFinalEnergy" else target_name
                expected = float(target[target_storage_name][i])
                delta = actual - expected
                max_final = max(max_final, abs(delta))
                if abs(delta) > TOL_VALIDATION:
                    final_divergent += 1
                    if first_downstream is None:
                        first_downstream = {"month": month, "monthIndex": i + 1, "productionComponent": production_name, "publishedComponent": target_name, "actualKWh": actual, "expectedKWh": expected, "signedDeltaKWh": delta, "absoluteDeltaKWh": abs(delta)}

        classification = {
            1: "PROVEN_PART1_PART2_EQ17_EQ18_OMISSION_CONFLICT" if b["Climate"] == "reference" else "EQ17_EQ18_OMISSION_PLUS_COOLING_PERIOD_GATE_CONFLICT",
            2: "VALIDATION_RLT_ONLY_TOPOLOGY_SOURCE_GAP",
            3: "UPSTREAM_CROSS_STANDARD_RESIDUAL; EQ19_TO25_SOURCE_EXACT_CLOSED",
            4: "EQ19_TO25_NUMERICALLY_ALIGNED; NEXT_ROUTE_EQ26_TO30_OPEN" if b["Climate"] == "reference" else "ACTIVE_MONTHS_ALIGNED_PLUS_COOLING_PERIOD_GATE_CONFLICT",
        }[v]
        localizations.append({
            "variant": v, "climate": b["Climate"], "systemKind": b["SystemKind"],
            "eq19To25SourceInputsClosed": b["Eq19To25SourceInputsClosed"],
            "annualGeneratorUsefulCoolingKWh": b["AnnualTotalGeneratorUsefulCooling"],
            "annualGenerationFinalEnergyKWh": b["AnnualGenerationFinalEnergy"],
            "eer": machine["EnergyEfficiencyRatio"], "zeta": machine["AbsorptionThermalRatio"],
            "plvav": machine["PartLoadFactor"], "fr": machine["HeatRejectionPartLoadFactor"],
            "firstGenerationDivergence": first_generation,
            "generationDivergentCells": generation_divergent,
            "maxGenerationAbsoluteDeltaKWh": max_generation,
            "firstRemainingDownstreamDivergence": first_downstream,
            "finalDivergentCells": final_divergent,
            "maxFinalAbsoluteDeltaKWh": max_final,
            "classification": classification,
        })

    multi = snapshot["multiMachineProbe"]
    multi_checks = [
        abs(sum(float(x) for x in multi["allocationFractions"]) - 1.0) <= TOL_ID,
        abs(sum(float(x) for x in multi["annualAllocatedUsefulCooling"]) - float(multi["totalAnnualUsefulCooling"])) <= TOL_ID,
        abs(sum(float(x) for x in multi["annualFinalEnergy"]) - float(multi["totalAnnualFinalEnergy"])) <= TOL_ID,
        [round(float(x), 12) for x in multi["allocationFractions"]] == [0.4, 0.6],
    ]
    failed_checks = [x for x in checks if not x["passed"]]
    target_hits = production_target_lookup_scan(root)
    accepted = sum(1 for v in range(1, 5) if all(x["finalDivergentCells"] == 0 for x in localizations if x["variant"] == v))

    result = {
        "schemaVersion": "1.0",
        "phase": "3.21",
        "release": "0.6.0-alpha.57-phase3.21-h5058-eq19-25",
        "normativeBasis": "ÖNORM H 5058-1:2025-10 Eq. (19)-(25), Tables 7-12",
        "compiledBranches": len(branches),
        "sourceClosedEq19To25Branches": sum(1 for x in branches if x["Eq19To25SourceInputsClosed"]),
        "identityChecksPassed": len(checks) - len(failed_checks),
        "identityChecksTotal": len(checks),
        "maxIdentityAbsoluteDelta": max_identity_delta,
        "identityFailures": failed_checks[:50],
        "multiMachineProbe": multi,
        "multiMachineProbePassed": all(multi_checks),
        "productionTargetLookupHits": target_hits,
        "h5058_2NumericallyAcceptedVariants": accepted,
        "localization": localizations,
        "fullH5058SourceSurfaceClosed": False,
        "formalConclusion": "H 5058-1 Eq. (19)-(25) and direct 2025 Tables 7-12 selectors are source-closed for all eight compiled branches. Remaining differences belong to upstream/source conflicts or Eq. (26)-(64); strict H 5058-2 acceptance is not inferred.",
    }
    json_path = art / "h5058-phase3.21-eq19-25-validation.json"
    write_json(json_path, result)

    csv_path = art / "h5058-phase3.21-first-generation-and-downstream-divergences.csv"
    with csv_path.open("w", newline="", encoding="utf-8-sig") as f:
        w = csv.writer(f)
        w.writerow(["variant", "climate", "eer", "zeta", "plvav", "fr", "first_generation_month", "generation_actual_kWh", "generation_expected_kWh", "generation_delta_kWh", "first_downstream_component", "first_downstream_month", "classification"])
        for x in localizations:
            g = x["firstGenerationDivergence"] or {}
            d = x["firstRemainingDownstreamDivergence"] or {}
            w.writerow([x["variant"], x["climate"], x["eer"], x["zeta"], x["plvav"], x["fr"], g.get("month"), g.get("actualKWh"), g.get("expectedKWh"), g.get("signedDeltaKWh"), d.get("publishedComponent"), d.get("month"), x["classification"]])

    report = [
        "# Phase 3.21 — H 5058-1 Eq. (19)-(25) source-exact reconstruction", "",
        "## Formal gate", "",
        f"- Compiled branches: `{len(branches)}/8`.",
        f"- Eq. (19)-(25) source-closed branches: `{sum(1 for x in branches if x['Eq19To25SourceInputsClosed'])}/8`.",
        f"- Independent identities: `{len(checks)-len(failed_checks)}/{len(checks)}`; max delta `{max_identity_delta:.12g}`.",
        f"- Integrated two-machine Eq. (20) probe: `{'PASS' if all(multi_checks) else 'FAIL'}`.",
        f"- Production target lookups: `{len(target_hits)}`.",
        f"- Strict H 5058-2 accepted variants: `{accepted}/4`.", "",
        "## Direct 2025 selector results", "",
        "| Variant | Climate | EER | ζ | PLVav | fR |", "|---:|---|---:|---:|---:|---:|",
    ]
    for x in localizations:
        report.append(f"| {x['variant']} | {x['climate']} | {x['eer'] if x['eer'] is not None else '—'} | {x['zeta'] if x['zeta'] is not None else '—'} | {x['plvav']:.6f} | {x['fr'] if x['fr'] is not None else '—'} |")
    report += ["", "## First remaining divergence", "", "| Variant | Climate | First generation divergence | First remaining downstream divergence | Classification |", "|---:|---|---|---|---|"]
    for x in localizations:
        g = x["firstGenerationDivergence"]
        d = x["firstRemainingDownstreamDivergence"]
        gs = "none" if g is None else f"{g['month']}: {g['actualKWh']:.6f} vs {g['expectedKWh']:.2f} ({g['signedDeltaKWh']:+.6f})"
        ds = "none" if d is None else f"{d['month']} / {d['publishedComponent']}: {d['actualKWh']:.6f} vs {d['expectedKWh']:.2f} ({d['signedDeltaKWh']:+.6f})"
        report.append(f"| {x['variant']} | {x['climate']} | {gs} | {ds} | `{x['classification']}` |")
    report += ["", "## Boundary", "", "Eq. (26)-(30) heat rejection, Eq. (31) room circulation fans, Eq. (32)-(60) pump hydraulics and Eq. (61)-(64) final ledger/indicators were not changed in this phase.", ""]
    report_path = art / "H5058_PHASE3_21_EQ19_25_VALIDATION.md"
    report_path.write_text("\n".join(report), encoding="utf-8")

    issues = [
        "# H 5058 Phase 3.21 source issue register", "",
        "| Issue | Classification | Phase 3.21 conclusion |", "|---|---|---|",
        "| Table 11 room-unit EER | `PROVEN_TABLE_TRANSFER_ERROR_CORRECTED` | Compact/SingleSplit/MultiSplit/VRF corrected to 2.5/2.6/2.8/3.4. |",
        "| Legacy ten-bin part-load route | `REPLACED_FOR_AT2025_PRODUCTION` | Eq. (21)/(23) now uses direct annual PLVav from Tables 9/12; legacy catalog is retained only as non-production forensic code. |",
        "| Variant 1 generation target | `PROVEN_PART1_PART2_EQ17_EQ18_OMISSION_CONFLICT` | Direct Table 11/12 factors are closed; residual remains because H 5058-2 implies omission of printed direct-expansion losses. |",
        "| Variant 2 RLT-only route | `VALIDATION_TOPOLOGY_SOURCE_GAP` | Eq. (19)-(25) correctly receives zero generator-useful cooling where the source-exact RLT allocation is zero; no static system is invented. |",
        "| Variant 4 reference generation | `SOURCE_AND_VALIDATION_ALIGNED` | Table 8 ζ=0.71 and Table 9 PLVav=1.20 reproduce all active monthly generation targets to rounding; first residual moves to Eq. (26)-(30). |",
        "| Table 6 heat-rejection mapping | `CARRIED_FORWARD_OPEN` | Open/dry rows remain intentionally unchanged until Phase 3.22. |", "",
    ]
    issue_path = art / "H5058_PHASE3_21_SOURCE_ISSUE_REGISTER.md"
    issue_path.write_text("\n".join(issues), encoding="utf-8")

    formal_pass = len(branches) == 8 and all(x["Eq19To25SourceInputsClosed"] for x in branches) and not failed_checks and all(multi_checks) and not target_hits
    marker = {
        "phase": "3.21", "release": result["release"], "status": "PASS" if formal_pass else "FAIL",
        "passMeaning": "All eight compiled branches materialize source-closed Eq. (19)-(25) generation ledgers, direct Tables 7-12 selectors pass, and the integrated multiple-machine Eq. (20) probe passes. This is not full H 5058-2 acceptance.",
        "compiledBranches": len(branches),
        "sourceClosedEq19To25Branches": result["sourceClosedEq19To25Branches"],
        "identityChecksPassed": result["identityChecksPassed"], "identityChecksTotal": result["identityChecksTotal"],
        "multiMachineProbePassed": all(multi_checks), "productionTargetLookupHits": len(target_hits),
        "h5058_2AcceptedVariants": accepted, "fullH5058SourceSurfaceClosed": False,
        "artifacts": [str(json_path.relative_to(root)), str(csv_path.relative_to(root)), str(report_path.relative_to(root)), str(issue_path.relative_to(root))],
    }
    write_json(art / "FORMAL_PHASE3_21_H5058_EQ19_25_PASS.json", marker)
    print(json.dumps(marker, ensure_ascii=False, indent=2))
    return 0 if formal_pass else 1


if __name__ == "__main__":
    raise SystemExit(main())
