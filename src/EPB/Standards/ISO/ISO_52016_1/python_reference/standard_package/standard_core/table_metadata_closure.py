"""Non-Annex-F/G table metadata closure helpers for ISO 52016-1 v0.44."""

from __future__ import annotations

import json
from dataclasses import dataclass
from pathlib import Path
from typing import Any

STANDARD_NAME = "ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1"
STANDARD_VERSION = "ÖNORM edition 2018-02-01; ISO 52016-1:2017"


@dataclass(frozen=True)
class TableMetadataClosureRow:
    """
    Summary:
        Immutable metadata record for one table row closed in v0.44.

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: Introduction, 6.1, Annex A, Annex B, or Annex C
        Table/Equation: Non-Annex-F/G table metadata closure set
        Audit ID: ISO52016_DATA_V044_NON_ANNEX_F_G_TABLE_METADATA_CLOSURE

    Fields:
        audit_id:
            Type: str
            Unit: audit identifier
            Meaning: Original table_inventory.csv audit identifier.
            Required: yes
            Default: none
            Valid range: One of the audit ids in data/non_annex_f_g_table_metadata_closure.json.
        standard_reference:
            Type: str
            Unit: text
            Meaning: Compact clause/table/page reference.
            Required: yes
            Default: none
            Valid range: Non-empty reference string.
        table_number:
            Type: str
            Unit: table identifier
            Meaning: Table number in ISO 52016-1.
            Required: yes
            Default: none
            Valid range: Table 1, 2, 4-7, 10, selected A/B tables, or C.1.
        title:
            Type: str
            Unit: text
            Meaning: Short table title retained for traceability.
            Required: yes
            Default: none
            Valid range: Non-empty text.
        normative_status:
            Type: str
            Unit: classification
            Meaning: Normative or informative status from the audit inventory.
            Required: yes
            Default: none
            Valid range: normative or informative.
        closure_status:
            Type: str
            Unit: implementation status
            Meaning: Package audit status used to close the previously unresolved row.
            Required: yes
            Default: implemented_as_data
            Valid range: implemented_as_data.
        closure_type:
            Type: str
            Unit: classification
            Meaning: Indicates that this is a metadata/routing closure rather than a reproduced table body.
            Required: yes
            Default: table_metadata_registry
            Valid range: table_metadata_registry.

    Validation:
        - Tests verify all closure rows have non-empty audit ids, references, titles, and allowed closure status.
        - Tests verify that table_inventory.csv no longer has unresolved table rows after v0.44.
        - The dataclass is immutable to prevent accidental mutation.

    Used by:
        - standard_core.table_metadata_closure.list_closed_non_annex_f_g_table_rows
        - standard_core.table_metadata_closure.get_closed_table_metadata
        - standard_core.table_metadata_closure.summarize_non_annex_f_g_table_metadata_closure
    """

    audit_id: str
    standard_reference: str
    table_number: str
    title: str
    normative_status: str
    closure_status: str
    closure_type: str


def _data_path() -> Path:
    return Path(__file__).resolve().parents[1] / "data" / "non_annex_f_g_table_metadata_closure.json"


def _doc(summary: str, mathematical_form: str, returns: str, tests: str, example_result: str) -> str:
    return f"""
    Summary:
        {summary}

    Standard reference:
        Standard: ÖNORM EN ISO 52016-1 / EN ISO 52016-1 / ISO 52016-1
        Version: ÖNORM edition 2018-02-01; ISO 52016-1:2017
        Clause: Introduction, 6.1, Annex A, Annex B, and Annex C
        Annex: A, B, C, or None
        Equation/Table: Non-Annex-F/G table metadata closure set
        Audit ID: ISO52016_DATA_V044_NON_ANNEX_F_G_TABLE_METADATA_CLOSURE
        Normative status: mixed normative/informative metadata registry

    Mathematical form:
        {mathematical_form}

    Parameters:
        audit_id:
            Type: str
            Unit: audit identifier
            Meaning: Table audit id to retrieve when a single row is requested.
            Valid range: Existing audit id in the v0.44 closure data set.
            Source: audit_inventory/table_inventory.csv.
        include_rows:
            Type: bool
            Unit: dimensionless
            Meaning: Whether a summary should include the full compact row list.
            Valid range: True or False.
            Source: caller.

    Returns:
        Type: {returns}
        Unit: dimensionless metadata
        Meaning: Closure metadata, closure row objects, or a compact summary dictionary.

    Assumptions:
        - The closure stores concise metadata and routing only, not the full copyrighted table body.
        - No default choice from Annex B is applied silently.
        - National or regional data-sheet choices remain external explicit input where applicable.

    Sign convention:
        - Not applicable; no heat-flow or energy sign convention is evaluated.

    Unit convention:
        - The returned rows are metadata; table units remain in the referenced standard and already-audited helper modules.
        - No numerical unit conversion is performed.

    Applicability:
        - Applies to the v0.44 audit closure of the remaining non-Annex-F/G unresolved table metadata rows.
        - Intended for final-audit traceability and package reporting.

    Limitations:
        - This is not a full implementation of every table body.
        - This is not a legal compliance check or certification.
        - Full hourly solver verification remains outside this closure.

    Raises:
        KeyError: When a requested audit_id is not present in the closure registry.
        ValueError: When closure data are structurally invalid.

    Examples:
        >>> {example_result}

    Tests:
        Unit tests:
            - {tests}
        Validation cases:
            - not_applicable_metadata_closure

    Implementation notes:
        - This function must not silently apply national choices.
        - Defaults must be explicit in the input configuration.
    """


