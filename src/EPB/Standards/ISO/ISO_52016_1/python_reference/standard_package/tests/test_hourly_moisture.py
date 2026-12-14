from __future__ import annotations

import math

import pytest

from standard_core.hourly_moisture import (
    dehumidification_moisture_load_72_kg_s,
    get_moisture_absorption_desorption_choice_tables,
    humidification_moisture_load_71_kg_s,
    latent_heat_load_dehumidification_74_w,
    latent_heat_load_humidification_73_w,
    local_or_no_humidification_zone_moisture_content_84_kg_kg,
    load_hourly_moisture_metadata,
    maximum_moisture_content_setpoint_76_kg_kg,
    minimum_moisture_content_setpoint_75_kg_kg,
    required_central_dehumidification_supply_moisture_content_79_kg_kg,
    required_central_humidification_supply_moisture_content_78_kg_kg,
    saturation_pressure_zone_air_77_pa,
    summarize_hourly_moisture_content_and_latent_heat_load_6_5_14,
    system_specific_latent_heat_load_dehumidification_83_w,
    system_specific_latent_heat_load_humidification_82_w,
    system_specific_moisture_loads_81_kg_s,
    system_specific_zone_moisture_content_80_kg_kg,
)


def test_metadata_loads():
    metadata = load_hourly_moisture_metadata()
    assert metadata["clause"] == "6.5.14"
    assert "ISO52016_EQ_71" in metadata["implemented_audit_ids"]
    assert "ISO52016_EQ_83" in metadata["implemented_audit_ids"]
    assert "ISO52016_EQ_84" in metadata["implemented_audit_ids"]


def test_table_a20_b20_metadata():
    tables = get_moisture_absorption_desorption_choice_tables()
    assert tables["annex_a_template"]["audit_id"] == "ISO52016_TBL_A_20"
    assert tables["informative_default"]["audit_id"] == "ISO52016_TBL_B_20"
    assert tables["informative_default"]["g_abs_kg_s"] == 0.0
    assert tables["informative_default"]["apply_silently"] is False


def test_equation_71_humidification_load():
    result = humidification_moisture_load_71_kg_s(
        [{"volume_flow_m3_s": 0.1, "supply_moisture_content_kg_kg": 0.004}],
        minimum_moisture_content_setpoint_kg_kg=0.006,
        moisture_production_kg_s=0.00005,
        moisture_absorption_kg_s=0.0,
        indoor_air_volume_m3=100.0,
        previous_internal_moisture_content_kg_kg=0.005,
        time_interval_s=3600.0,
    )
    expected = 1.204 * 0.1 * (0.006 - 0.004) - 0.00005 + 1.204 * 100.0 / 3600.0 * (0.006 - 0.005)
    assert result == pytest.approx(expected)


def test_equation_71_clamps_negative_to_zero():
    result = humidification_moisture_load_71_kg_s(
        [{"volume_flow_m3_s": 0.1, "supply_moisture_content_kg_kg": 0.008}],
        0.006,
        0.0002,
        -0.0001,
        100.0,
        0.006,
        3600.0,
    )
    assert result == 0.0


def test_equation_71_rejects_negative_air_flow():
    with pytest.raises(ValueError, match="volume_flow_m3_s"):
        humidification_moisture_load_71_kg_s(
            [{"volume_flow_m3_s": -0.1, "supply_moisture_content_kg_kg": 0.004}],
            0.006,
            0.0,
            0.0,
            100.0,
            0.005,
            3600.0,
        )


def test_equation_72_dehumidification_load():
    result = dehumidification_moisture_load_72_kg_s(
        [{"volume_flow_m3_s": 0.1, "supply_moisture_content_kg_kg": 0.012}],
        maximum_moisture_content_setpoint_kg_kg=0.010,
        moisture_production_kg_s=0.00005,
        moisture_absorption_kg_s=0.0,
        indoor_air_volume_m3=100.0,
        previous_internal_moisture_content_kg_kg=0.011,
        time_interval_s=3600.0,
    )
    expected = 1.204 * 0.1 * (0.012 - 0.010) + 0.00005 - 1.204 * 100.0 / 3600.0 * (0.010 - 0.011)
    assert result == pytest.approx(expected)


def test_equation_72_clamps_negative_to_zero():
    result = dehumidification_moisture_load_72_kg_s(
        [{"volume_flow_m3_s": 0.1, "supply_moisture_content_kg_kg": 0.006}],
        0.010,
        0.0,
        0.0001,
        100.0,
        0.009,
        3600.0,
    )
    assert result == 0.0


