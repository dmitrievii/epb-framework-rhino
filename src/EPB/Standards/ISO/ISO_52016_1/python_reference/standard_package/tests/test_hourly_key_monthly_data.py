from __future__ import annotations

import pytest

from standard_core.hourly_key_monthly_data import (
    annual_accumulated_overheating_93_kh,
    annual_accumulated_underheating_91_kh,
    annual_cooling_undersizing_89_kwh,
    annual_heating_undersizing_87_kwh,
    cooling_undersizing_condition_90,
    heating_undersizing_condition_88,
    load_hourly_key_monthly_data_metadata,
    monthly_gain_utilization_factor_from_hourly_85,
    monthly_loss_utilization_factor_from_hourly_86,
    overheating_condition_94,
    summarize_hourly_key_monthly_data_from_hourly_output_6_5_15,
    underheating_condition_92,
)


def test_metadata_loads():
    metadata = load_hourly_key_monthly_data_metadata()
    assert metadata["clause"] == "6.5.15"
    assert "ISO52016_EQ_85" in metadata["implemented_audit_ids"]
    assert "ISO52016_EQ_94" in metadata["implemented_audit_ids"]


def test_equation_85_monthly_gain_utilization_factor():
    assert monthly_gain_utilization_factor_from_hourly_85(100.0, 40.0, 80.0) == pytest.approx(0.75)


def test_equation_85_zero_gain_denominator_rejected():
    with pytest.raises(ValueError, match="denominator"):
        monthly_gain_utilization_factor_from_hourly_85(100.0, 40.0, 0.0)


def test_equation_85_sign_convention_allows_negative_result():
    assert monthly_gain_utilization_factor_from_hourly_85(40.0, 100.0, 80.0) == pytest.approx(-0.75)


def test_equation_86_monthly_loss_utilization_factor():
    assert monthly_loss_utilization_factor_from_hourly_86(120.0, 30.0) == pytest.approx(0.75)


def test_equation_86_zero_heat_transfer_denominator_rejected():
    with pytest.raises(ValueError, match="denominator"):
        monthly_loss_utilization_factor_from_hourly_86(0.0, 30.0)


def test_equation_86_sign_convention_allows_negative_result():
    assert monthly_loss_utilization_factor_from_hourly_86(100.0, 120.0) == pytest.approx(-0.2)


def test_equation_88_heating_undersizing_condition():
    assert heating_undersizing_condition_88(5000.0, 4500.0, 100.0) is True
    assert heating_undersizing_condition_88(5000.0, 4950.0, 100.0) is False
    assert heating_undersizing_condition_88(5000.0, 4900.0, 100.0) is False


def test_equation_87_annual_heating_undersizing():
    result = annual_heating_undersizing_87_kwh([5000.0, 4000.0, 4100.0], [4500.0, 3900.0, 4050.0], 100.0)
    assert result == pytest.approx(0.5)


def test_equation_87_explicit_time_interval_scaling():
    result = annual_heating_undersizing_87_kwh([5000.0, 4000.0], [4500.0, 3800.0], 100.0, time_interval_h=0.5)
    assert result == pytest.approx(0.35)


def test_equation_87_rejects_length_mismatch_and_negative_threshold():
    with pytest.raises(ValueError, match="same length"):
        annual_heating_undersizing_87_kwh([5000.0], [4500.0, 3900.0], 100.0)
    with pytest.raises(ValueError, match="greater than or equal to zero"):
        annual_heating_undersizing_87_kwh([5000.0], [4500.0], -1.0)


def test_equation_90_cooling_undersizing_condition():
    assert cooling_undersizing_condition_90(-6000.0, -5200.0, 100.0) is True
    assert cooling_undersizing_condition_90(-6000.0, -5950.0, 100.0) is False
    assert cooling_undersizing_condition_90(-6000.0, -5900.0, 100.0) is False


def test_equation_89_annual_cooling_undersizing():
    result = annual_cooling_undersizing_89_kwh([-6000.0, -3000.0, -4200.0], [-5200.0, -2950.0, -4000.0], 100.0)
    assert result == pytest.approx(1.0)


