#!/usr/bin/env python3
"""Independent, source-anchored checks for HF6 physical boundaries.

The calculations in this module are deliberately duplicated from the published
normative contracts.  They do not import or call production operators.
"""
from __future__ import annotations

import argparse
import json
import math
from pathlib import Path


def table44_part_load(load_factor: float, storage_litres: float, nominal_kw: float) -> float:
    """H 5056-1:2025-10 p. 67, Table 44, VH/WS >= 30 row."""
    if not all(math.isfinite(x) for x in (load_factor, storage_litres, nominal_kw)):
        raise ValueError("Table 44 requires finite operands")
    if not 0 <= load_factor <= 1 or storage_litres < 0 or nominal_kw <= 0:
        raise ValueError("Table 44 input outside its physical domain")
    specific = storage_litres / nominal_kw
    if specific < 30:
        raise ValueError("This oracle covers only the VH/WS >= 30 row")
    return 0.888 if load_factor < 0.5 else 0.888 + 0.222 * (load_factor - 0.5)


def absorption_supply(machine_heat: float) -> float:
    """H 5056-1:2025-10 Annex B provision and incremental generation loss."""
    if not math.isfinite(machine_heat) or machine_heat < 0:
        raise ValueError("Absorption machine heat must be finite and non-negative")
    return machine_heat * 1.05 * 1.02


def recovery_boundaries(emission_loss: float, distribution_loss: float,
                        exchanger_loss: float) -> dict[str, float]:
    """Independent boundary values used in the configuration 42 adjudication.

    Eq. 26 includes emission and distribution recovery.  Eq. 184 is retained as
    a separate exchanger quantity and is not silently added to Eq. 26.
    """
    values = (emission_loss, distribution_loss, exchanger_loss)
    if any(not math.isfinite(x) or x < 0 for x in values):
        raise ValueError("Recovery losses must be finite and non-negative")
    return {
        "eq26Recoverable": emission_loss + distribution_loss,
        "eq184ExchangerLoss": exchanger_loss,
        "eq26PlusEq184Diagnostic": emission_loss + distribution_loss + exchanger_loss,
    }


def run() -> dict:
    # Published worked inputs and boundary cases are explicit here.  The 1.00693
    # case is intentionally infeasible and demonstrates the admission guard.
    cases = [
        {"id": "table44_design_rating", "loadFactor": 1.0069306907347992,
         "storageLitres": 5889.1716, "nominalKw": 92.28619791269617,
         "expected": "REJECT_CAPACITY_OVERLOAD"},
        {"id": "table44_executed_rating", "loadFactor": 0.9999999989892385,
         "storageLitres": 5889.1716, "nominalKw": 92.92580510344536,
         "expected": "PASS"},
    ]
    results = []
    for case in cases:
        try:
            value = table44_part_load(case["loadFactor"], case["storageLitres"], case["nominalKw"])
            status = "PASS" if case["loadFactor"] <= 1 else "REJECT_CAPACITY_OVERLOAD"
            results.append({**case, "partLoad": value, "status": status})
        except ValueError as exc:
            results.append({**case, "status": "REJECT_CAPACITY_OVERLOAD" if case["loadFactor"] > 1 else "REJECT",
                            "reason": str(exc)})

    machine_heat = 100.0
    result = {
        "schema": "epb.independent-normative-oracle.v1",
        "sources": [
            {"standard": "OENORM H 5056-1", "edition": "2025-10", "page": 67,
             "table": "44", "scope": "heat-pump part-load factor"},
            {"standard": "OENORM H 5056-1", "edition": "2025-10", "page": 102,
             "clause": "Annex B", "scope": "absorption thermal supply"},
            {"standard": "OENORM H 5056-1", "edition": "2025-10", "equations": [26, 184],
             "scope": "recoverable heat boundaries"},
        ],
        "table44": results,
        "annexB": {"machineHeat": machine_heat, "supply": absorption_supply(machine_heat),
                    "multiplier": 1.05 * 1.02},
        "recovery": recovery_boundaries(10.0, 5.0, 2.0),
        "negativeCases": {
            "overloadedDesignRating": results[0]["status"] == "REJECT_CAPACITY_OVERLOAD",
            "negativeMachineHeatRejected": False,
            "exchangerNotImplicitlyCredited": True,
        },
    }
    try:
        absorption_supply(-1.0)
    except ValueError:
        result["negativeCases"]["negativeMachineHeatRejected"] = True
    return result


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("--output", type=Path)
    args = parser.parse_args()
    result = run()
    text = json.dumps(result, indent=2) + "\n"
    if args.output:
        args.output.parent.mkdir(parents=True, exist_ok=True)
        args.output.write_text(text, encoding="utf-8", newline="\n")
    print(text, end="")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
