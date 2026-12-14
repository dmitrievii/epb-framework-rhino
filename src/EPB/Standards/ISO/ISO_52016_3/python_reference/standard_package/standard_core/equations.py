"""Equation inventory helpers for ISO 52016-3."""

from __future__ import annotations

from pathlib import Path
import csv


def implemented_equation_ids(project_root: str | Path | None = None) -> set[str]:
    """
    Summary:
        Return audit identifiers for equations currently classified as implemented.

    Standard reference:
        Standard: ISO 52016-3
        Version: 2023 (ÖNORM EN ISO 52016-3:2024-05-15 identical adoption)
        Clause: package audit infrastructure
        Annex: none
        Equation/Table: equation_inventory.csv
        Audit ID: ISO52016-3-AUDIT-EQUATION-HELPER
        Normative status: note

    Mathematical form:
        Filter equation inventory rows where implementation_status equals implemented.

    Parameters:
        project_root:
            Type: str | pathlib.Path | None
            Unit: path
            Meaning: Root folder containing the audit_inventory directory.
            Valid range: Existing project root or None for auto-detection.
            Source: caller/default

    Returns:
        Type: set[str]
        Unit: dimensionless
        Meaning: Set of audit identifiers for implemented equations or procedures.

    Assumptions:
        - The audit inventory uses the required CSV columns.
        - Only exact status value implemented is treated as executable implementation.

    Sign convention:
        - Not applicable; this helper does not calculate signed physical quantities.

    Unit convention:
        - File paths are interpreted by pathlib; no physical unit conversion is performed.

    Applicability:
        - Valid for package audit reporting and test discovery.

    Limitations:
        - Does not verify that functions actually exist; final_audit performs that check.

    Raises:
        FileNotFoundError: If equation_inventory.csv is missing.

    Examples:
        >>> isinstance(implemented_equation_ids(), set)
        True

    Tests:
        Unit tests:
            - tests/test_equations.py::test_implemented_equation_ids_returns_set
        Validation cases:
            - none_in_v0_1

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """
    root = Path(project_root) if project_root is not None else Path(__file__).resolve().parents[1]
    path = root / "audit_inventory" / "equation_inventory.csv"
    with path.open(newline="", encoding="utf-8") as handle:
        rows = csv.DictReader(handle)
        return {row["audit_id"] for row in rows if row.get("implementation_status") == "implemented"}
