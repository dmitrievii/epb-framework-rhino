from __future__ import annotations

import csv
from pathlib import Path

ALLOWED = {
    "implemented",
    "implemented_as_data",
    "implemented_as_validation_reference",
    "no_code_informative",
    "no_code_explanatory",
    "external_reference_required",
    "not_yet_implemented",
}


def _rows(name: str):
    path = Path(__file__).resolve().parents[1] / "audit_inventory" / name
    with path.open("r", encoding="utf-8", newline="") as handle:
        return list(csv.DictReader(handle))


def test_equation_inventory_exists_and_has_rows():
    rows = _rows("equation_inventory.csv")
    assert len(rows) >= 150
    assert {"audit_id", "equation_number", "implementation_status", "planned_module", "planned_function"}.issubset(rows[0])


def test_equation_inventory_statuses_are_allowed():
    rows = _rows("equation_inventory.csv")
    assert all(row["implementation_status"] in ALLOWED for row in rows)


def test_air_density_formula_is_tracked_and_implemented():
    rows = _rows("equation_inventory.csv")
    matches = [row for row in rows if row["audit_id"] == "ISO52016_EQ_T20_AIR_DENSITY_ALTITUDE"]
    assert matches
    row = matches[0]
    assert row["implementation_status"] == "implemented"
    assert row["test_status"] == "tested"
    assert row["planned_function"] == "air_density_at_altitude_kg_m3"


def test_clause645_equations_are_tracked_and_implemented():
    rows = _rows("equation_inventory.csv")
    by_id = {row["audit_id"]: row for row in rows}
    expected_functions = {
        "ISO52016_EQ_1": "monthly_temperature_unconditioned_zone_c",
        "ISO52016_EQ_2": "adjustment_factor_unconditioned_zone",
        "ISO52016_EQ_3": "total_heat_transfer_unconditioned_zone_w_k",
        "ISO52016_EQ_4": "distribution_factors_adjacent_conditioned_zones",
        "ISO52016_EQ_5": "distribution_factors_adjacent_conditioned_zones",
        "ISO52016_EQ_6": "heat_transfer_to_external_with_default_ventilation_w_k",
    }
    for audit_id, function_name in expected_functions.items():
        assert by_id[audit_id]["implementation_status"] == "implemented"
        assert by_id[audit_id]["test_status"] == "tested"
        assert by_id[audit_id]["planned_function"] == function_name
