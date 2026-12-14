from pathlib import Path
import json

import pytest

from standard_core.input_metadata import (
    get_input_data_metadata,
    get_ventilation_mode,
    get_ventilation_type,
    list_input_data_metadata,
    list_method_selection_template,
    list_ventilation_modes,
    list_ventilation_types,
    load_input_table_records,
    validate_input_value_against_metadata,
)
from standard_core.tables import implemented_table_ids

ROOT = Path(__file__).resolve().parents[1]


def test_input_metadata_loader_and_row_count():
    rows = load_input_table_records("input_data_metadata_7_to_17.csv", ROOT)
    assert len(rows) >= 20
    assert {"Table 7", "Table 8", "Table 9", "Table 16", "Table 17"}.issubset({row["table_number"] for row in rows})
    with pytest.raises(ValueError):
        load_input_table_records("input_data_metadata_7_to_17.txt", ROOT)


def test_input_metadata_table7_lookup():
    rows = list_input_data_metadata("Table 7", ROOT)
    assert len(rows) == 3
    ids = {row["variable_id"] for row in rows}
    assert ids == {"u_value_state_w_m2k", "g_value_state_dimensionless", "tau_v_state_dimensionless"}
    assert get_input_data_metadata("u_value_state_w_m2k", ROOT)["unit"] == "W/(m2.K)"
    assert get_input_data_metadata("g_value_state_dimensionless", ROOT)["validity_max"] == "1"
    with pytest.raises(KeyError):
        get_input_data_metadata("not_a_variable", ROOT)
    with pytest.raises(KeyError):
        list_input_data_metadata("Table 99", ROOT)


def test_input_metadata_range_validation():
    passed = validate_input_value_against_metadata("g_value_state_dimensionless", 0.45, ROOT)
    assert passed["passed"] is True
    failed = validate_input_value_against_metadata("g_value_state_dimensionless", 1.2, ROOT)
    assert failed["passed"] is False
    no_range = validate_input_value_against_metadata("exceptional_extra_component_data", 1.0, ROOT)
    assert no_range["range_checkable"] is False
    with pytest.raises(TypeError):
        validate_input_value_against_metadata("wind_velocity_m_s", "fast", ROOT)


def test_ventilation_modes_and_types():
    modes = list_ventilation_modes(ROOT)
    assert len(modes) == 5
    assert {row["identifier"] for row in modes} == {"AVF_BUF", "AVF_IE", "AVF_EI", "AVF_II", "AVF_EE"}
    assert get_ventilation_mode("AVF_EI", ROOT)["air_flow_direction"] == "external_to_internal"
    types = list_ventilation_types(ROOT)
    assert len(types) == 3
    assert {row["identifier"] for row in types} == {"AVF_NAT", "AVF_HYB", "AVF_MECH"}
    assert get_ventilation_type("AVF_MECH", ROOT)["name"] == "Mechanical ventilation"
    with pytest.raises(KeyError):
        get_ventilation_mode("AVF_UNKNOWN", ROOT)
    with pytest.raises(KeyError):
        get_ventilation_type("AVF_UNKNOWN", ROOT)


def test_method_selection_template_rows():
    rows = list_method_selection_template(ROOT)
    assert len(rows) == 8
    assert {"DAY-MODE", "HC-MODE", "TINT-MODE", "RAD-MODE", "OCC-MODE", "GLARE-MODE", "DAYL-MODE", "HFLW-MODE"} == {row["mode"] for row in rows}


def test_v0_10_schema_files_exist_and_are_json():
    schema_names = [
        "simplified_adaptive_element.schema.json",
        "detailed_adaptive_element.schema.json",
        "ventilated_cavity.schema.json",
        "state_registry.schema.json",
        "control_inputs.schema.json",
        "climate_inputs.schema.json",
    ]
    for name in schema_names:
        path = ROOT / "schemas" / name
        data = json.loads(path.read_text(encoding="utf-8"))
        assert data["title"].startswith("ISO 52016-3")
        assert data["type"] == "object"


def test_implemented_table_ids_include_tables_7_to_17():
    implemented = implemented_table_ids(ROOT)
    assert {f"ISO52016-3-TBL-{i:03d}" for i in range(7, 18)}.issubset(implemented)
