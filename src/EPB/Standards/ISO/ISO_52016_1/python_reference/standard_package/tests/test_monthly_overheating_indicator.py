from __future__ import annotations

import math
import pytest

from standard_core.monthly_overheating_indicator import (
    annual_overheating_indicator_kh,
    get_overheating_indicator_choice_tables,
    monthly_accumulated_overtemperature_kh,
    overheating_default_cooling_setpoint_c,
    overheating_transmission_coefficient_option_a_w_k,
    summarize_monthly_overheating_indicator_6_6_12,
    validate_overheating_boundary_condition_selection,
)


def test_overheating_choice_tables_are_exposed():
    tables = get_overheating_indicator_choice_tables()
    assert tables["ISO52016_TBL_A_38"]["rule"] == "only_one_yes_per_application_column"
    assert tables["ISO52016_TBL_B_38"]["method_b_details_or_reference"] == "free_text_if_method_b_applies"


def test_validate_overheating_boundary_condition_selection():
    data = validate_overheating_boundary_condition_selection("method_a")
    assert data["method_a_selected"] is True
    assert data["method_b_selected"] is False
    data_b = validate_overheating_boundary_condition_selection("method_b", "national data sheet XYZ")
    assert data_b["method_b_selected"] is True
    with pytest.raises(ValueError):
        validate_overheating_boundary_condition_selection("method_b")
    with pytest.raises(ValueError):
        validate_overheating_boundary_condition_selection("method_c")


def test_default_cooling_setpoint_rule():
    assert overheating_default_cooling_setpoint_c(None) == 26.0
    assert overheating_default_cooling_setpoint_c(25.5) == 25.5


def test_option_a_transmission_coefficient_matches_cooling_value():
    assert overheating_transmission_coefficient_option_a_w_k(120.0) == 120.0
    with pytest.raises(ValueError):
        overheating_transmission_coefficient_option_a_w_k(-1.0)


def test_monthly_accumulated_overtemperature_equation_158():
    result = monthly_accumulated_overtemperature_kh(
        total_heat_gains_overheating_kwh=500.0,
        total_heat_transfer_overheating_kwh=300.0,
        transmission_heat_transfer_coefficient_overheating_w_k=80.0,
        ventilation_heat_transfer_coefficient_overheating_w_k=20.0,
    )
    assert result == 2000.0


def test_monthly_accumulated_overtemperature_boundary_and_sign():
    assert monthly_accumulated_overtemperature_kh(10.0, 10.0, 1.0, 1.0) == 0.0
    assert monthly_accumulated_overtemperature_kh(8.0, 10.0, 1.0, 1.0) == -1000.0
    with pytest.raises(ValueError):
        monthly_accumulated_overtemperature_kh(8.0, 10.0, 0.0, 0.0)
    with pytest.raises(ValueError):
        monthly_accumulated_overtemperature_kh(-1.0, 10.0, 1.0, 1.0)


def test_annual_overheating_indicator_equation_157():
    assert annual_overheating_indicator_kh([1.0] * 12) == 12.0
    assert annual_overheating_indicator_kh([0.0] * 12) == 0.0
    with pytest.raises(ValueError):
        annual_overheating_indicator_kh([1.0] * 11)


def test_summarize_monthly_overheating_indicator():
    result = summarize_monthly_overheating_indicator_6_6_12({
        "zone_id": "ZT1",
        "boundary_condition_method": "method_a",
        "cooling_setpoint_c": None,
        "cooling_transmission_heat_transfer_coefficient_w_k": 80.0,
        "ventilation_heat_transfer_coefficient_overheating_w_k": 20.0,
        "total_heat_gains_overheating_kwh": 500.0,
        "total_heat_transfer_overheating_kwh": 300.0,
        "monthly_accumulated_overtemperatures_kh": [10.0] * 12,
    })
    assert result["cooling_setpoint_for_overheating_c"] == 26.0
    assert result["monthly_accumulated_overtemperature_kh"] == 2000.0
    assert result["annual_overheating_indicator_kh"] == 120.0
    assert result["boundary_condition_selection"]["method_a_selected"] is True
