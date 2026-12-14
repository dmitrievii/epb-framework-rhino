"""Audit reporting utilities."""
from __future__ import annotations
import json
from pathlib import Path
from .equations import IMPLEMENTED_EQUATION_IDS

PACKAGE_ROOT = Path(__file__).resolve().parents[1]
DATA_DIR = PACKAGE_ROOT / "data"


def load_equation_registry():
    return json.loads((DATA_DIR / "equation_registry.json").read_text(encoding="utf-8"))


def load_table_registry():
    return json.loads((DATA_DIR / "table_registry.json").read_text(encoding="utf-8"))


def implementation_coverage():
    eqs = load_equation_registry()
    total = len(eqs)
    implemented = []
    not_implemented = []
    for eq in eqs:
        audit_id = str(eq.get("Audit ID") or "")
        if audit_id in IMPLEMENTED_EQUATION_IDS:
            implemented.append(eq)
        else:
            not_implemented.append(eq)
    return {
        "total_equation_rows": total,
        "implemented_equation_rows": len(implemented),
        "not_implemented_equation_rows": len(not_implemented),
        "implemented_ids": sorted(IMPLEMENTED_EQUATION_IDS),
    }