def test_equation_89_rejects_zero_time_interval():
    with pytest.raises(ValueError, match="greater than zero"):
        annual_cooling_undersizing_89_kwh([-6000.0], [-5200.0], 100.0, time_interval_h=0.0)


def test_equation_92_underheating_condition():
    assert underheating_condition_92(20.0, 18.5, 1.0) is True
    assert underheating_condition_92(20.0, 19.1, 1.0) is False
    assert underheating_condition_92(20.0, 19.0, 1.0) is False


def test_equation_91_annual_accumulated_underheating():
    result = annual_accumulated_underheating_91_kh([20.0, 20.0, 20.0], [18.5, 19.5, 17.0], 1.0)
    assert result == pytest.approx(4.5)


def test_equation_91_explicit_time_interval_scaling():
    result = annual_accumulated_underheating_91_kh([20.0, 20.0], [18.5, 17.0], 1.0, time_interval_h=0.5)
    assert result == pytest.approx(2.25)


def test_equation_94_overheating_condition():
    assert overheating_condition_94(28.0, 26.0, 1.0) is True
    assert overheating_condition_94(26.5, 26.0, 1.0) is False
    assert overheating_condition_94(27.0, 26.0, 1.0) is False


def test_equation_93_annual_accumulated_overheating():
    result = annual_accumulated_overheating_93_kh([28.0, 26.5, 30.0], [26.0, 26.0, 27.0], 1.0)
    assert result == pytest.approx(5.0)


def test_equation_93_rejects_non_numeric_value():
    with pytest.raises(ValueError, match="numeric"):
        annual_accumulated_overheating_93_kh([28.0, "bad"], [26.0, 26.0], 1.0)


def test_summarize_hourly_key_monthly_data():
    result = summarize_hourly_key_monthly_data_from_hourly_output_6_5_15(
        {
            "monthly_utilization": {
                "q_h_ht_kwh": 100.0,
                "q_h_nd_kwh": 40.0,
                "q_h_gn_kwh": 80.0,
                "q_c_ht_kwh": 120.0,
                "q_c_nd_kwh": 30.0,
            },
            "heating_undersizing": {
                "unlimited_loads_w": [5000.0, 4000.0],
                "limited_loads_w": [4500.0, 3900.0],
                "threshold_w": 100.0,
            },
            "cooling_undersizing": {
                "unlimited_loads_w": [-6000.0, -3000.0],
                "limited_loads_w": [-5200.0, -2950.0],
                "threshold_w": 100.0,
            },
            "underheating": {
                "heating_setpoints_c": [20.0, 20.0],
                "operative_temperatures_c": [18.5, 19.5],
                "threshold_k": 1.0,
            },
            "overheating": {
                "operative_temperatures_c": [28.0, 26.5],
                "cooling_setpoints_c": [26.0, 26.0],
                "threshold_k": 1.0,
            },
        }
    )
    assert result["monthly_utilization"]["eta_h_gn"] == pytest.approx(0.75)
    assert result["heating_undersizing_kwh"] == pytest.approx(0.5)
    assert result["cooling_undersizing_kwh"] == pytest.approx(0.8)
    assert result["underheating_kh"] == pytest.approx(1.5)
    assert result["overheating_kh"] == pytest.approx(2.0)


def test_summarize_requires_a_calculation_block():
    with pytest.raises(ValueError, match="at least one"):
        summarize_hourly_key_monthly_data_from_hourly_output_6_5_15({})


def test_output_table_metadata():
    from standard_core.hourly_key_monthly_data import get_clause6515_output_data_tables

    tables = get_clause6515_output_data_tables()
    assert tables["ISO52016_TBL_8"]["table_number"] == "8"
    assert tables["ISO52016_TBL_9"]["table_number"] == "9"
    assert "annual_heating_undersizing_kwh" in tables["ISO52016_TBL_8"]["output_identifiers"]
