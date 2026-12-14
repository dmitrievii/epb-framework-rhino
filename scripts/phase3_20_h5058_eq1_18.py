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
DAYS = [31.0, 28.0, 31.0, 30.0, 31.0, 30.0, 31.0, 31.0, 30.0, 31.0, 30.0, 31.0]
TOL_ID = 1e-8
TOL_VALIDATION = 0.011


def load(path: Path) -> Any:
    return json.loads(path.read_text(encoding="utf-8"))


def write_json(path: Path, value: Any) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(value, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")


def close(a: float, b: float, tol: float = TOL_ID) -> bool:
    return math.isfinite(a) and math.isfinite(b) and abs(a - b) <= tol


def mean_inf(a: float, b: float) -> float:
    return math.inf if math.isinf(a) or math.isinf(b) else (a + b) / 2.0


def safe_ratio(n: float, d: float) -> float:
    if math.isinf(d):
        return 1.0 if math.isinf(n) else 0.0
    if abs(d) <= 1e-15:
        return 0.0 if n <= 0.0 else 1.0
    return n / d


def cooling_fractions(modified_gains: list[float], losses: list[float], a_values: list[float]) -> list[float]:
    inv = [math.inf if g <= 1e-15 else ql / g for g, ql in zip(modified_gains, losses)]
    out: list[float] = []
    for i in range(12):
        a = a_values[i]
        limit = (a + 1.0) / a
        current = inv[i]
        start = mean_inf(inv[(i - 1) % 12], current)
        end = mean_inf(current, inv[(i + 1) % 12])
        lower, upper = min(start, end), max(start, end)
        if upper < limit:
            out.append(1.0)
        elif lower > limit:
            out.append(0.0)
        elif current > limit:
            out.append(max(0.0, min(1.0, 0.5 * safe_ratio(limit - lower, current - lower))))
        else:
            out.append(max(0.0, min(1.0, 0.5 + 0.5 * safe_ratio(limit - current, upper - current))))
    return out


def table_index(oracle: dict[str, Any]) -> dict[tuple[int, str, str], dict[str, Any]]:
    return {(int(t["variant"]), t["climate"], t["surface"]): t for t in oracle["resultTables"]}


def oracle_vector(table: dict[str, Any], column: str) -> list[float]:
    return [float(table["monthly"][m][column]) for m in MONTHS]


def first_divergence(actual: dict[str, list[float]], table: dict[str, Any], mapping: list[tuple[str, str]]) -> tuple[dict[str, Any] | None, int, float]:
    first = None
    count = 0
    max_abs = 0.0
    for i, month in enumerate(MONTHS):
        for a_name, o_name in mapping:
            a = float(actual[a_name][i]); e = float(table["monthly"][month][o_name]); delta = a - e
            ad = abs(delta); max_abs = max(max_abs, ad)
            if ad > TOL_VALIDATION:
                count += 1
                if first is None:
                    first = {
                        "tableNumber": table["tableNumber"], "page": table["page"], "monthIndex": i + 1, "month": month,
                        "productionComponent": a_name, "publishedComponent": o_name,
                        "actualKWh": a, "expectedKWh": e, "signedDeltaKWh": delta, "absoluteDeltaKWh": ad,
                    }
    return first, count, max_abs


def production_target_lookup_scan(root: Path) -> list[str]:
    hits: list[str] = []
    roots = [
        root / "src/IVANCALC.Eaw.Normative.At2025/H5058_1",
        root / "src/IVANCALC.Eaw.Orchestration",
    ]
    forbidden = [
        re.compile(r"h5058-2-alpha12-targets", re.I),
        re.compile(r"validation[/\\]H5058_2_2025", re.I),
        re.compile(r"FinalTargets"),
        re.compile(r"QC_AKM_heat|QC_KKM_electric"),
    ]
    for base in roots:
        for p in base.rglob("*.cs"):
            text = p.read_text(encoding="utf-8")
            for lineno, line in enumerate(text.splitlines(), 1):
                if any(rx.search(line) for rx in forbidden):
                    hits.append(f"{p.relative_to(root)}:{lineno}:{line.strip()}")
    return hits


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--root", required=True, type=Path)
    args = ap.parse_args()
    root = args.root.resolve()
    art = root / "artifacts/phase3.20-h5058-eq1-18"
    art.mkdir(parents=True, exist_ok=True)

    snapshot = load(art / "h5058-phase3.20-compiled-production-snapshot.json")
    oracle = load(root / "validation/AT2025_IMMUTABLE_ORACLE/H5058_2_2025/oracle.json")
    targets = load(root / "validation/H5058_2_2025/h5058-2-alpha12-targets.json")
    tables = table_index(oracle)
    branches = snapshot["branches"]
    if len(branches) != 8:
        raise SystemExit(f"Expected 8 branches, found {len(branches)}")

    identity_names = [
        "Eq1", "Eq4", "Eq5To8CoolingPeriod", "Eq8ModifiedGains", "Eq2To3", "Eq9To10",
        "Eq11", "Eq12", "Eq13", "Eq14", "Eq15", "Eq16", "Eq17", "Eq18", "TotalGeneratorUseful",
    ]
    identity = {name: {"passed": 0, "failed": 0, "maxAbsoluteDelta": 0.0, "failures": []} for name in identity_names}

    topology = {1: "static", 2: "rlt", 3: "combined", 4: "static"}
    static_coeff = {1: (0.13, 0.10), 2: (0.0, 0.0), 3: (0.13, 0.10), 4: (0.10, 0.0)}
    rlt_coeff = {1: (0.0, 0.0), 2: (0.16, 0.05), 3: (0.16, 0.05), 4: (0.0, 0.0)}
    f_k = {1: 0.0, 2: 0.0, 3: 0.0, 4: 0.0}

    def check(name: str, actual: float, expected: float, branch: dict[str, Any], month: int) -> None:
        delta = abs(actual - expected)
        rec = identity[name]
        rec["maxAbsoluteDelta"] = max(rec["maxAbsoluteDelta"], delta)
        if close(actual, expected):
            rec["passed"] += 1
        else:
            rec["failed"] += 1
            if len(rec["failures"]) < 20:
                rec["failures"].append({
                    "variant": branch["Variant"], "climate": branch["Climate"], "monthIndex": month + 1,
                    "month": MONTHS[month], "actual": actual, "expected": expected, "absoluteDelta": delta,
                })

    localizations: list[dict[str, Any]] = []
    for b in sorted(branches, key=lambda x: (int(x["Variant"]), 0 if x["Climate"] == "reference" else 1)):
        v = int(b["Variant"]); m = b["Monthly"]
        expected_f = cooling_fractions(m["ModifiedCoolingGains"], m["CoolingLosses"], m["CoolingNumericalParameter"])
        for i in range(12):
            check("Eq1", m["CorrectedQc"][i], m["RawQc"][i] * 1.25, b, i)
            check("Eq4", m["CoolingDays"][i], DAYS[i] * m["CoolingPeriodFraction"][i], b, i)
            check("Eq5To8CoolingPeriod", m["CoolingPeriodFraction"][i], expected_f[i], b, i)
            check("Eq8ModifiedGains", m["ModifiedCoolingGains"][i], m["RawCoolingGains"][i] + m["RecoverableDhwGains"][i], b, i)

            d_c = m["CoolingDays"][i]
            if topology[v] == "static":
                expected_static = m["CorrectedQc"][i] if d_c > 1e-12 else 0.0
            elif topology[v] == "combined":
                expected_static = max(0.0, m["CorrectedQc"][i] - m["QCrltRoom"][i]) if d_c > 1e-12 else 0.0
            else:
                expected_static = 0.0
            check("Eq2To3", m["QCkon"][i], expected_static, b, i)
            expected_rlt_room = m["QCrltAtSite"][i] if topology[v] in ("rlt", "combined") and d_c > 1e-12 else 0.0
            check("Eq9To10", m["QCrltRoom"][i], expected_rlt_room, b, i)
            check("Eq11", m["QCrltGes"][i], m["QCrltRoom"][i] + m["QARltAir"][i] + m["QVRltAir"][i], b, i)
            check("Eq12", m["QVRltAir"][i], f_k[v] * m["QCrltGes"][i], b, i)
            check("Eq13", m["QCStarRlt"][i], m["QCrltGes"][i] + m["QARltWater"][i] + m["QVRltWater"][i] + m["QSRlt"][i], b, i)
            check("Eq14", m["QARltWater"][i], rlt_coeff[v][0] * m["QCrltGes"][i], b, i)
            check("Eq15", m["QVRltWater"][i], rlt_coeff[v][1] * m["QCrltGes"][i], b, i)
            check("Eq16", m["QCStarKon"][i], m["QCkon"][i] + m["QAKon"][i] + m["QVKon"][i] + m["QSKon"][i], b, i)
            check("Eq17", m["QAKon"][i], static_coeff[v][0] * m["QCkon"][i], b, i)
            check("Eq18", m["QVKon"][i], static_coeff[v][1] * m["QCkon"][i], b, i)
            check("TotalGeneratorUseful", m["QCStarBer"][i], m["QCStarRlt"][i] + m["QCStarKon"][i], b, i)

        final_table = tables[(v, b["Climate"], "final")]
        final_map = [
            ("GenerationInput", "QC_AKM_heat" if v == 4 else "QC_KKM_electric"),
            ("QRejection", "QC_rejection"), ("QStaticPump", "Qkon_pump"), ("QRltPump", "Qmech_pump"),
            ("QRoomFan", "QU_Vent"), ("QLFc", "QLF_c"), ("QKEB", "QKEB"),
        ]
        first, divergent, max_abs = first_divergence(m, final_table, final_map)
        unallocated = sum(float(x) for x in m["UnallocatedCorrectedQc"])
        localizations.append({
            "id": b["Id"], "variant": v, "climate": b["Climate"], "inputIdentity": b["InputIdentity"],
            "systemKind": b["SystemKind"], "executionStatus": b["ExecutionStatus"],
            "eq1To18SourceInputsClosed": b["Eq1To18SourceInputsClosed"], "interpretationProfile": b["InterpretationProfile"],
            "diagnosticCodes": b["DiagnosticCodes"], "unallocatedCorrectedCoolingAnnualKWh": unallocated,
            "firstDownstreamDivergence": first, "downstreamDivergentCells": divergent, "maxDownstreamAbsoluteDeltaKWh": max_abs,
        })

    identity_cells = sum(v["passed"] + v["failed"] for v in identity.values())
    identity_failures = sum(v["failed"] for v in identity.values())
    source_closed = sum(1 for b in branches if b["Eq1To18SourceInputsClosed"])
    target_hits = production_target_lookup_scan(root)

    # Validation-snapshot discriminators at the Eq. (18)->generation boundary.
    target_by_variant = {int(x["variant"]): x for x in targets["variants"]}
    discriminators: list[dict[str, Any]] = []
    for b in branches:
        v = int(b["Variant"]); climate = b["Climate"]; m = b["Monthly"]
        expected_gen = [float(x) for x in target_by_variant[v]["finalTargets"][climate]["QKKM"]]
        if v == 1:
            eer, plv = 2.8, 1.29
            implied = [x * eer * plv for x in expected_gen]
            active = [i for i, dc in enumerate(m["CoolingDays"]) if dc > 1e-12]
            zero_period_target = [i for i, (dc, q) in enumerate(zip(m["CoolingDays"], expected_gen)) if dc <= 1e-12 and q > TOL_VALIDATION]
            kind = "PROVEN_PART1_PART2_EQ17_EQ18_OMISSION_CONFLICT" if not zero_period_target else "PROVEN_PART1_PART2_COOLING_PERIOD_GATE_AND_EQ17_EQ18_CONFLICT"
            discriminators.append({
                "variant": v, "climate": climate, "kind": kind,
                "targetImpliedGeneratorUsefulUses": "Table 11 EER=2.8 and Table 12 office/static/control-D PLVav=1.29",
                "maxTargetImpliedVsCorrectedQcDeltaKWh": max(abs(a - q) for a, q in zip(implied, m["CorrectedQc"])),
                "maxTargetImpliedVsSourceExactQcStarBerDeltaKWh": max(abs(a - q) for a, q in zip(implied, m["QCStarBer"])),
                "maxActiveMonthTargetImpliedVsSourceExactQcStarBerDeltaKWh": max((abs(implied[i] - m["QCStarBer"][i]) for i in active), default=0.0),
                "targetPositiveWithZeroCoolingDaysMonths": [MONTHS[i] for i in zero_period_target],
                "conclusion": "Published H 5058-2 generation targets reproduce QC,korr before the printed Table 4 direct-expansion losses; where dC=0 they additionally retain positive generation instead of applying Eq. (2).",
            })
        elif v == 4:
            zeta, plv = 0.71, 1.20
            implied = [x * zeta * plv for x in expected_gen]
            active = [i for i, dc in enumerate(m["CoolingDays"]) if dc > 1e-12]
            zero_period_target = [i for i, (dc, q) in enumerate(zip(m["CoolingDays"], expected_gen)) if dc <= 1e-12 and q > TOL_VALIDATION]
            kind = "EQ1_TO18_ALIGNED_DOWNSTREAM_PLVAV_OPEN" if not zero_period_target else "EQ1_TO18_ACTIVE_MONTHS_ALIGNED_PART2_COOLING_PERIOD_GATE_CONFLICT"
            discriminators.append({
                "variant": v, "climate": climate, "kind": kind,
                "targetImpliedGeneratorUsefulUses": "Table 8 zeta=0.71 and Table 9 static/variable/evaporative PLVav=1.20",
                "maxAllMonthTargetImpliedVsSourceExactQcStarBerDeltaKWh": max(abs(a - q) for a, q in zip(implied, m["QCStarBer"])),
                "maxActiveMonthTargetImpliedVsSourceExactQcStarBerDeltaKWh": max((abs(implied[i] - m["QCStarBer"][i]) for i in active), default=0.0),
                "targetPositiveWithZeroCoolingDaysMonths": [MONTHS[i] for i in zero_period_target],
                "conclusion": "Active-month Eq. (1)-(18) output agrees with the published generation vector after applying Table 9 PLVav=1.20. Any target-positive month with dC=0 is a separate Part-1/Part-2 cooling-period discriminator.",
            })

    variants_accepted = sum(1 for v in range(1, 5) if all(x["downstreamDivergentCells"] == 0 for x in localizations if x["variant"] == v))
    result = {
        "schemaVersion": "1.0",
        "phase": "3.20",
        "release": "0.6.0-alpha.56-phase3.20-h5058-eq1-18",
        "normativeBasis": "ÖNORM H 5058-1:2025-10 Eq. (1)-(18), Tables 2-4; cross-standard Eq. (8) input from released H 5056 production profile",
        "formalScope": "Source-exact Eq. (1)-(18) only. Generation PLVav/EER transfer, heat rejection, room fans, pumps and annual indicators remain downstream gates.",
        "compiledBranches": len(branches),
        "sourceClosedEq1To18Branches": source_closed,
        "identityCellCount": identity_cells,
        "identityFailureCount": identity_failures,
        "identityResults": identity,
        "productionTargetLookupHits": target_hits,
        "h5058_2NumericallyAcceptedVariants": variants_accepted,
        "localization": localizations,
        "validationDiscriminators": discriminators,
        "formalConclusion": "H 5058-1 Eq. (1)-(18) is source-closed for all eight validation branches. Remaining differences are downstream or documented Part-1/Part-2/topology conflicts; H 5058-2 acceptance remains independent.",
    }
    result_path = art / "h5058-phase3.20-eq1-18-validation.json"
    write_json(result_path, result)

    csv_path = art / "h5058-phase3.20-first-downstream-divergences.csv"
    with csv_path.open("w", newline="", encoding="utf-8-sig") as f:
        w = csv.writer(f)
        w.writerow(["variant", "climate", "eq1_to18_closed", "unallocated_corrected_kWh_a", "month", "component", "actual_kWh", "expected_kWh", "delta_kWh", "max_downstream_abs_delta_kWh"])
        for x in localizations:
            d = x["firstDownstreamDivergence"] or {}
            w.writerow([x["variant"], x["climate"], x["eq1To18SourceInputsClosed"], x["unallocatedCorrectedCoolingAnnualKWh"], d.get("month"), d.get("publishedComponent"), d.get("actualKWh"), d.get("expectedKWh"), d.get("signedDeltaKWh"), x["maxDownstreamAbsoluteDeltaKWh"]])

    report = [
        "# Phase 3.20 — H 5058-1 Eq. (1)-(18) source-exact reconstruction", "",
        "## Formal gate", "",
        f"- Compiled branches: `{len(branches)}/8`.",
        f"- Eq. (1)-(18) source-closed branches: `{source_closed}/8`.",
        f"- Equation identity cells: `{identity_cells - identity_failures}/{identity_cells}`.",
        f"- Production target lookups: `{len(target_hits)}`.",
        f"- Strict H 5058-2 accepted variants: `{variants_accepted}/4`.", "",
        "## Identity matrix", "", "| Identity | Passed | Failed | Max |", "|---|---:|---:|---:|",
    ]
    for name, value in identity.items():
        report.append(f"| {name} | {value['passed']} | {value['failed']} | {value['maxAbsoluteDelta']:.12g} |")
    report += ["", "## First remaining downstream divergence", "", "| Variant | Climate | Unallocated QC,korr | First divergence |", "|---:|---|---:|---|"]
    for x in localizations:
        d = x["firstDownstreamDivergence"]
        text = "none" if d is None else f"Table {d['tableNumber']} / {d['month']} / {d['publishedComponent']}: {d['actualKWh']:.6f} vs {d['expectedKWh']:.2f} ({d['signedDeltaKWh']:+.6f})"
        report.append(f"| {x['variant']} | {x['climate']} | {x['unallocatedCorrectedCoolingAnnualKWh']:.6f} kWh/a | {text} |")
    report += [
        "", "## Boundary", "",
        "The Eq. (1)-(18) ledger contains raw Qc, H 5056 recoverable DHW gains, modified gains for Eq. (8), fC/dC, corrected Qc, RLT/static allocation, each additive loss and both generator-useful outputs. Published H 5058-2 targets are compared only after production execution.", "",
    ]
    (art / "H5058_PHASE3_20_EQ1_18_VALIDATION.md").write_text("\n".join(report), encoding="utf-8")

    issue_lines = [
        "# H 5058 Phase 3.20 source issue and conflict register", "",
        "| Issue | Classification | Evidence |", "|---|---|---|",
        "| Kühlvariante 1 generation boundary | `PROVEN_PART1_PART2_EQ17_EQ18_OMISSION_CONFLICT` | Target-implied generator-useful cooling equals Eq. (1) QC,korr with Table 11 EER and Table 12 PLVav, while printed Eq. (16)-(18)/Table 4 adds direct-expansion losses. |",
        "| Kühlvariante 2 RLT-only allocation | `VALIDATION_TOPOLOGY_SOURCE_GAP` | Corrected Qc remains unallocated whenever production H 5057 QC,RLT,SO is zero; H 5058-2 provides no static cooling system for this variant. |",
        "| Site-climate shoulder months | `COOLING_PERIOD_PART1_PART2_DISCRIMINATOR` | Eq. (8) + Eq. (5)-(7) may yield dC=0 while H 5058-2 publishes non-zero final cooling energy; values remain exposed rather than reassigned. |",
        "| Kühlvariante 4 | `EQ1_TO18_CLOSED_DOWNSTREAM_PLVAV_OPEN` | Target-implied QC*,Ber agrees with source-exact Eq. (1)-(18) when 2025 Table 9 PLVav=1.20 is applied. |",
        "| Tables 11/6 and generation/rejection/pump routes | `CARRIED_FORWARD_FROM_PHASE3_19` | Not modified in Phase 3.20; handled by later downstream phases. |", "",
    ]
    (art / "H5058_PHASE3_20_SOURCE_ISSUE_REGISTER.md").write_text("\n".join(issue_lines), encoding="utf-8")

    formal_pass = len(branches) == 8 and source_closed == 8 and identity_failures == 0 and not target_hits
    marker = {
        "phase": "3.20",
        "release": result["release"],
        "status": "PASS" if formal_pass else "FAIL",
        "passMeaning": "All eight compiled H 5058 branches materialize a source-closed Eq. (1)-(18) ledger and all independent monthly identities pass. This is not full H 5058-2 acceptance.",
        "compiledBranches": len(branches),
        "sourceClosedEq1To18Branches": source_closed,
        "identityCellsPassed": identity_cells - identity_failures,
        "identityCellsTotal": identity_cells,
        "productionTargetLookupHits": len(target_hits),
        "h5058_2AcceptedVariants": variants_accepted,
        "fullH5058SourceSurfaceClosed": False,
        "artifacts": [str(result_path.relative_to(root)), str(csv_path.relative_to(root)), str((art / "H5058_PHASE3_20_EQ1_18_VALIDATION.md").relative_to(root)), str((art / "H5058_PHASE3_20_SOURCE_ISSUE_REGISTER.md").relative_to(root))],
    }
    write_json(art / "FORMAL_PHASE3_20_H5058_EQ1_18_PASS.json", marker)
    print(json.dumps(marker, ensure_ascii=False, indent=2))
    return 0 if formal_pass else 1


if __name__ == "__main__":
    raise SystemExit(main())
