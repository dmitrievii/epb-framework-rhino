from __future__ import annotations

import pytest

from standard_core.materials_boundary_conditions import (
    get_material_boundary_input_field,
    get_material_boundary_input_fields,
    list_material_boundary_input_tables,
    summarize_material_boundary_condition_input_tables,
)


def test_material_boundary_tables_exist():
    tables = list_material_boundary_input_tables()
    assert set(tables) == {"13", "14", "15", "16", "17", "18", "19"}
    assert all(tables[number] for number in tables)


def test_material_boundary_table_lookup():
    table_13 = get_material_boundary_input_fields(13)
    assert table_13[0].audit_id == "ISO52016_TBL_13"
    assert any(field.key == "internal_heat_capacity_class" for field in table_13)


def test_material_boundary_field_lookup():
    field = get_material_boundary_input_field("17", "monthly_duration")
    assert field.symbol == "Delta_t_m"
    assert field.unit == "h"
    assert field.varies_over_time is True
    assert field.calculation_methods == ("M",)


def test_material_boundary_value_consistency_selected_fields():
    u_window = get_material_boundary_input_field(14, "window_thermal_transmittance")
    assert u_window.unit == "W/(m2*K)"
    assert u_window.topic == "transparent_element"
    assert u_window.source_origin == "M2-5.1"

    solar_irradiation = get_material_boundary_input_field(17, "monthly_total_solar_irradiation_per_element")
    assert solar_irradiation.unit == "kWh/m2"
    assert solar_irradiation.calculation_methods == ("M",)

    shutter_criteria = get_material_boundary_input_field(19, "shutter_switching_criteria")
    assert shutter_criteria.source_origin == "M1-6/M10-1 or Table A.23"


def test_material_boundary_summary_counts():
    summary = summarize_material_boundary_condition_input_tables()
    assert summary["tables_implemented"] == ["13", "14", "15", "16", "17", "18", "19"]
    assert summary["field_counts_by_table"]["14"] >= 40
    assert summary["total_fields"] >= 100
    assert summary["method_counts"]["H"] > 0
    assert summary["method_counts"]["M"] > 0
    assert summary["status"] == "implemented_as_data"


def test_material_boundary_unknown_table_or_field_rejected():
    with pytest.raises(KeyError):
        get_material_boundary_input_fields(99)
    with pytest.raises(KeyError):
        get_material_boundary_input_field(17, "not_a_field")
