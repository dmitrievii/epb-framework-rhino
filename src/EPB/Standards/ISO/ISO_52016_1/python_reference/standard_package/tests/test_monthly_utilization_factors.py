from __future__ import annotations

import math
import pytest

from standard_core.monthly_utilization_factors import (
    cooling_heat_balance_ratio,
    cooling_utilization_numerical_parameter,
    gain_utilization_factor_heating,
    get_monthly_utilization_factor_choice_tables,
    get_table_b34_default_gain_utilization_parameters,
    get_table_b35_default_loss_utilization_parameters,
    heat_transfer_utilization_factor_cooling,
    heating_heat_balance_ratio,
    heating_utilization_numerical_parameter,
    summarize_monthly_utilization_factors_6_6_10,
    zone_time_constant_cooling_h,
    zone_time_constant_heating_h,
)


def test_monthly_utilization_choice_tables_are_exposed():
    tables = get_monthly_utilization_factor_choice_tables()
    assert tables["ISO52016_TBL_A_34"]["a_h_0"] == "normative_template_value_to_be_supplied"
    assert tables["ISO52016_TBL_A_35"]["tau_c_0_h"] == "normative_template_value_to_be_supplied"
    assert tables["ISO52016_TBL_B_34"]["a_h_0"] == 1.0
    assert tables["ISO52016_TBL_B_35"]["tau_c_0_h"] == 15.0


def test_table_b34_and_b35_defaults():
    assert get_table_b34_default_gain_utilization_parameters() == {"a_h_0": 1.0, "tau_h_0_h": 15.0}
    assert get_table_b35_default_loss_utilization_parameters() == {"a_c_0": 1.0, "tau_c_0_h": 15.0}


def test_heating_heat_balance_ratio_equation_131():
    assert heating_heat_balance_ratio(40.0, 100.0) == 0.4
    assert heating_heat_balance_ratio(-10.0, 100.0) == -0.1
    with pytest.raises(ValueError):
        heating_heat_balance_ratio(10.0, 0.0)


def test_cooling_heat_balance_ratio_equation_136():
    assert cooling_heat_balance_ratio(80.0, 50.0) == 1.6
    assert cooling_heat_balance_ratio(0.0, 50.0) == 0.0
    with pytest.raises(ValueError):
        cooling_heat_balance_ratio(1.0, -1.0)


def test_numerical_parameters_equations_132_and_137():
    assert heating_utilization_numerical_parameter(1.0, 30.0, 15.0) == 3.0
    assert cooling_utilization_numerical_parameter(1.0, 45.0, 15.0) == 4.0
    assert heating_utilization_numerical_parameter(0.0, 0.0, 15.0) == 0.0
    with pytest.raises(ValueError):
        cooling_utilization_numerical_parameter(1.0, 10.0, 0.0)


def test_heating_gain_utilization_factor_equations_127_to_130():
    assert math.isclose(gain_utilization_factor_heating(0.5, 3.0, 40.0), 0.9333333333333333)
    assert gain_utilization_factor_heating(1.0, 3.0, 40.0) == 0.75
    assert gain_utilization_factor_heating(-2.0, 3.0, 40.0) == -0.5
    assert gain_utilization_factor_heating(-2.0, 3.0, -10.0) == 1.0
    with pytest.raises(ValueError):
        gain_utilization_factor_heating(0.0, 3.0, 1.0)


def test_cooling_heat_transfer_utilization_factor_equations_133_to_135():
    assert math.isclose(heat_transfer_utilization_factor_cooling(2.0, 3.0), 0.9333333333333333)
    assert heat_transfer_utilization_factor_cooling(1.0, 3.0) == 0.75
    assert heat_transfer_utilization_factor_cooling(0.0, 3.0) == 1.0
    assert heat_transfer_utilization_factor_cooling(-1.0, 3.0) == 1.0
    with pytest.raises(ValueError):
        heat_transfer_utilization_factor_cooling(1.2, 0.0)


def test_zone_time_constants_equations_138_and_139():
    capacity = 165000.0 * 50.0
    assert math.isclose(zone_time_constant_heating_h(capacity, 100.0, 20.0, 30.0), 15.277777777777779)
    assert math.isclose(zone_time_constant_cooling_h(capacity, 80.0, 15.0, 25.0), 19.09722222222222)
    assert zone_time_constant_heating_h(0.0, 100.0, 20.0, 30.0) == 0.0
    with pytest.raises(ValueError):
        zone_time_constant_cooling_h(capacity, 0.0, 0.0, 0.0)


def test_summarize_monthly_utilization_factors():
    result = summarize_monthly_utilization_factors_6_6_10({
        "zone_id": "ZT1",
        "q_h_ht_kwh": 100.0,
        "q_h_gn_kwh": 40.0,
        "q_c_ht_kwh": 50.0,
        "q_c_gn_kwh": 80.0,
        "internal_effective_heat_capacity_j_k": 165000.0 * 50.0,
        "heating_transmission_excluding_ground_w_k": 100.0,
        "heating_ground_heat_transfer_adjusted_w_k": 20.0,
        "heating_ventilation_heat_transfer_w_k": 30.0,
        "cooling_transmission_excluding_ground_w_k": 80.0,
        "cooling_ground_heat_transfer_adjusted_w_k": 15.0,
        "cooling_ventilation_heat_transfer_w_k": 25.0,
        "use_table_b34_b35_defaults": True,
    })
    assert result["zone_id"] == "ZT1"
    assert result["reference_parameter_source"] == "table_b34_b35_informative_defaults_explicitly_selected"
    assert math.isclose(result["gamma_h_ztc_m"], 0.4)
    assert math.isclose(result["gamma_c_ztc_m"], 1.6)
    assert 0 < result["eta_h_gn_ztc_m"] <= 1
    assert 0 < result["eta_c_ht_ztc_m"] <= 1


def test_summarize_monthly_utilization_requires_explicit_reference_values_without_defaults():
    with pytest.raises(ValueError):
        summarize_monthly_utilization_factors_6_6_10({
            "zone_id": "ZT1",
            "q_h_ht_kwh": 100.0,
            "q_h_gn_kwh": 40.0,
            "q_c_ht_kwh": 50.0,
            "q_c_gn_kwh": 80.0,
            "internal_effective_heat_capacity_j_k": 165000.0 * 50.0,
            "heating_transmission_excluding_ground_w_k": 100.0,
            "heating_ground_heat_transfer_adjusted_w_k": 20.0,
            "heating_ventilation_heat_transfer_w_k": 30.0,
            "cooling_transmission_excluding_ground_w_k": 80.0,
            "cooling_ground_heat_transfer_adjusted_w_k": 15.0,
            "cooling_ventilation_heat_transfer_w_k": 25.0,
            "use_table_b34_b35_defaults": False,
        })