def test_equation_72_sign_of_absorption_and_desorption():
    base = dehumidification_moisture_load_72_kg_s(
        [{"volume_flow_m3_s": 0.1, "supply_moisture_content_kg_kg": 0.012}],
        0.010,
        0.00005,
        0.0,
        100.0,
        0.011,
        3600.0,
    )
    absorption = dehumidification_moisture_load_72_kg_s(
        [{"volume_flow_m3_s": 0.1, "supply_moisture_content_kg_kg": 0.012}],
        0.010,
        0.00005,
        0.00002,
        100.0,
        0.011,
        3600.0,
    )
    desorption = dehumidification_moisture_load_72_kg_s(
        [{"volume_flow_m3_s": 0.1, "supply_moisture_content_kg_kg": 0.012}],
        0.010,
        0.00005,
        -0.00002,
        100.0,
        0.011,
        3600.0,
    )
    assert absorption < base < desorption


def test_equations_73_74_latent_load_conversion():
    assert latent_heat_load_humidification_73_w(0.001, 2_466_000.0) == pytest.approx(2466.0)
    assert latent_heat_load_dehumidification_74_w(0.002, 2_466_000.0) == pytest.approx(4932.0)
    with pytest.raises(ValueError):
        latent_heat_load_humidification_73_w(-0.001)


def test_equations_75_76_moisture_content_setpoints():
    p_sat = saturation_pressure_zone_air_77_pa(20.0)
    x_min = minimum_moisture_content_setpoint_75_kg_kg(50.0, p_sat)
    x_max = maximum_moisture_content_setpoint_76_kg_kg(60.0, p_sat)
    assert x_min == pytest.approx(0.007242879035637302)
    assert x_max == pytest.approx(0.008711743622587233)
    assert x_max > x_min


def test_moisture_setpoint_rejects_invalid_relative_humidity():
    with pytest.raises(ValueError, match="between 0 and 100"):
        minimum_moisture_content_setpoint_75_kg_kg(120.0, 2332.6)


def test_moisture_setpoint_rejects_impossible_vapour_pressure():
    with pytest.raises(ValueError, match="lower than atmospheric"):
        maximum_moisture_content_setpoint_76_kg_kg(100.0, 101_325.0, 101_325.0)


def test_equation_77_saturation_pressure_at_20c():
    assert saturation_pressure_zone_air_77_pa(20.0) == pytest.approx(2332.5960220978072)


def test_equation_77_rejects_singular_temperature():
    with pytest.raises(ValueError, match="greater than -243.12"):
        saturation_pressure_zone_air_77_pa(-243.12)


def test_equations_78_79_required_central_supply_moisture():
    humidification = required_central_humidification_supply_moisture_content_78_kg_kg(0.005, 0.001204, 0.1)
    dehumidification = required_central_dehumidification_supply_moisture_content_79_kg_kg(0.012, 0.001204, 0.1)
    assert humidification == pytest.approx(0.015)
    assert dehumidification == pytest.approx(0.002)


def test_required_central_supply_rejects_zero_mechanical_flow():
    with pytest.raises(ValueError, match="greater than zero"):
        required_central_humidification_supply_moisture_content_78_kg_kg(0.005, 0.001, 0.0)


def test_equation_79_allows_negative_result_without_clipping():
    result = required_central_dehumidification_supply_moisture_content_79_kg_kg(0.001, 0.001204, 0.1)
    assert result == pytest.approx(-0.009)


def test_equation_80_system_specific_zone_moisture_content():
    result = system_specific_zone_moisture_content_80_kg_kg(
        [{"volume_flow_m3_s": 0.1, "supply_moisture_content_kg_kg": 0.006}],
        moisture_production_kg_s=0.00005,
        moisture_absorption_kg_s=0.0,
        indoor_air_volume_m3=100.0,
        previous_internal_moisture_content_kg_kg=0.005,
        time_interval_s=3600.0,
    )
    numerator = 1.204 * 0.1 * 0.006 + 0.00005 + 1.204 * 100.0 / 3600.0 * 0.005
    denominator = 1.204 * 0.1 + 1.204 * 100.0 / 3600.0
    assert result == pytest.approx(numerator / denominator)


def test_equation_80_rejects_zero_denominator():
    with pytest.raises(ValueError, match="denominator"):
        system_specific_zone_moisture_content_80_kg_kg([], 0.0, 0.0, 0.0, 0.005, 3600.0)


def test_equation_81_system_specific_load_split():
    result = system_specific_moisture_loads_81_kg_s(0.010, 0.006, 0.1)
    assert result["net_system_specific_moisture_load_kg_s"] == pytest.approx(1.204 * 0.1 * 0.004)
    assert result["humidification_moisture_load_kg_s"] > 0
    assert result["dehumidification_moisture_load_kg_s"] == 0.0


