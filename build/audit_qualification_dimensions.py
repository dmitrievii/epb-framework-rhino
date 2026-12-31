#!/usr/bin/env python3
"""Create an independent qualification-dimension report from one validation run.

This is an audit/reporting tool only.  It never reads historical receipt values as
calculation inputs and never upgrades a diagnostic or parity result to source
closure.
"""
from __future__ import annotations

import argparse
import csv
import json
from pathlib import Path


def load(path: Path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("run", type=Path, help="validation run directory")
    parser.add_argument("--output", type=Path, required=True)
    parser.add_argument("--oracle", type=Path, help="independent normative-oracle report")
    args = parser.parse_args()
    national = load(args.run / "monthly-comparison" / "44-case-national.json")
    summary = national["summary"]
    requested = int(summary["requested"])
    models = int(summary["models"])
    held = int(summary["held_states"])
    published = int(summary["published"])
    parity = int(summary["monthly_service_parity"])
    source_closed = int(summary["source_closed"])
    scalar = {"status": "NOT_RUN"}
    integrated = {"status": "NOT_RUN"}
    if args.oracle:
        from qualify_table44 import joint_energy, verify
        data = load(args.oracle)
        rows = verify(data)
        integrated = {"status": "PASS", "scope": "Synthetic two-temperature nonmodulating compressor interval",
                      "receipt": str(args.oracle), "cases": joint_energy(data)}
        scalar = {"status": "PASS", "table": "H 5056-1:2025-10 Table 44",
                  "comparisons": rows, "receipt": str(args.oracle)}

    # Historical receipt equivalence is deliberately independent.  The current
    # run does not publish the archived comparison table, so it remains unknown
    # rather than being inferred from monthly parity.
    receipt_table = args.run / "monthly-comparison" / "44-case-component-chain.csv"
    receipt = {"status": "NOT_REPORTED", "qualifiedStates": None}
    if receipt_table.exists():
        with receipt_table.open(newline="", encoding="utf-8-sig") as stream:
            rows = list(csv.DictReader(stream))
        receipt = {
            "status": "PASS" if rows and all(r.get("status") == "PASS" for r in rows) else "FAIL",
            "qualifiedModels": sum(r.get("status") == "PASS" for r in rows),
            "qualifiedStates": sum(int(r.get("states", 0)) for r in rows if r.get("status") == "PASS"),
        }

    report = {
        "schema": "epb.qualification-dimensions.v1",
        "run": str(args.run),
        "scope": {"models": models, "states": requested, "statesPerModel": requested // models},
        "dimensions": {
            "directPhysicalExecution": {"status": "PASS_WITH_HOLDS", "publishedStates": published, "heldStates": held},
            "historicalReceiptEquivalence": receipt,
            "historicalNumericalEquivalence": {"monthly": parity, "published": published},
            "scalarEquationVerification": scalar,
            "integratedOperatorVerification": integrated,
            "independentNormativeOracleEquivalence": {"status": "NOT_ESTABLISHED", "qualifiedStates": []},
            "physicalConservation": {"status": "NOT_ASSESSED_BY_THIS_REPORT"},
            "operatingFeasibility": {"status": "NOT_ASSESSED_BY_THIS_REPORT"},
            "normativeSourceClosure": {"status": "NOT_ESTABLISHED", "sourceClosedStates": source_closed},
            "nativeRuntimeQualification": {"status": "NOT_RUN"},
        },
        "admissionRule": "Only source-closed production results may claim normative qualification; receipt parity and diagnostic execution do not grant admission.",
        "diagnosticPolicy": "Physically executable but source-unresolved operators remain explicitly non-statutory diagnostic paths.",
    }
    adjudications = []
    for case in national["cases"]:
        for state in case["States"]:
            if not state["Published"] or state.get("MonthlyServiceParity") is not False:
                continue
            name = case["configuration"].split("--")[0]
            boundaries = {
                "11": "Reference nominal capacity and joint daily/hourly class allocation",
                "12": "Reference nominal capacity and joint daily/hourly class allocation",
                "42": "Exchanger recovery, comparative air-heating materialization and RLT/static cooling split",
                "43": "Identity of the thermal supplier for the absorption machine and cooling auxiliary operating hours",
            }
            adjudications.append({"configuration": case["configuration"], "scenario": state["Scenario"],
                "classification": "INSUFFICIENT_SOURCE_INPUT" if name == "43" else "NORMATIVE_INTERPRETATION_OPEN",
                "openBoundary": boundaries.get(name, "Divergent boundary requires investigation"),
                "maxMonthlyServiceDeltaKwh": state["MaxMonthlyServiceDeltaKwh"],
                "monthlyEvidence": state["MonthlyServiceDeltas"], "annualDelta": state["Delta"]})
    report["historicalAdjudications"] = adjudications
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text(json.dumps(report, indent=2) + "\n", encoding="utf-8", newline="\n")
    print(json.dumps(report, indent=2))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
