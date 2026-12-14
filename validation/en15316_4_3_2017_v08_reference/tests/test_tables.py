from __future__ import annotations
import csv
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1]
ALLOWED={"implemented","implemented_as_data","implemented_as_validation_reference","no_code_informative","no_code_explanatory","external_reference_required","not_yet_implemented"}
REQUIRED={"audit_id","standard","clause","annex","page","table_number","table_title","topic","normative_status","planned_module","implementation_status","test_status","comments"}

def _rows():
    with (ROOT/"audit_inventory/table_inventory.csv").open(encoding="utf-8",newline="") as f: return list(csv.DictReader(f))

def test_table_inventory_has_required_columns():
    rows=_rows(); assert rows; assert REQUIRED <= set(rows[0])

def test_table_audit_ids_are_unique():
    ids=[r["audit_id"] for r in _rows()]; assert len(ids)==len(set(ids))

def test_table_statuses_are_allowed():
    assert all(r["implementation_status"] in ALLOWED for r in _rows())

def test_main_tables_1_to_29_are_registered():
    nums={r["table_number"] for r in _rows()}; assert {str(i) for i in range(1,30)} <= nums

def test_annex_table_identifier_surfaces_are_registered():
    nums={r["table_number"] for r in _rows()}
    assert {f"A.{i}" for i in range(1,29)} <= nums
    assert {f"B.{i}" for i in range(1,29)} <= nums
    assert {f"C.{i}" for i in range(1,5)} <= nums
    assert {"E.1","E.2"} <= nums
    assert {f"F.{i}" for i in range(1,10)} <= nums
    assert {"ZA.1","ZB.1","ZC.1"} <= nums

def test_normative_annex_a_external_choice_tables_are_not_silently_filled_from_annex_b():
    rows={r["table_number"]:r for r in _rows()}
    external={"A.2","A.3","A.6","A.10","A.11","A.12","A.13","A.14","A.15","A.16","A.17","A.18","A.19","A.20","A.21","A.22","A.23","A.25","A.27"}
    assert all(rows[n]["implementation_status"]=="external_reference_required" for n in external)

def test_previously_open_source_title_gaps_are_closed():
    expected={
        "A.24":"Heat use for a typical day and the monthly heat use for solar water heating for each load profile in kWh",
        "A.25":"Default values for temperature settings",
        "F.5":"Adjustment factors",
        "F.6":"Load profile selection",
    }
    rows={r["table_number"]:r for r in _rows()}
    assert all(rows[number]["table_title"] == title for number, title in expected.items())
    assert all("reinspection" not in rows[number]["table_title"].lower() for number in expected)