def test_equation_81_dehumidification_branch():
    result = system_specific_moisture_loads_81_kg_s(0.006, 0.010, 0.1)
    assert result["net_system_specific_moisture_load_kg_s"] < 0
    assert result["humidification_moisture_load_kg_s"] == 0.0
    assert result["dehumidification_moisture_load_kg_s"] > 0


def test_equations_82_83_system_specific_latent_loads():
    assert system_specific_latent_heat_load_humidification_82_w(0.001, 2_466_000.0) == pytest.approx(2466.0)
    assert system_specific_latent_heat_load_dehumidification_83_w(0.002, 2_466_000.0) == pytest.approx(4932.0)



def test_equation_84_local_or_no_humidification_zone_moisture_content():
    result = local_or_no_humidification_zone_moisture_content_84_kg_kg(
        [{"volume_flow_m3_s": 0.1, "supply_moisture_content_kg_kg": 0.005}],
        local_system_moisture_supply_or_removal_kg_s=0.00002,
        moisture_production_kg_s=0.00003,
        moisture_absorption_kg_s=0.0,
        indoor_air_volume_m3=100.0,
        previous_internal_moisture_content_kg_kg=0.006,
        time_interval_s=3600.0,
    )
    numerator = 1.204 * 0.1 * 0.005 + 0.00002 + 0.00003 + 1.204 * 100.0 / 3600.0 * 0.006
    denominator = 1.204 * 0.1 + 1.204 * 100.0 / 3600.0
    assert result == pytest.approx(numerator / denominator)


def test_equation_84_no_system_zero_local_term():
    result = local_or_no_humidification_zone_moisture_content_84_kg_kg(
        [{"volume_flow_m3_s": 0.1, "supply_moisture_content_kg_kg": 0.005}],
        local_system_moisture_supply_or_removal_kg_s=0.0,
        moisture_production_kg_s=0.0,
        moisture_absorption_kg_s=0.0,
        indoor_air_volume_m3=100.0,
        previous_internal_moisture_content_kg_kg=0.005,
        time_interval_s=3600.0,
    )
    assert result == pytest.approx(0.005)


def test_equation_84_sign_convention_local_supply_and_removal():
    base = local_or_no_humidification_zone_moisture_content_84_kg_kg(
        [{"volume_flow_m3_s": 0.1, "supply_moisture_content_kg_kg": 0.005}], 0.0, 0.0, 0.0, 100.0, 0.005, 3600.0
    )
    supply = local_or_no_humidification_zone_moisture_content_84_kg_kg(
        [{"volume_flow_m3_s": 0.1, "supply_moisture_content_kg_kg": 0.005}], 0.00005, 0.0, 0.0, 100.0, 0.005, 3600.0
    )
    removal = local_or_no_humidification_zone_moisture_content_84_kg_kg(
        [{"volume_flow_m3_s": 0.1, "supply_moisture_content_kg_kg": 0.005}], -0.00005, 0.0, 0.0, 100.0, 0.005, 3600.0
    )
    assert removal < base < supply


def test_equation_84_rejects_zero_denominator():
    with pytest.raises(ValueError, match=r"equation \(84\) denominator"):
        local_or_no_humidification_zone_moisture_content_84_kg_kg([], 0.0, 0.0, 0.0, 0.0, 0.005, 3600.0)


def test_summary_precheck_outputs_core_keys():
    result = summarize_hourly_moisture_content_and_latent_heat_load_6_5_14(
        {
            "air_temperature_c": 20.0,
            "humidification_setpoint_relative_humidity_percent": 40.0,
            "dehumidification_setpoint_relative_humidity_percent": 60.0,
            "external_air_moisture_content_kg_kg": 0.005,
            "air_flow_terms": [{"volume_flow_m3_s": 0.1, "supply_moisture_content_kg_kg": 0.005}],
            "moisture_production_kg_s": 0.00002,
            "moisture_absorption_kg_s": 0.0,
            "indoor_air_volume_m3": 100.0,
            "previous_internal_moisture_content_kg_kg": 0.006,
            "time_interval_s": 3600.0,
            "mechanical_supply_air_volume_flow_m3_s": 0.1,
            "actual_system_specific_supply_moisture_content_kg_kg": 0.006,
        }
    )
    assert result["clause"] == "6.5.14"
    assert result["saturation_pressure_pa"] > 0
    assert "humidification_moisture_load_kg_s" in result
    assert "required_central_humidification_supply_moisture_content_kg_kg" in result
    assert "system_specific_moisture_loads" in result
