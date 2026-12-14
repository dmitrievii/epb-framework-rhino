from __future__ import annotations

import pytest

from standard_core.hourly_internal_environment_capacity import (
    get_hourly_internal_environment_capacity_choice_tables,
    get_table_b17_default_areal_heat_capacity_air_furniture_j_m2k,
    internal_environment_thermal_capacity_63_j_k,
    load_hourly_internal_environment_capacity_metadata,
    summarize_hourly_internal_environment_capacity_6_5_11,
)


def test_metadata_loads() -> None:
    metadata = load_hourly_internal_environment_capacity_metadata()
    assert metadata["clause"] == "6.5.11"
    assert metadata["implemented_items"][0]["audit_id"] == "ISO52016_EQ_63"


def test_equation_63_normal_case() -> None:
    assert internal_environment_thermal_capacity_63_j_k(10000.0, 50.0) == pytest.approx(500000.0)


def test_equation_63_zero_area_boundary() -> None:
    assert internal_environment_thermal_capacity_63_j_k(10000.0, 0.0) == 0.0
    assert internal_environment_thermal_capacity_63_j_k(0.0, 50.0) == 0.0


def test_equation_63_unit_convention_j_per_k() -> None:
    result = internal_environment_thermal_capacity_63_j_k(12000.0, 25.0)
    assert result == pytest.approx(300000.0)


def test_equation_63_rejects_negative_inputs() -> None:
    with pytest.raises(ValueError):
        internal_environment_thermal_capacity_63_j_k(-1.0, 50.0)
    with pytest.raises(ValueError):
        internal_environment_thermal_capacity_63_j_k(10000.0, -1.0)


def test_table_b17_default_lookup() -> None:
    tables = get_hourly_internal_environment_capacity_choice_tables()
    assert tables["table_b_17"]["default_value_j_m2k"] == pytest.approx(10000.0)
    assert get_table_b17_default_areal_heat_capacity_air_furniture_j_m2k() == pytest.approx(10000.0)


def test_summarize_uses_explicit_input() -> None:
    result = summarize_hourly_internal_environment_capacity_6_5_11(
        {
            "areal_heat_capacity_air_and_furniture_j_m2k": 9000.0,
            "useful_floor_area_m2": 40.0,
        }
    )
    assert result["thermal_capacity_internal_environment_j_k"] == pytest.approx(360000.0)
    assert result["input_source"] == "explicit input"


def test_summarize_uses_explicit_table_b17_default() -> None:
    result = summarize_hourly_internal_environment_capacity_6_5_11(
        {
            "use_table_b17_default": True,
            "useful_floor_area_m2": 50.0,
        }
    )
    assert result["areal_heat_capacity_air_and_furniture_j_m2k"] == pytest.approx(10000.0)
    assert result["thermal_capacity_internal_environment_j_k"] == pytest.approx(500000.0)


def test_summarize_requires_explicit_default_selection_or_value() -> None:
    with pytest.raises(ValueError):
        summarize_hourly_internal_environment_capacity_6_5_11({"useful_floor_area_m2": 50.0})
