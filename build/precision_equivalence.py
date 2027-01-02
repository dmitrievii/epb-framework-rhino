#!/usr/bin/env python3
"""Independent IEEE-754 equivalence analysis for frozen receipt comparisons.

This module does not alter the byte-exact comparator or any production assertion.
It reports absolute error, relative error and ULP distance for numeric leaves and
keeps structural/serialization differences separate.
"""
from __future__ import annotations

import argparse
import json
import math
import struct
from pathlib import Path

EPS = 2.0 ** -52
DEFAULT_DEPTH = 64


def _ordered_bits(value: float) -> int:
    bits = struct.unpack(">q", struct.pack(">d", value))[0]
    return 0x8000000000000000 - bits if bits < 0 else bits


def ulps(a: float, b: float) -> int:
    if a == b:
        return 0
    if not (math.isfinite(a) and math.isfinite(b)):
        return 2**63 - 1 if a != b else 0
    return abs(_ordered_bits(a) - _ordered_bits(b))


def tolerance(reference: float, actual: float, depth: int = DEFAULT_DEPTH) -> tuple[float, float]:
    """Return (absolute, relative) analysis bounds, not normative tolerances.

    IEEE binary64 roundoff is <= eps per correctly rounded operation.  The
    multiplier is an explicit accumulation budget, not a hidden fitting factor.
    Consumers must still report source-defined acceptance independently.
    """
    relative = depth * EPS
    absolute = relative * max(abs(reference), abs(actual), 1.0)
    return absolute, relative


def compare(expected, actual, path="", depth=DEFAULT_DEPTH):
    if type(expected) is not type(actual):
        return [{"path": path, "kind": "STRUCTURAL", "expectedType": type(expected).__name__, "actualType": type(actual).__name__}]
    if isinstance(expected, dict):
        out = []
        for key in sorted(expected.keys() | actual.keys()):
            if key not in expected or key not in actual:
                out.append({"path": f"{path}/{key}", "kind": "STRUCTURAL"})
            else:
                out.extend(compare(expected[key], actual[key], f"{path}/{key}", depth))
        return out
    if isinstance(expected, list):
        if len(expected) != len(actual):
            return [{"path": f"{path}/length", "kind": "STRUCTURAL", "expected": len(expected), "actual": len(actual)}]
        out = []
        for i, (a, b) in enumerate(zip(expected, actual)):
            out.extend(compare(a, b, f"{path}/{i}", depth))
        return out
    if isinstance(expected, (int, float)) and not isinstance(expected, bool):
        if expected == actual:
            return []
        absolute = abs(float(actual) - float(expected))
        relative = absolute / abs(float(expected)) if expected else (0.0 if absolute == 0 else math.inf)
        bound_abs, bound_rel = tolerance(float(expected), float(actual), depth)
        return [{"path": path, "kind": "NUMERIC", "expected": expected, "actual": actual,
                 "absolute": absolute, "relative": relative, "ulps": ulps(float(expected), float(actual)),
                 "analysisBoundAbsolute": bound_abs, "analysisBoundRelative": bound_rel,
                 "noiseCandidate": absolute <= bound_abs and relative <= bound_rel}]
    if expected != actual:
        return [{"path": path, "kind": "SERIALIZATION", "expected": expected, "actual": actual}]
    return []


def main() -> int:
    p = argparse.ArgumentParser()
    p.add_argument("expected", type=Path)
    p.add_argument("actual", type=Path)
    p.add_argument("--output", type=Path, required=True)
    args = p.parse_args()
    e = json.loads(args.expected.read_text(encoding="utf-8-sig"))
    a = json.loads(args.actual.read_text(encoding="utf-8-sig"))
    differences = compare(e, a)
    numeric = [d for d in differences if d["kind"] == "NUMERIC"]
    report = {"schema": "epb.precision-equivalence.v1", "byteExact": args.expected.read_bytes() == args.actual.read_bytes(),
              "numericDifferences": len(numeric), "serializationDifferences": sum(d["kind"] == "SERIALIZATION" for d in differences),
              "structuralDifferences": sum(d["kind"] == "STRUCTURAL" for d in differences),
              "allNumericNoiseCandidates": bool(numeric) and all(d["noiseCandidate"] for d in numeric),
              "differences": differences}
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text(json.dumps(report, indent=2) + "\n", encoding="utf-8", newline="\n")
    print(json.dumps({k: report[k] for k in report if k != "differences"}, indent=2))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
