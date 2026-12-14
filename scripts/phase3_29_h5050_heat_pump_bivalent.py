#!/usr/bin/env python3
"""Formal Phase 3.29 source-route validator for H 5050 combinations 20, 26, 32 and 33.

The validator deliberately separates source/equation/carrier closure from strict H 5050-2
numerical acceptance. Published H 5050-2 targets are read only from the independent execution
census evidence and are never production inputs.
"""
from __future__ import annotations

import argparse
import csv
import hashlib
import json
import math
from datetime import datetime, timezone
from pathlib import Path
from typing import Any

RELEASE = "0.6.0-alpha.65-phase3.29-h5050-heat-pump-bivalent-closure"
SELECTED_IDS = ("20", "26", "32", "33")
EXPECTED_CASE_MAX_DELTA = {
    "20": 13.143968966512283,
    "26": 13.937798339890472,
    "32": 2.760590139878637,
    "33": 7.357116367360561,
}
IDENTITY_TOL = 1e-9
NUMERIC_TOL = 1e-8


def load_json(path: Path) -> dict[str, Any]:
    return json.loads(path.read_text(encoding="utf-8"))


def write_json(path: Path, value: Any) -> None:
    path.write_text(json.dumps(value, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")


def close(actual: float, expected: float, tolerance: float = NUMERIC_TOL) -> None:
    if not math.isclose(actual, expected, rel_tol=0.0, abs_tol=tolerance):
        raise AssertionError(f"Expected {expected!r}, got {actual!r}")


def positive(route: dict[str, Any], *keys: str) -> None:
    for key in keys:
        if not route[key] > 0.0:
            raise AssertionError(f"Expected positive {key}, got {route[key]!r}")


def zero(route: dict[str, Any], *keys: str) -> None:
    for key in keys:
        close(route[key], 0.0, 1e-10)


def assert_gas_absorption_identity(route: dict[str, Any]) -> None:
    # Q_env = 0.40 Q*, Q_gas = 1.25 Q*; therefore Q_gas / Q_env = 3.125.
    close(route["gaseousHeating"], 3.125 * route["environmentalHeating"], 1e-7)
    close(route["gaseousDhw"], 3.125 * route["environmentalDhw"], 1e-7)


def compact_route(route: dict[str, Any]) -> dict[str, Any]:
    return {k: v for k, v in route.items() if k != "coverageNote"}


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("--root", type=Path, default=Path(__file__).resolve().parents[1])
    parser.add_argument("--artifact", type=Path, default=None)
    args = parser.parse_args()
    root = args.root.resolve()
    artifact = (args.artifact or root / "artifacts" / "phase3.29-h5050-heat-pump-bivalent-closure").resolve()
    artifact.mkdir(parents=True, exist_ok=True)
    census_path = artifact / "full-census" / "h5050-phase3.29-execution-census.json"
    census = load_json(census_path)

    assert census["release"] == RELEASE
    assert census["passed"] is True
    summary = census["summary"]
    assert summary == {
        "registered": 44,
        "executedComplete": 44,
        "executedPartial": 0,
        "blocked": 0,
        "strictAccepted": 0,
        "openBlockers": 12,
        "productionTargetLookupHits": 0,
        "scenariosMaterialized": 264,
        "completeScenarios": 264,
    }

    cases = {row["id"]: row for row in census["cases"]}
    branches = {(row["id"], row["climate"]): row for row in census["branches"]}
    selected_results: list[dict[str, Any]] = []
    for case_id in SELECTED_IDS:
        case = cases[case_id]
        assert case["executionStatus"] == "EXECUTED_COMPLETE"
        assert case["scenarioCount"] == 6 and case["completeScenarioCount"] == 6
        assert case["strictPart2Accepted"] is False
        assert case["blockerOpen"] is False and case["blockerCategory"] == "NONE"
        assert case["h5056SourceClosed"] is True
        assert case["carrierRoute"] is not None
        close(case["maxMetricDelta"], EXPECTED_CASE_MAX_DELTA[case_id])
        if case["carrierRoute"]["carrierIdentityMaxDelta"] > IDENTITY_TOL:
            raise AssertionError(f"Carrier identity failed for case {case_id}")

        branch_result: dict[str, Any] = {}
        for climate in ("reference", "site"):
            branch = branches[(case_id, climate)]
            assert branch["executionStatus"] == "EXECUTED_COMPLETE" and branch["complete"] is True
            assert branch["blockerCategory"] == "NONE"
            route = branch.get("carrierRoute")
            assert route is not None
            if route["carrierIdentityMaxDelta"] > IDENTITY_TOL:
                raise AssertionError(f"Carrier identity failed for case {case_id}/{climate}")
            branch_result[climate] = {
                "actual": branch["actual"],
                "target": branch["target"],
                "delta": branch["delta"],
                "maxDelta": branch["maxDelta"],
                "carrierRoute": compact_route(route),
                "coverageNote": route["coverageNote"],
            }

        selected_results.append({
            "id": case_id,
            "family": case["family"],
            "description": case["description"],
            "executionStatus": case["executionStatus"],
            "completeScenarios": f'{case["completeScenarioCount"]}/{case["scenarioCount"]}',
            "h5056SourceClosed": case["h5056SourceClosed"],
            "strictH5050Part2Accepted": case["strictPart2Accepted"],
            "caseMaxMetricDelta": case["maxMetricDelta"],
            "branches": branch_result,
        })

    # Gas-absorption heat pumps, H 5050 combinations 20 and 26.
    for case_id in ("20", "26"):
        for climate in ("reference", "site"):
            route = branches[(case_id, climate)]["carrierRoute"]
            positive(route, "gaseousHeating", "gaseousDhw", "environmentalHeating", "environmentalDhw")
            zero(route, "electricityHeating", "electricityDhw", "solidBiogenicHeating", "solidBiogenicDhw")
            assert_gas_absorption_identity(route)

    # Groundwater heat pump, H 5050 combination 32: RH heat pump + direct-electric DHW.
    for climate in ("reference", "site"):
        route = branches[("32", climate)]["carrierRoute"]
        positive(route, "electricityHeating", "electricityDhw", "environmentalHeating")
        zero(route, "environmentalDhw", "gaseousHeating", "gaseousDhw", "solidBiogenicHeating", "solidBiogenicDhw")
        note = route["coverageNote"]
        assert "f0=0.40" in note and "source +10 °C" in note and "12 kW" in note
        assert "Table-44 start-stop/no-buffer" in note

    # Bivalent-alternative air/water HP + logwood boiler, H 5050 combination 33.
    for climate in ("reference", "site"):
        route = branches[("33", climate)]["carrierRoute"]
        positive(route, "electricityHeating", "electricityDhw", "environmentalHeating", "environmentalDhw", "solidBiogenicDhw")
        zero(route, "gaseousHeating", "gaseousDhw")
        note = route["coverageNote"]
        assert "f0=0.30" in note and "-2 °C" in note and "25 l/kW" in note
        assert "solid-biogenic heating/DHW carriers" in note
    # In the reference branch no heating interval is below the -2 °C bivalence point; the
    # combined boiler still has source-exact readiness loss allocated to DHW. Site climate
    # activates the additional solid-biogenic space-heating generator.
    zero(branches[("33", "reference")]["carrierRoute"], "solidBiogenicHeating")
    positive(branches[("33", "site")]["carrierRoute"], "solidBiogenicHeating")

    # The reference-climate route is explicit and evidence-bound: monthly reference means are
    # retained, while physical-site Annex-C amplitudes provide the printed site frequency input.
    profile_id = "AT2025-H5056-HEATPUMP-RK-MONTHLY-WITH-SITE-ANNEX-C-FREQUENCY-v1"
    for case_id in ("32", "33"):
        ref_note = branches[(case_id, "reference")]["carrierRoute"]["coverageNote"]
        site_note = branches[(case_id, "site")]["carrierRoute"]["coverageNote"]
        assert profile_id in ref_note
        assert "H 5050 reference monthly temperatures are retained" in ref_note
        assert "B 8110-5 Annex C" in ref_note and "B 8110-5 Annex C" in site_note

    result = {
        "schemaVersion": "1.0",
        "release": RELEASE,
        "generatedUtc": datetime.now(timezone.utc).isoformat(),
        "status": "PASS",
        "claimBoundary": (
            "Source transcription, H 5056-1 equation route, climate-frequency interpretation, "
            "H 5056/H 5050 carrier allocation and monthly carrier identities for combinations "
            "20, 26, 32 and 33 only. Strict H 5050-2 numerical acceptance is not claimed."
        ),
        "census": summary,
        "selectedCombinations": selected_results,
        "strictH5050Part2Acceptance": "0/4",
        "referenceFrequencyInterpretationProfileId": profile_id,
        "productionTargetLookupHits": 0,
    }
    results_path = artifact / "h5050-phase3.29-heat-pump-bivalent-results.json"
    write_json(results_path, result)

    csv_path = artifact / "h5050-phase3.29-branch-comparison.csv"
    fieldnames = [
        "Id", "Climate", "ActualEEB", "TargetEEB", "DeltaEEB", "ActualPEB", "TargetPEB", "DeltaPEB",
        "ActualNonRen", "TargetNonRen", "DeltaNonRen", "ActualRen", "TargetRen", "DeltaRen",
        "ActualCO2", "TargetCO2", "DeltaCO2", "MaxDelta", "ElectricityHeating", "ElectricityDhw",
        "GaseousHeating", "GaseousDhw", "SolidBiogenicHeating", "SolidBiogenicDhw",
        "EnvironmentalHeating", "EnvironmentalDhw", "AuxiliaryHeating", "AuxiliaryDhw",
        "CarrierIdentityMaxDelta", "StrictAccepted",
    ]
    with csv_path.open("w", encoding="utf-8", newline="") as handle:
        writer = csv.DictWriter(handle, fieldnames=fieldnames)
        writer.writeheader()
        for case_id in SELECTED_IDS:
            for climate in ("reference", "site"):
                branch = branches[(case_id, climate)]
                route = branch["carrierRoute"]
                a, t, d = branch["actual"], branch["target"], branch["delta"]
                writer.writerow({
                    "Id": case_id, "Climate": climate,
                    "ActualEEB": a["eeb"], "TargetEEB": t["eeb"], "DeltaEEB": d["eeb"],
                    "ActualPEB": a["peb"], "TargetPEB": t["peb"], "DeltaPEB": d["peb"],
                    "ActualNonRen": a["nonRen"], "TargetNonRen": t["nonRen"], "DeltaNonRen": d["nonRen"],
                    "ActualRen": a["ren"], "TargetRen": t["ren"], "DeltaRen": d["ren"],
                    "ActualCO2": a["co2"], "TargetCO2": t["co2"], "DeltaCO2": d["co2"],
                    "MaxDelta": branch["maxDelta"],
                    "ElectricityHeating": route["electricityHeating"], "ElectricityDhw": route["electricityDhw"],
                    "GaseousHeating": route["gaseousHeating"], "GaseousDhw": route["gaseousDhw"],
                    "SolidBiogenicHeating": route["solidBiogenicHeating"], "SolidBiogenicDhw": route["solidBiogenicDhw"],
                    "EnvironmentalHeating": route["environmentalHeating"], "EnvironmentalDhw": route["environmentalDhw"],
                    "AuxiliaryHeating": route["auxiliaryHeating"], "AuxiliaryDhw": route["auxiliaryDhw"],
                    "CarrierIdentityMaxDelta": route["carrierIdentityMaxDelta"], "StrictAccepted": False,
                })

    report_path = artifact / "H5050_PHASE3_29_HEATPUMP_BIVALENT_CLOSURE.md"
    lines = [
        "# Phase 3.29 — H 5050 heat-pump and bivalent source-route closure",
        "",
        f"Release: **{RELEASE}**",
        "",
        "## Formal result",
        "",
        "- combinations source/execution closed: `20`, `26`, `32`, `33`;",
        "- six-state scenarios: `24/24` complete;",
        "- H 5056 source-closed routes: `4/4`;",
        "- monthly carrier identities: `PASS`, tolerance `1e-9 kWh`;",
        "- full H 5050 census: `44/44` executed complete and `264/264` scenarios complete;",
        "- open special-route blockers: `12` (reduced from 16);",
        "- production H 5050-2 target lookups: `0`;",
        "- strict H 5050-2 numerical acceptance for the selected cases: `0/4`.",
        "",
        "## Branch comparison",
        "",
        "| Combination | Climate | max |Δ| | Electricity H/TW | Gas H/TW | Solid-biogenic H/TW | Environmental H/TW | Identity |",
        "|---|---|---:|---:|---:|---:|---:|---:|",
    ]
    for case_id in SELECTED_IDS:
        for climate in ("reference", "site"):
            branch = branches[(case_id, climate)]
            route = branch["carrierRoute"]
            lines.append(
                f"| `{case_id}` | {climate} | {branch['maxDelta']:.6f} | "
                f"{route['electricityHeating']:.3f} / {route['electricityDhw']:.3f} | "
                f"{route['gaseousHeating']:.3f} / {route['gaseousDhw']:.3f} | "
                f"{route['solidBiogenicHeating']:.3f} / {route['solidBiogenicDhw']:.3f} | "
                f"{route['environmentalHeating']:.3f} / {route['environmentalDhw']:.3f} | "
                f"{route['carrierIdentityMaxDelta']:.3e} |"
            )
    lines += [
        "",
        "## Closed source routes",
        "",
        "### Combinations 20 and 26 — gas absorption heat pumps",
        "",
        "The registered 220 kW combined RH/WW topology uses `eAWZ = 0.65` as additional generator expenditure and `40 %` environmental heat. The final gaseous carrier is therefore `1.25 × Q*`; environmental heat remains an evidence field and is not emitted as a separate H 5050 final-energy carrier.",
        "",
        "### Combination 32 — groundwater water/water heat pump",
        "",
        "The route uses the Table 41/42 water/water branch (`f0 = 0.40`, W10/W35), Table 43 thermal capacity, Table 44 start-stop/no-buffer part-load behavior and the fixed `+10 °C` groundwater source. DHW remains the separate direct-electric storage defined by the validation equipment row.",
        "",
        "### Combination 33 — bivalent-alternative air/water heat pump",
        "",
        "The route uses `f0 = 0.30`, A7/W35, an `8 kW` modulating heat pump, `25 l/kW` load-balancing storage and a `-2 °C` bivalence point. Eq. (146)–(151) separates the heat-pump and additional-generator useful heat. The manually fed logwood boiler is carried as solid-biogenic energy; its combined RH/WW readiness losses are allocated explicitly. The reference branch has no heating interval below the bivalence point, while the site branch activates solid-biogenic space heating.",
        "",
        "### Temperature-frequency interpretation",
        "",
        f"The prior implicit zero-amplitude fallback is removed. The explicit profile `{profile_id}` retains H 5050 reference monthly temperatures while using the physical site's B 8110-5 Annex C amplitudes for the H 5056-1 temperature-frequency distribution. This is recorded as a reconciled interpretation profile, not as a universal printed-source equivalence claim.",
        "",
        "## Claim boundary",
        "",
        "This phase closes transcription, topology, equation routing, climate-frequency evidence and carrier-resolved identities for the four named combinations. It does **not** reproduce the conflicting H 5050-2 targets: strict acceptance remains `0/4`, with maximum metric deviations shown above.",
    ]
    report_path.write_text("\n".join(lines) + "\n", encoding="utf-8")

    issue_path = artifact / "H5050_PHASE3_29_SOURCE_ISSUE_REGISTER.md"
    issue_path.write_text(
        "# Phase 3.29 — source issue and interpretation register\n\n"
        "| ID | Classification | Resolution/status | Evidence boundary |\n"
        "|---|---|---|---|\n"
        "| `H56-HP-FREQ-001` | implementation residual | **Closed.** Removed silent zero monthly/daily-amplitude fallback. Electrical heat-pump routes now require typed Annex-C frequency input. | Reference H 5050 months plus physical-site Annex-C amplitudes are bound to a named reconciled profile; no universal normative equivalence is claimed. |\n"
        "| `H56-HP-EQ129-131-001` | implementation residual | **Closed.** RH and DHW obtain separate runtime, load factor, modulation degree and modulation factor states. | §9.3 analog route and Eq. (144)/(145) interval hours are preserved; no synthetic combined RH/DHW load factor remains. |\n"
        "| `H56-HP-CARRIER-001` | implementation residual | **Closed.** Electricity, gaseous, solid-biogenic and environmental-yield fields are typed per service and month. | Environmental yield is evidence, not an H 5050 final-energy flow. |\n"
        "| `H56-BIV-ALLOC-001` | implementation residual | **Closed.** Bivalent useful-heat split and additional logwood generator carrier allocation are explicit. | Combined boiler readiness losses are allocated to RH/TW while useful TW remains supplied by the heat pump. |\n"
        "| `H50-PART2-HP-001` | Part-1/Part-2 numerical residual | **Open and documented.** Combinations 20, 26, 32 and 33 remain outside strict H 5050-2 tolerance. | Production equations were not altered to fit A4 validation targets; maximum deviations are retained in the formal branch comparison. |\n",
        encoding="utf-8",
    )

    formal_files = [results_path, csv_path, report_path, issue_path, census_path]
    marker = {
        "schemaVersion": "1.0",
        "release": RELEASE,
        "status": "PASS",
        "generatedUtc": datetime.now(timezone.utc).isoformat(),
        "auditedCombinations": "4/4",
        "auditedCombinationIds": list(SELECTED_IDS),
        "sixStateScenarios": "24/24",
        "h5056SourceClosed": "4/4",
        "fullCensusExecutedComplete": "44/44",
        "fullCensusScenarios": "264/264",
        "remainingSpecialRouteBlockers": 12,
        "productionTargetLookupHits": 0,
        "carrierIdentityToleranceKilowattHours": IDENTITY_TOL,
        "carrierIdentityMaximumDeltaKilowattHours": max(
            branches[(case_id, climate)]["carrierRoute"]["carrierIdentityMaxDelta"]
            for case_id in SELECTED_IDS for climate in ("reference", "site")
        ),
        "strictH5050Part2Accepted": "0/4",
        "caseMaximumMetricDeltas": EXPECTED_CASE_MAX_DELTA,
        "referenceFrequencyInterpretationProfileId": profile_id,
        "claimBoundary": result["claimBoundary"],
        "formalArtifacts": [
            {"path": str(path.relative_to(artifact)), "sha256": hashlib.sha256(path.read_bytes()).hexdigest()}
            for path in formal_files
        ],
    }
    marker_path = artifact / "FORMAL_PHASE3_29_H5050_HEATPUMP_BIVALENT_PASS.json"
    write_json(marker_path, marker)
    print("FORMAL PHASE3.29 H5050 HEATPUMP/BIVALENT SOURCE-ROUTE PASS")
    print(f"strict H5050-2 acceptance: {marker['strictH5050Part2Accepted']}")
    print(f"max carrier identity delta: {marker['carrierIdentityMaximumDeltaKilowattHours']:.3e} kWh")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
