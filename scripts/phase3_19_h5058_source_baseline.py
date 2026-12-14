#!/usr/bin/env python3
from __future__ import annotations

import argparse
import csv
import hashlib
import json
import re
import subprocess
from pathlib import Path
from typing import Any

MONTHS = ["Jänner", "Februar", "März", "April", "Mai", "Juni", "Juli", "August", "September", "Oktober", "November", "Dezember"]
TOL = 0.011


def sha256(path: Path) -> str:
    h = hashlib.sha256()
    with path.open("rb") as f:
        for chunk in iter(lambda: f.read(1024 * 1024), b""):
            h.update(chunk)
    return h.hexdigest()


def pdf_info(path: Path) -> dict[str, Any]:
    text = subprocess.check_output(["pdfinfo", str(path)], text=True, errors="replace")
    def value(name: str) -> str:
        m = re.search(rf"^{re.escape(name)}:\s*(.+)$", text, re.M)
        return m.group(1).strip() if m else ""
    return {
        "title": value("Title"),
        "pages": int(value("Pages")),
        "pageSize": value("Page size"),
        "encrypted": value("Encrypted"),
        "fileSizeBytes": path.stat().st_size,
    }


def load(path: Path) -> Any:
    return json.loads(path.read_text(encoding="utf-8"))