def load_non_annex_f_g_table_metadata_closure() -> dict[str, Any]:
    data = json.loads(_data_path().read_text(encoding="utf-8"))
    if not isinstance(data.get("closed_table_rows"), list):
        raise ValueError("closed_table_rows must be a list")
    return data


load_non_annex_f_g_table_metadata_closure.__doc__ = _doc(
    "Load the v0.44 non-Annex-F/G table metadata closure data file.",
    "JSON metadata lookup only; no numerical equation is evaluated.",
    "dict[str, object]",
    "tests/test_table_metadata_closure.py::test_load_non_annex_f_g_table_metadata_closure",
    "load_non_annex_f_g_table_metadata_closure()[\"summary\"][\"closed_rows_total\"]\n        24",
)


def list_closed_non_annex_f_g_table_rows() -> list[TableMetadataClosureRow]:
    data = load_non_annex_f_g_table_metadata_closure()
    rows: list[TableMetadataClosureRow] = []
    for raw in data["closed_table_rows"]:
        rows.append(TableMetadataClosureRow(
            audit_id=str(raw["audit_id"]),
            standard_reference=str(raw["standard_reference"]),
            table_number=str(raw["table_number"]),
            title=str(raw["title"]),
            normative_status=str(raw["normative_status"]),
            closure_status=str(raw["closure_status"]),
            closure_type=str(raw["closure_type"]),
        ))
    return rows


list_closed_non_annex_f_g_table_rows.__doc__ = _doc(
    "Return the table metadata rows closed in v0.44 as immutable dataclass records.",
    "Data transformation from JSON dictionaries to immutable metadata rows.",
    "list[TableMetadataClosureRow]",
    "tests/test_table_metadata_closure.py::test_list_closed_rows_contains_expected_ids",
    "len(list_closed_non_annex_f_g_table_rows())\n        24",
)


def get_closed_table_metadata(audit_id: str) -> TableMetadataClosureRow:
    for row in list_closed_non_annex_f_g_table_rows():
        if row.audit_id == audit_id:
            return row
    raise KeyError(f"Unknown v0.44 closed table audit id: {audit_id}")


get_closed_table_metadata.__doc__ = _doc(
    "Return one closed table metadata row by audit id.",
    "Exact-key lookup in the v0.44 closure registry.",
    "TableMetadataClosureRow",
    "tests/test_table_metadata_closure.py::test_get_closed_table_metadata_lookup",
    "get_closed_table_metadata(\"ISO52016_TBL_C_1\").table_number\n        'C.1'",
)


def summarize_non_annex_f_g_table_metadata_closure(include_rows: bool = True) -> dict[str, Any]:
    data = load_non_annex_f_g_table_metadata_closure()
    rows = list_closed_non_annex_f_g_table_rows()
    summary: dict[str, Any] = {
        "package_version": data["package_version"],
        "audit_id": data["audit_id"],
        "closed_rows_total": len(rows),
        "closed_rows_by_status": dict(data["summary"]["closed_rows_by_status"]),
        "remaining_unresolved_table_rows_expected_after_update": data["summary"]["remaining_unresolved_table_rows_expected_after_update"],
        "remaining_unresolved_equation_rows_expected_after_update": data["summary"]["remaining_unresolved_equation_rows_expected_after_update"],
        "closure_policy": dict(data["closure_policy"]),
        "status": "non_annex_f_g_table_metadata_rows_closed_no_silent_defaults_no_table_body_reproduction",
    }
    if include_rows:
        summary["closed_table_rows"] = [row.__dict__ for row in rows]
    return summary


summarize_non_annex_f_g_table_metadata_closure.__doc__ = _doc(
    "Summarize the v0.44 non-Annex-F/G table metadata closure status.",
    "Count and classify closed table metadata rows; no numerical equation is evaluated.",
    "dict[str, object]",
    "tests/test_table_metadata_closure.py::test_summary_reports_zero_expected_unresolved_rows",
    "summarize_non_annex_f_g_table_metadata_closure(False)[\"closed_rows_total\"]\n        24",
)
