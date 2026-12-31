"""Verify the complete H 5056-1:2025-10 p.67 Table 44 test grid."""
import json
import math
import sys
from itertools import product
from pathlib import Path


def expected(large, litres, kw, duty):
    if not all(map(math.isfinite, (litres, kw, duty))) or kw <= 0 or litres < 0 or not 0 <= duty <= 1:
        raise ValueError("Invalid Table 44 operand")
    # Interpolate between the printed zero-storage and 30 l/kW rows.
    # Both branches share their endpoint at half load.
    above_half = max(0, duty - 0.5)
    if large:
        return 0.974 + 0.05 * above_half
    empty = 0.588 + 0.822 * above_half
    full = 0.888 + 0.222 * above_half
    return empty + min(1, litres / kw / 30) * (full - empty)


def verify(receipt):
    grid = set(product((False, True), (0, 1, 100, 250, 299.9, 300, 500),
                       (0, 0.1, 0.499999, 0.5, 0.500001, 0.75, 1)))
    if receipt["failures"] or receipt["checks"] <= 0:
        raise ValueError("Production controls failed")
    comparisons = []
    for row in receipt["receipts"]:
        if row["kind"] != "partload":
            continue
        key = row["large"], row["volume"], row["fc"]
        if type(key[0]) is not bool or key not in grid or row["nominal"] != 10:
            raise ValueError("Unexpected or duplicate Table 44 design")
        grid.remove(key)
        value = expected(key[0], key[1], 10, key[2])
        delta = row["actual"] - value
        if not math.isfinite(delta) or abs(delta) > 1e-14:
            raise ValueError(f"Table 44 mismatch {key} {delta}")
        comparisons.append(dict(row, expected=value, delta=delta))
    if grid:
        raise ValueError("Incomplete Table 44 comparison")
    return comparisons


if __name__ == "__main__":
    print(json.dumps(verify(json.loads(Path(sys.argv[1]).read_bytes())), allow_nan=False))
