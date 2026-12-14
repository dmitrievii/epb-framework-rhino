from __future__ import annotations

import csv
from pathlib import Path

import pytest

from standard_core.table_metadata_closure import (
    TableMetadataClosureRow,
    get_closed_table_metadata,
    list_closed_non_annex_f_g_table_rows,
    load_non_annex_f_g_table_metadata_closure,
    summarize_non_annex_f_g_table_metadata_closure,
)


def _table_inventory_rows():
    path = Path(__file__).resolve().parents[1] / "audit_inventory" / "table_inventory.csv"
    with path.open("r", encoding="utf-8", newline="") as handle:
        return list(csv.DictReader(handle))


def test_load_non_annex_f_g_table_metadata_closure():
    data = load_non_annex_f_g_table_metadata_closure()
    assert data["package_version"] == "v0.44_non_annex_f_g_table_metadata_closure"
    assert data["summary"]["closed_rows_total"] == 24
    assert data["copyright_note"].startswith("Concise metadata")


def test_list_closed_rows_contains_expected_ids():
    rows = list_closed_non_annex_f_g_table_rows()
    assert len(rows) == 24
    assert all(isinstance(row, TableMetadataClosureRow) for row in rows)
    ids = {row.audit_id for row in rows}
    assert "ISO52016_TBL_1" in ids
    assert "ISO52016_TBL_A_1" in ids
    assert "ISO52016_TBL_B_1" in ids
    assert "ISO52016_TBL_C_1" in ids
    assert all(row.closure_status == "implemented_as_data" for row in rows)
    assert all(row.closure_type == "table_metadata_registry" for row in rows)


def test_get_closed_table_metadata_lookup():
    row = get_closed_table_metadata("ISO52016_TBL_C_1")
    assert row.table_number == "C.1"
    assert row.normative_status == "normative"
    assert "Regional references" in row.title
    with pytest.raises(KeyError):
        get_closed_table_metadata("ISO52016_TBL_UNKNOWN")


def test_summary_reports_zero_expected_unresolved_rows():
    summary = summarize_non_annex_f_g_table_metadata_closure(include_rows=False)
    assert summary["closed_rows_total"] == 24
    assert summary["remaining_unresolved_table_rows_expected_after_update"] == 0
    assert summary["remaining_unresolved_equation_rows_expected_after_update"] == 0
    assert "closed_table_rows" not in summary


def test_table_inventory_no_unresolved_tables_after_v044():
    rows = _table_inventory_rows()
    unresolved = [row["audit_id"] for row in rows if row["implementation_status"] == "not_yet_implemented"]
    assert unresolved == []


def test_closed_inventory_rows_are_tested_and_mapped():
    rows = _table_inventory_rows()
    by_id = {row["audit_id"]: row for row in rows}
    for row in list_closed_non_annex_f_g_table_rows():
        inventory_row = by_id[row.audit_id]
        assert inventory_row["implementation_status"] == "implemented_as_data"
        assert inventory_row["test_status"] == "tested"
        assert "v0.44" in inventory_row["comments"]
