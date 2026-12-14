from pathlib import Path
import csv

import pytest

from standard_core.tables import implemented_table_ids
from standard_core.control_tables import (
    get_control_condition_event,
    get_control_sensor,
    get_control_type,
    get_reference_control_parameter,
    list_control_condition_events,
    list_control_sensors,
    list_control_types,
    list_reference_control_parameters,
    load_control_table_records,
)

ROOT = Path(__file__).resolve().parents[1]


def test_table_inventory_has_required_columns():
    path = ROOT / "audit_inventory" / "table_inventory.csv"
    with path.open(newline="", encoding="utf-8") as handle:
        reader = csv.DictReader(handle)
        columns = set(reader.fieldnames or [])
    required = {
        "audit_id", "standard", "clause", "annex", "page", "table_number",
        "table_title", "topic", "normative_status", "planned_module",
        "implementation_status", "test_status", "comments"
    }
    assert required.issubset(columns)


def test_table_inventory_statuses_are_allowed():
    allowed = {
        "implemented", "implemented_as_data", "implemented_as_validation_reference",
        "no_code_informative", "no_code_explanatory", "external_reference_required",
        "not_yet_implemented"
    }
    path = ROOT / "audit_inventory" / "table_inventory.csv"
    with path.open(newline="", encoding="utf-8") as handle:
        for row in csv.DictReader(handle):
            assert row["implementation_status"] in allowed


def test_implemented_table_ids_returns_set():
    implemented = implemented_table_ids(ROOT)
    assert isinstance(implemented, set)
    assert {
        "ISO52016-3-TBL-021",
        "ISO52016-3-TBL-022",
        "ISO52016-3-TBL-023",
        "ISO52016-3-TBL-033",
    }.issubset(implemented)


def test_control_table_loader_rejects_invalid_filename():
    with pytest.raises(ValueError):
        load_control_table_records("control_types.txt", ROOT)


def test_control_type_table_lookup():
    rows = list_control_types(ROOT)
    identifiers = {row["identifier"] for row in rows}
    assert len(rows) == 5
    assert identifiers == {"CNTRL_PAS", "CNTRL_MAN", "CNTRL_MOT", "CNTRL_AUTO", "CNTRL_INTEGR"}
    automated = get_control_type("CNTRL_AUTO", ROOT)
    assert automated["level"] == "3"
    assert "Automated" in automated["name"]
    with pytest.raises(KeyError):
        get_control_type("CNTRL_UNKNOWN", ROOT)


def test_control_conditions_events_table_lookup():
    rows = list_control_condition_events(ROOT)
    mode_ids = {row["mode_identifier"] for row in rows}
    assert len(rows) == 10
    assert {"DAY-MODE", "HC-MODE", "TINT-MODE", "RAD-MODE", "OCC-MODE", "GLARE-MODE", "DAYL-MODE", "HFLOW-MODE"}.issubset(mode_ids)
    day_mode = get_control_condition_event("DAY-MODE", ROOT)
    assert day_mode["value_1"] == "DA"
    assert day_mode["value_2"] == "NI"
    peak_mode = get_control_condition_event("PEAK-MODE", ROOT)
    assert peak_mode["is_imposed_condition"] == "true"
    with pytest.raises(KeyError):
        get_control_condition_event("BAD-MODE", ROOT)


def test_control_sensors_table_lookup():
    rows = list_control_sensors(ROOT)
    symbols = {row["symbol"] for row in rows}
    assert len(rows) == 17
    assert {"Isol;w", "EV;e;w", "θe;a", "θint;op", "ΦH;ld", "Oc"}.issubset(symbols)
    operative = get_control_sensor("θint;op", ROOT)
    assert operative["unit"] == "°C"
    assert operative["category"] == "internal"
    illuminance = get_control_sensor("EV;e;w", ROOT)
    assert illuminance["unit"] == "lx"
    assert illuminance["implemented_value_source"] == "calculated_from_irradiance"
    with pytest.raises(KeyError):
        get_control_sensor("not_a_symbol", ROOT)


def test_reference_control_parameter_values():
    rows = list_reference_control_parameters(ROOT)
    parameter_ids = {row["parameter_id"] for row in rows}
    assert len(rows) == 14
    assert "theta_int_op_24_lim_he_c" in parameter_ids
    assert "p_dglare_lim_gy_automated" in parameter_ids
    assert "a_dayl_1_m" in parameter_ids
    assert get_reference_control_parameter("theta_int_op_24_lim_he_c", ROOT)["value"] == "20"
    assert get_reference_control_parameter("theta_int_op_lim_th_c", ROOT)["unit"] == "°C"
    assert get_reference_control_parameter("p_dglare_lim_gy_automated", ROOT)["value"] == "0.45"
    assert get_reference_control_parameter("ev_int_desk_lim_ll_automated_lx", ROOT)["value"] == "300"
    assert get_reference_control_parameter("a_dayl_1_m", ROOT)["value_status"] == "to_be_determined"
    assert get_reference_control_parameter("occupancy_pattern", ROOT)["value_status"] == "external_reference_required"
    with pytest.raises(KeyError):
        get_reference_control_parameter("missing_parameter", ROOT)