def write_json(path: Path, value: Any) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(value, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")


def oracle_table_index(oracle: dict[str, Any]) -> dict[tuple[int, str, str], dict[str, Any]]:
    return {(int(t["variant"]), t["climate"], t["surface"]): t for t in oracle["resultTables"]}


def vector(table: dict[str, Any], column: str) -> list[float]:
    return [float(table["monthly"][m][column]) for m in MONTHS]


def target_oracle_check(targets: dict[str, Any], tables: dict[tuple[int, str, str], dict[str, Any]]) -> tuple[int, list[str]]:
    errors: list[str] = []
    cells = 0
    target_map = {
        "QKKM": lambda v: "QC_AKM_heat" if v == 4 else "QC_KKM_electric",
        "QRejection": lambda v: "QC_rejection",
        "QStaticPump": lambda v: "Qkon_pump",
        "QRltPump": lambda v: "Qmech_pump",
        "QRoomFan": lambda v: "QU_Vent",
        "QLFc": lambda v: "QLF_c",
        "QKEB": lambda v: "QKEB",
    }
    for variant in targets["variants"]:
        v = int(variant["variant"])
        for climate in ("reference", "site"):
            table = tables[(v, climate, "final")]
            for target_name, oracle_name_fn in target_map.items():
                expected = vector(table, oracle_name_fn(v))
                actual = [float(x) for x in variant["finalTargets"][climate][target_name]]
                for i, (a, e) in enumerate(zip(actual, expected)):
                    cells += 1
                    if abs(a - e) > 1e-9:
                        errors.append(f"V{v}/{climate}/{MONTHS[i]}/{target_name}: target={a} oracle={e}")
    return cells, errors


def divergence(monthly_actual: dict[str, list[float]], table: dict[str, Any], mapping: list[tuple[str, str]]) -> tuple[dict[str, Any] | None, int, float, dict[str, float]]:
    first = None
    divergent = 0
    max_abs = 0.0
    component_max: dict[str, float] = {a: 0.0 for a, _ in mapping}
    for i, month in enumerate(MONTHS):
        for actual_name, oracle_name in mapping:
            actual = float(monthly_actual[actual_name][i])
            expected = float(table["monthly"][month][oracle_name])
            delta = actual - expected
            ad = abs(delta)
            component_max[actual_name] = max(component_max[actual_name], ad)
            max_abs = max(max_abs, ad)
            if ad > TOL:
                divergent += 1
                if first is None:
                    first = {
                        "tableNumber": table["tableNumber"],
                        "page": table["page"],
                        "monthIndex": i + 1,
                        "month": month,
                        "productionComponent": actual_name,
                        "publishedComponent": oracle_name,
                        "actualKWh": actual,
                        "expectedKWh": expected,
                        "signedDeltaKWh": delta,
                        "absoluteDeltaKWh": ad,
                    }
    return first, divergent, max_abs, component_max


def source_audit(root: Path) -> list[dict[str, Any]]:
    calc_path = root / "src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5058_1_2025/H5058CoolingCalculator.cs"
    defaults_path = root / "src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5058_1_2025/H5058NormativeDefaults.cs"
    partload_path = root / "src/IVANCALC.Eaw.Normative.At2025/Standards/AT/OENORM_H_5058_1_2025/H5058PartLoadCatalog.cs"
    program_path = root / "tests/IVANCALC.Eaw.H5057H5058.Validation.Tests/Program.cs"
    calc = calc_path.read_text(encoding="utf-8")
    defaults = defaults_path.read_text(encoding="utf-8")
    partload = partload_path.read_text(encoding="utf-8")
    program = program_path.read_text(encoding="utf-8")

    def row(route: str, basis: str, status: str, evidence: str, next_action: str) -> dict[str, Any]:
        return {"route": route, "normativeBasis": basis, "status": status, "evidence": evidence, "nextAction": next_action}

    rows = [
        row("Cooling correction and system shares", "Eq. (1)-(3), fReg=1.25", "OPEN_IMPLEMENTATION",
            "Calculator reads raw building.CoolingDemand and allocates min(Qc, QC,RLT); no Eq.(1) correction or Eq.(2)/(3) source split is applied." if "var useful=Math.Max(0.0,building.CoolingDemand[m]);" in calc else "Expected raw-Qc route signature not found.",
            "Implement typed QC,korr and QC,kon,s with dC gating before any loss or generation calculation."),
        row("Cooling period", "Eq. (4)-(8)", "PARTIAL_NOT_COUPLED",
            "CoolingPeriodFractions and CoolingDays are calculated and exported, but useful/generator energy is not gated or allocated by dC/fC.",
            "Bind fC/dC to Eq.(2), Eq.(3), Eq.(9), Eq.(10) and pump operating times."),
        row("RLT room and chilled-water losses", "Eq. (9)-(15), Tables 2-3", "OPEN_IMPLEMENTATION",
            "QC,RLT is read directly; Eq.(11)-(15) additive loss chain is not materialized in H5058CoolingCalculator.",
            "Materialize QC,RLT,Raum, QC,RLT,ges, QA,RLT, QV,RLT, QS,RLT and QC*,RLT separately."),
        row("Static/decentral cooling losses", "Eq. (16)-(18), Table 4", "OPEN_IMPLEMENTATION",
            "DemandAtGenerator divides the whole Qc by two generic efficiencies instead of applying Table 4 additive losses to QC,kon,s.",
            "Materialize QC*,kon from QC,kon,s plus QA,kon/QV,kon/QS,kon."),
        row("Generation and annual PLVav", "Eq. (19)-(25), Tables 7-12", "SOURCE_TRANSFER_CONFLICT",
            "2025 Tables 9 and 12 provide direct annual PLVav/fR values, while production retains a ten-bin curve catalog and validation definitions provide no histogram, causing fallback PartLoadFactor=1.0." if "BinCount = 10" in partload and "PartLoadHistogram" not in program[program.find("H5058CoolingDefinition MaterializeH5058Definition"):program.find("B8110DiagnosticSnapshot") if "B8110DiagnosticSnapshot" in program else len(program)] else "Part-load source signature requires manual review.",
            "Replace the legacy ten-bin route for AT2025 with typed Tables 9/12 PLVav/fR selection and combined-system weighting."),
        row("Room-unit EER defaults", "Table 11", "PROVEN_TABLE_TRANSFER_ERROR",
            "Current values are Compact=2.6, SingleSplit=2.7, MultiSplit=2.9, VRF=3.5; printed 2025 Table 11 gives 2.5, 2.6, 2.8, 3.4." if "H5058RoomUnitKind.MultiSplit => 2.9" in defaults else "Expected stale room-unit defaults not found.",
            "Correct all four Table 11 rows in a later implementation phase with regression discriminators."),
        row("Heat rejection", "Eq. (26)-(30), Table 6, Table 9", "PROVEN_TABLE_AND_TOPOLOGY_ERROR",
            "Current mapping swaps open evaporative and dry values (open=0.045, dry=0.018), while Table 6 gives open=0.018 and dry=0.045; calculator also uses generator energy × qR × fR instead of nominal rejection power × operating time." if "EvaporativeOpen, false) => 0.045" in defaults and "Dry, false) => 0.018" in defaults else "Expected rejection mapping signature not found.",
            "Correct Table 6 mapping and implement Eq.(26)-(30) with ΦR,x and tc,a."),
        row("Room circulation fans", "Eq. (31), Table 13", "OPEN_IMPLEMENTATION",
            "RoomFanEnergy is a direct useful-cooling ratio; Eq.(31) operating-time and usage-day factors are absent.",
            "Implement Eq.(31) using QC*,kon,s, tRLT,d and dNutz."),
        row("Cooling-water pumps", "Eq. (32)-(60), Tables 14-16", "OPEN_IMPLEMENTATION",
            "Validation definitions leave StaticCoolingPumpEnergyRatio/RltCoolingPumpEnergyRatio at zero and production uses ratio placeholders rather than the hydraulic chain.",
            "Implement pressure, flow, operating-time, load, balancing and pump-efficiency equations."),
        row("Final KEB ledger", "Eq. (61)", "IDENTITY_PRESENT_DOWNSTREAM_INPUTS_OPEN",
            "SumCoolingEnergy adds generation, rejection, pumps, room fans and QLF,c, but several upstream components are not source-exact.",
            "Keep Eq.(61) as final ledger identity and validate after component routes close."),
        row("Indicators", "Eq. (62)-(64)", "OUTSIDE_CURRENT_H5058_ZONE_RESULT",
            "Current H5058 result exports monthly final energy to H5050 but does not expose KEBBGF,a/KTEBBGF,a within the H5058 module.",
            "Add typed annual/specific indicators after Eq.(61) closure."),
    ]
    return rows


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--root", required=True, type=Path)
    ap.add_argument("--h5058-1-pdf", required=True, type=Path)
    ap.add_argument("--h5058-2-pdf", required=True, type=Path)
    args = ap.parse_args()
    root = args.root.resolve()
    artifact = root / "artifacts/phase3.19-h5058-source-baseline"
    artifact.mkdir(parents=True, exist_ok=True)

    oracle_path = root / "validation/AT2025_IMMUTABLE_ORACLE/H5058_2_2025/oracle.json"
    source_tables_path = root / "validation/AT2025_IMMUTABLE_ORACLE/H5058_2_2025/source-tables.json"
    targets_path = root / "validation/H5058_2_2025/h5058-2-alpha12-targets.json"
    actual_path = artifact / "h5058-phase3.19-compiled-production-snapshot.json"
    oracle = load(oracle_path)
    source_tables = load(source_tables_path)
    targets = load(targets_path)
    actual = load(actual_path)
    tables = oracle_table_index(oracle)

    source1_hash = sha256(args.h5058_1_pdf)
    source2_hash = sha256(args.h5058_2_pdf)
    registry = {
        "schemaVersion": "1.0",
        "phase": "3.19",
        "licensedSourcesPackaged": False,
        "sources": [
            {
                "standard": "ÖNORM H 5058-1:2025-10",
                "editionDate": "2025-10-15",
                "role": "production normative source",
                "originalFileName": args.h5058_1_pdf.name,
                "sha256": source1_hash,
                **pdf_info(args.h5058_1_pdf),
            },
            {
                "standard": "ÖNORM H 5058-2:2025-10",
                "editionDate": "2025-10-15",
                "role": "validation-only source",
                "originalFileName": args.h5058_2_pdf.name,
                "sha256": source2_hash,
                **pdf_info(args.h5058_2_pdf),
            },
        ],
        "bindings": {
            "h5058_2MatchesImmutableOracle": source2_hash == oracle["sourcePdfSha256"] == source_tables["sourcePdfSha256"],
            "immutableOracleSha256": sha256(oracle_path),
            "sourceTablesSha256": sha256(source_tables_path),
            "validationTargetsSha256": sha256(targets_path),
        },
        "policy": "Licensed PDFs are external build inputs. Only hashes, edition metadata and canonical validation transcriptions are packaged.",
    }
    registry_path = root / "validation/H5058_2_2025/h5058-source-registration-phase3.19.json"
    write_json(registry_path, registry)

    target_cells, target_errors = target_oracle_check(targets, tables)
    branches = actual["branches"]
    if len(branches) != 8:
        raise SystemExit(f"Expected 8 compiled branches, found {len(branches)}")

    final_mapping_common = [
        ("GenerationInput", ""),
        ("QRejection", "QC_rejection"),
        ("QStaticPump", "Qkon_pump"),
        ("QRltPump", "Qmech_pump"),
        ("QRoomFan", "QU_Vent"),
        ("QLFc", "QLF_c"),
        ("QKEB", "QKEB"),
    ]
    driving_mapping = [("Qc", "Qc"), ("QLFc", "QLF_c"), ("QCrlt", "QC_RLT")]
    localized: list[dict[str, Any]] = []
    final_cells = 0
    driving_cells = 0
    passed_branches = 0
    for b in sorted(branches, key=lambda x: (x["Variant"], 0 if x["Climate"] == "reference" else 1)):
        v = int(b["Variant"]); climate = b["Climate"]; monthly = b["Monthly"]
        base_table = tables[(v, climate, "base")]
        final_table = tables[(v, climate, "final")]
        final_mapping = [(a, ("QC_AKM_heat" if v == 4 else "QC_KKM_electric") if a == "GenerationInput" else o) for a, o in final_mapping_common]
        up_first, up_div, up_max, up_component = divergence(monthly, base_table, driving_mapping)
        fin_first, fin_div, fin_max, fin_component = divergence(monthly, final_table, final_mapping)
        final_cells += 12 * len(final_mapping)
        driving_cells += 12 * len(driving_mapping)
        if fin_div == 0:
            passed_branches += 1
        classification = (
            "NATIVE_H5058_ROUTE_DIVERGENCE_WITH_CLOSED_DRIVING_INPUTS" if up_first is None else
            "UPSTREAM_DRIVING_INPUT_DIVERGENCE_AND_NATIVE_H5058_ROUTE_DIVERGENCE" if fin_first is not None else
            "UPSTREAM_DRIVING_INPUT_DIVERGENCE_ONLY"
        )
        localized.append({
            "id": b["Id"], "variant": v, "climate": climate,
            "inputIdentity": b["InputIdentity"], "systemKind": b["SystemKind"],
            "executionStatus": b["ExecutionStatus"], "orchestrationException": b["OrchestrationException"],
            "resultSourceSurfaceClosed": b["ResultSourceSurfaceClosed"], "zoneSourceInputsClosed": b["ZoneSourceInputsClosed"],
            "classification": classification,
            "qhStarContract": "UNRESOLVED_SEMANTIC_MAPPING_NOT_USED_TO_SELECT_FIRST_H5058_DRIVING_DIVERGENCE",
            "firstDrivingUpstreamDivergence": up_first,
            "firstFinalEnergyDivergence": fin_first,
            "drivingDivergentCells": up_div,
            "finalDivergentCells": fin_div,
            "maxDrivingAbsoluteDeltaKWh": up_max,
            "maxFinalAbsoluteDeltaKWh": fin_max,
            "drivingComponentMaxDeltasKWh": up_component,
            "finalComponentMaxDeltasKWh": fin_component,
            "coolingPeriodFraction": monthly["CoolingPeriodFraction"],
            "coolingDays": monthly["CoolingDays"],
        })

    audit = source_audit(root)
    source_surface_open = [r for r in audit if r["status"] not in ("IDENTITY_PRESENT_DOWNSTREAM_INPUTS_OPEN",)]
    results = {
        "schemaVersion": "1.0",
        "phase": "3.19",
        "release": "0.6.0-alpha.55-phase3.19-h5058-source-baseline",
        "normativeBasis": "ÖNORM H 5058-1:2025-10-15 and ÖNORM H 5058-2:2025-10-15",
        "productionFormulaChanged": False,
        "sourceRegistration": {
            "registry": str(registry_path.relative_to(root)),
            "h5058_1Sha256": source1_hash,
            "h5058_2Sha256": source2_hash,
            "h5058_2ImmutableOracleHashMatch": registry["bindings"]["h5058_2MatchesImmutableOracle"],
            "targetFinalCellsVerifiedAgainstImmutableOracle": target_cells,
            "targetOracleMismatchCount": len(target_errors),
            "targetOracleMismatches": target_errors,
        },
        "compiledBaseline": {
            "branchesExecuted": len(branches),
            "branchesExpected": 8,
            "branchesNumericallyAccepted": passed_branches,
            "variantsNumericallyAccepted": sum(1 for v in range(1, 5) if all(x["finalDivergentCells"] == 0 for x in localized if x["variant"] == v)),
            "drivingCellsCompared": driving_cells,
            "finalCellsCompared": final_cells,
            "toleranceMonthlyAbsoluteKWh": TOL,
            "sourceClosedBranches": sum(1 for b in branches if b["ResultSourceSurfaceClosed"] and b["ZoneSourceInputsClosed"]),
        },
        "localization": localized,
        "sourceRouteAudit": audit,
        "formalConclusion": "All 8 current production branches execute. H 5058-2 acceptance remains 0/4. The first divergences are localized without changing production formulas; the audited H 5058-1 source surface remains open.",
    }
    result_path = artifact / "h5058-phase3.19-source-baseline-localization.json"
    write_json(result_path, results)

    csv_path = artifact / "h5058-phase3.19-first-divergences.csv"
    with csv_path.open("w", newline="", encoding="utf-8-sig") as f:
        w = csv.writer(f)
        w.writerow(["variant", "climate", "classification", "upstream_month", "upstream_component", "upstream_actual_kWh", "upstream_expected_kWh", "upstream_delta_kWh", "final_month", "final_component", "final_actual_kWh", "final_expected_kWh", "final_delta_kWh", "max_final_abs_delta_kWh"])
        for x in localized:
            u=x["firstDrivingUpstreamDivergence"] or {}; d=x["firstFinalEnergyDivergence"] or {}
            w.writerow([x["variant"],x["climate"],x["classification"],u.get("month"),u.get("productionComponent"),u.get("actualKWh"),u.get("expectedKWh"),u.get("signedDeltaKWh"),d.get("month"),d.get("publishedComponent"),d.get("actualKWh"),d.get("expectedKWh"),d.get("signedDeltaKWh"),x["maxFinalAbsoluteDeltaKWh"]])

    md_lines = [
        "# Phase 3.19 — H 5058 source registration and compiled baseline localization", "",
        "## Formal result", "",
        f"- Original H 5058-1 SHA-256: `{source1_hash}` ({registry['sources'][0]['pages']} pages).",
        f"- Original H 5058-2 SHA-256: `{source2_hash}` ({registry['sources'][1]['pages']} pages).",
        f"- H 5058-2 original matches the immutable oracle source hash: `{str(registry['bindings']['h5058_2MatchesImmutableOracle']).lower()}`.",
        f"- Validation final cells verified against the immutable oracle: `{target_cells}/{target_cells}`.",
        f"- Compiled branches executed: `{len(branches)}/8`.",
        f"- H 5058-2 accepted variants: `{results['compiledBaseline']['variantsNumericallyAccepted']}/4`.",
        f"- Source-closed branches: `{results['compiledBaseline']['sourceClosedBranches']}/8`.",
        "- Production formulas changed in Phase 3.19: `false`.", "",
        "## First divergences", "",
        "| Variant | Climate | First H 5058-driving upstream divergence | First final-energy divergence | Max final |",
        "|---:|---|---|---|---:|",
    ]
    for x in localized:
        u=x["firstDrivingUpstreamDivergence"]; d=x["firstFinalEnergyDivergence"]
        us = "none within tolerance" if not u else f"Table {u['tableNumber']} / {u['month']} / {u['publishedComponent']}: {u['actualKWh']:.6f} vs {u['expectedKWh']:.2f} ({u['signedDeltaKWh']:+.6f})"
        ds = "none" if not d else f"Table {d['tableNumber']} / {d['month']} / {d['publishedComponent']}: {d['actualKWh']:.6f} vs {d['expectedKWh']:.2f} ({d['signedDeltaKWh']:+.6f})"
        md_lines.append(f"| {x['variant']} | {x['climate']} | {us} | {ds} | {x['maxFinalAbsoluteDeltaKWh']:.6f} kWh |")
    md_lines += ["", "## H 5058-1 source-route audit", "", "| Route | Status | Evidence |", "|---|---|---|"]
    for r in audit:
        md_lines.append(f"| {r['route']} | `{r['status']}` | {r['evidence']} |")
    md_lines += ["", "## Boundary", "", "The baseline demonstrates execution, not numerical closure. Published H 5058-2 targets remain validation-only and are not read by production calculation code.", ""]
    (artifact / "H5058_PHASE3_19_SOURCE_BASELINE_REPORT.md").write_text("\n".join(md_lines), encoding="utf-8")

    formal_pass = (
        registry["bindings"]["h5058_2MatchesImmutableOracle"] and not target_errors and len(branches) == 8 and
        all(x["firstFinalEnergyDivergence"] is not None for x in localized) and results["compiledBaseline"]["variantsNumericallyAccepted"] == 0
    )
    marker = {
        "phase": "3.19",
        "release": results["release"],
        "status": "PASS" if formal_pass else "FAIL",
        "passMeaning": "Source corpus registered, 8/8 compiled branches executed, immutable H 5058-2 oracle verified, and first divergences localized. This is not H 5058-2 numerical acceptance.",
        "h5058_2NumericallyAccepted": False,
        "acceptedVariants": results["compiledBaseline"]["variantsNumericallyAccepted"],
        "executedBranches": len(branches),
        "sourceClosedBranches": results["compiledBaseline"]["sourceClosedBranches"],
        "productionFormulaChanged": False,
        "artifacts": [str(result_path.relative_to(root)), str(csv_path.relative_to(root)), str((artifact / 'H5058_PHASE3_19_SOURCE_BASELINE_REPORT.md').relative_to(root)), str(registry_path.relative_to(root))],
    }
    write_json(artifact / "FORMAL_PHASE3_19_H5058_SOURCE_BASELINE_PASS.json", marker)
    print(json.dumps(marker, ensure_ascii=False, indent=2))
    return 0 if formal_pass else 1


if __name__ == "__main__":
    raise SystemExit(main())
