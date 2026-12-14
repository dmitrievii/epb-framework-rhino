from __future__ import annotations

import csv
from pathlib import Path

import pytest

from standard_core.residential_spatial_average import (
    adjusted_heating_setpoint_spatial_average_c,
    adjusted_heating_setpoint_spatial_average_from_heat_transfer_c,
    cooling_setpoint_spatial_average_c,
    heating_setpoint_reduction_spatial_average_c,
    specific_heat_transfer_coefficient_residential_w_m2k,
)
from standard_core.tables import get_table_b6_spatial_temperature_averaging_defaults


def _rows(name: str):
    path = Path(__file__).resolve().parents[1] / "audit_inventory" / name
    with path.open("r", encoding="utf-8", newline="") as handle:
        return list(csv.DictReader(handle))


def test_equation_inventory_residential_spatial_average_rows_are_implemented():
    rows = {row["audit_id"]: row for row in _rows("equation_inventory.csv")}
    assert rows["ISO52016_EQ_7"]["implementation_status"] == "implemented"
    assert rows["ISO52016_EQ_7"]["test_status"] == "tested"
    assert rows["ISO52016_EQ_8"]["implementation_status"] == "implemented"
    assert rows["ISO52016_EQ_8"]["test_status"] == "tested"


def test_specific_heat_transfer_coefficient_normal_boundary_and_sign():
    assert specific_heat_transfer_coefficient_residential_w_m2k(150.0, 50.0, 100.0) == pytest.approx(2.0)
    assert specific_heat_transfer_coefficient_residential_w_m2k(0.0, 0.0, 100.0) == pytest.approx(0.0)
    with pytest.raises(ValueError):
        specific_heat_transfer_coefficient_residential_w_m2k(-1.0, 0.0, 100.0)
    with pytest.raises(ValueError):
        specific_heat_transfer_coefficient_residential_w_m2k(1.0, 0.0, 0.0)


def test_heating_setpoint_reduction_equation_7_normal_boundary_and_sign():
    assert heating_setpoint_reduction_spatial_average_c(0.8, 0.5, 2.0, 2.0, 20.0, 0.0) == pytest.approx(2.6666666666666665)
    assert heating_setpoint_reduction_spatial_average_c(0.0, 0.5, 2.0, 2.0, 20.0, 0.0) == pytest.approx(0.0)
    assert heating_setpoint_reduction_spatial_average_c(0.8, 0.0, 2.0, 2.0, 20.0, 0.0) == pytest.approx(0.0)
    assert heating_setpoint_reduction_spatial_average_c(0.8, 0.5, 2.0, 2.0, 10.0, 20.0) < 0.0
    with pytest.raises(ValueError):
        heating_setpoint_reduction_spatial_average_c(1.1, 0.5, 2.0, 2.0, 20.0, 0.0)
    with pytest.raises(ValueError):
        heating_setpoint_reduction_spatial_average_c(0.8, 0.5, -2.0, 2.0, 20.0, 0.0)
    with pytest.raises(ValueError):
        heating_setpoint_reduction_spatial_average_c(0.8, 0.5, 0.0, 0.0, 20.0, 0.0)


def test_adjusted_heating_setpoint_procedure():
    assert adjusted_heating_setpoint_spatial_average_c(20.0, 4.0) == pytest.approx(16.0)
    assert adjusted_heating_setpoint_spatial_average_c(20.0, -1.0) == pytest.approx(21.0)


def test_cooling_setpoint_no_adjustment():
    assert cooling_setpoint_spatial_average_c(26.0) == pytest.approx(26.0)


def test_wrapper_from_heat_transfer_inputs():
    defaults = get_table_b6_spatial_temperature_averaging_defaults()
    result = adjusted_heating_setpoint_spatial_average_from_heat_transfer_c(
        transmission_heat_transfer_w_k=150.0,
        ventilation_heat_transfer_w_k=50.0,
        useful_floor_area_m2=100.0,
        fraction_time_moderate_conditioning=defaults["fmod_t"],
        fraction_space_moderate_conditioning=defaults["fmod_sp"],
        internal_heat_transfer_coefficient_w_m2k=defaults["h_int_spec_w_m2k"],
        full_conditioning_heating_setpoint_c=20.0,
        monthly_external_air_temperature_c=0.0,
    )
    assert result["specific_heat_transfer_coefficient_w_m2k"] == pytest.approx(2.0)
    assert result["setpoint_reduction_k"] == pytest.approx(2.6666666666666665)
    assert result["adjusted_heating_setpoint_c"] == pytest.approx(17.333333333333332)
