import pytest

from standard_core.monthly_ventilation import (
    monthly_ventilation_heat_transfer_kwh,
    ventilation_heat_transfer_coefficient_method_a_w_k,
    temperature_adjustment_factor_ventilation,
    temperature_adjustment_factor_unconditioned_zone_ventilation,
    summarize_monthly_ventilation_heat_transfer_6_6_6,
)
from standard_core.tables import (
    get_monthly_ventilation_choice_tables,
    get_table_b27_default_monthly_ventilation_method,
    get_table_b28_default_ventilation_dynamics_factor,
)


def test_monthly_ventilation_heat_transfer_equation_113_normal_boundary_and_sign():
    assert monthly_ventilation_heat_transfer_kwh(10.0, 20.0, 5.0, 744.0) == pytest.approx(111.6)
    assert monthly_ventilation_heat_transfer_kwh(0.0, 20.0, 5.0, 744.0) == pytest.approx(0.0)
    assert monthly_ventilation_heat_transfer_kwh(10.0, 18.0, 20.0, 744.0) == pytest.approx(-14.88)
    with pytest.raises(ValueError):
        monthly_ventilation_heat_transfer_kwh(-1.0, 20.0, 5.0, 744.0)
    with pytest.raises(ValueError):
        monthly_ventilation_heat_transfer_kwh(1.0, 20.0, 5.0, 0.0)


def test_ventilation_heat_transfer_coefficient_method_a_equation_114():
    elements = [
        {"airflow_rate_m3_s": 0.05, "temperature_adjustment_factor": 1.0, "dynamics_correction_factor": 1.0},
        {"airflow_rate_m3_s": 0.02, "temperature_adjustment_factor": 0.5, "dynamics_correction_factor": 1.0},
    ]
    expected = 1.204 * 1006.0 * (0.05 + 0.01)
    assert ventilation_heat_transfer_coefficient_method_a_w_k(elements) == pytest.approx(expected)
    assert ventilation_heat_transfer_coefficient_method_a_w_k([]) == pytest.approx(0.0)
    with pytest.raises(ValueError):
        ventilation_heat_transfer_coefficient_method_a_w_k([{"airflow_rate_m3_s": -1.0, "temperature_adjustment_factor": 1.0, "dynamics_correction_factor": 1.0}])
    with pytest.raises(ValueError):
        ventilation_heat_transfer_coefficient_method_a_w_k([{"airflow_rate_m3_s": 0.1, "temperature_adjustment_factor": 1.0}])


def test_temperature_adjustment_factor_equation_115():
    assert temperature_adjustment_factor_ventilation(20.0, 10.0, 0.0) == pytest.approx(0.5)
    assert temperature_adjustment_factor_ventilation(20.0, 0.0, 0.0) == pytest.approx(1.0)
    assert temperature_adjustment_factor_ventilation(20.0, 30.0, 0.0) == pytest.approx(-0.5)
    with pytest.raises(ValueError):
        temperature_adjustment_factor_ventilation(20.0, 10.0, 20.0)


def test_unconditioned_zone_temperature_adjustment_factor_equation_116():
    assert temperature_adjustment_factor_unconditioned_zone_ventilation(0.4) == pytest.approx(0.4)
    assert temperature_adjustment_factor_unconditioned_zone_ventilation(0.0) == pytest.approx(0.0)
    assert temperature_adjustment_factor_unconditioned_zone_ventilation(1.0) == pytest.approx(1.0)
    with pytest.raises(ValueError):
        temperature_adjustment_factor_unconditioned_zone_ventilation(1.1)


def test_monthly_ventilation_choice_tables():
    tables = get_monthly_ventilation_choice_tables()
    assert "ISO52016_TBL_A_27" in tables
    assert "ISO52016_TBL_A_28" in tables
    assert "ISO52016_TBL_B_27" in tables
    assert "ISO52016_TBL_B_28" in tables
    assert get_table_b27_default_monthly_ventilation_method() == "method_a"
    assert get_table_b28_default_ventilation_dynamics_factor() == pytest.approx(1.0)


def test_summarize_monthly_ventilation_6_6_6_precheck():
    data = {
        "zone_id": "ZT1",
        "method": "method_a",
        "air_density_kg_m3": 1.204,
        "specific_heat_air_j_kgk": 1006.0,
        "calculation_temperature_heating_c": 20.0,
        "calculation_temperature_cooling_c": 26.0,
        "monthly_external_air_temperature_c": 5.0,
        "duration_h": 744.0,
        "use_table_b28_default_dynamics_factor": True,
        "heating_airflow_elements": [
            {"airflow_rate_m3_s": 0.05, "supply_temperature_c": 5.0},
            {"airflow_rate_m3_s": 0.01, "adjustment_factor_unconditioned_zone": 0.5},
        ],
        "cooling_airflow_elements": [
            {"airflow_rate_m3_s": 0.05, "temperature_adjustment_factor": 1.0, "dynamics_correction_factor": 1.0},
        ],
    }
    result = summarize_monthly_ventilation_heat_transfer_6_6_6(data)
    expected_h = 1.204 * 1006.0 * (0.05 * 1.0 + 0.01 * 0.5)
    expected_c = 1.204 * 1006.0 * 0.05
    assert result["heating_ventilation_heat_transfer_coefficient_w_k"] == pytest.approx(expected_h)
    assert result["cooling_ventilation_heat_transfer_coefficient_w_k"] == pytest.approx(expected_c)
    assert result["heating_ventilation_heat_transfer_kwh"] == pytest.approx(expected_h * (20.0 - 5.0) * 744.0 * 0.001)
    assert result["cooling_ventilation_heat_transfer_kwh"] == pytest.approx(expected_c * (26.0 - 5.0) * 744.0 * 0.001)
    assert result["status"].startswith("clause_6_6_6")
    with pytest.raises(NotImplementedError):
        summarize_monthly_ventilation_heat_transfer_6_6_6({"zone_id": "ZT1", "method": "method_b"})
