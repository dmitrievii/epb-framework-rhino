import math
import pytest

from standard_core.hourly_ventilation import (
    adjacent_thermally_conditioned_airflow_policy,
    air_heat_capacity_per_volume_j_m3k,
    load_hourly_ventilation_metadata,
    select_supply_temperature_6_5_10_c,
    supply_moisture_content_dependency_6_5_10,
    supply_temperature_exterior_c,
    supply_temperature_external_unconditioned_zone_c,
    summarize_hourly_ventilation_heat_transfer_supply_moisture_6_5_10,
    total_ventilation_heat_transfer_coefficient_w_k,
    ventilation_heat_transfer_coefficient_61_w_k,
    ventilation_heat_transfer_coefficient_internal_unconditioned_62_w_k,
)


def test_metadata_loads():
    metadata = load_hourly_ventilation_metadata()
    assert metadata["clause"] == "6.5.10"
    assert any(item["audit_id"] == "ISO52016_EQ_61" for item in metadata["implemented_items"])


def test_air_heat_capacity_per_volume_default_values():
    assert air_heat_capacity_per_volume_j_m3k() == pytest.approx(1.204 * 1006.0)


def test_air_heat_capacity_rejects_non_positive_values():
    with pytest.raises(ValueError):
        air_heat_capacity_per_volume_j_m3k(0.0, 1006.0)
    with pytest.raises(ValueError):
        air_heat_capacity_per_volume_j_m3k(1.204, -1.0)


def test_ventilation_heat_transfer_coefficient_61_normal():
    assert ventilation_heat_transfer_coefficient_61_w_k(0.1) == pytest.approx(121.1224)


def test_ventilation_heat_transfer_coefficient_61_zero_airflow():
    assert ventilation_heat_transfer_coefficient_61_w_k(0.0) == 0.0


def test_ventilation_heat_transfer_coefficient_61_rejects_negative_airflow():
    with pytest.raises(ValueError):
        ventilation_heat_transfer_coefficient_61_w_k(-0.1)


def test_ventilation_heat_transfer_coefficient_62_normal():
    base = ventilation_heat_transfer_coefficient_61_w_k(0.1)
    assert ventilation_heat_transfer_coefficient_internal_unconditioned_62_w_k(0.1, 0.5) == pytest.approx(0.5 * base)


def test_ventilation_heat_transfer_coefficient_62_zero_adjustment():
    assert ventilation_heat_transfer_coefficient_internal_unconditioned_62_w_k(0.1, 0.0) == 0.0


def test_ventilation_heat_transfer_coefficient_62_rejects_bad_fraction():
    with pytest.raises(ValueError):
        ventilation_heat_transfer_coefficient_internal_unconditioned_62_w_k(0.1, 1.2)


def test_total_ventilation_heat_transfer_coefficient():
    assert total_ventilation_heat_transfer_coefficient_w_k([10.0, 2.5, 0.0]) == 12.5
    with pytest.raises(ValueError):
        total_ventilation_heat_transfer_coefficient_w_k([10.0, -1.0])


def test_supply_temperature_exterior():
    assert supply_temperature_exterior_c(-5.0) == -5.0


def test_supply_temperature_external_unconditioned_zone():
    assert supply_temperature_external_unconditioned_zone_c(12.0) == 12.0


def test_select_supply_temperature_branches():
    assert select_supply_temperature_6_5_10_c("exterior", external_air_temperature_c=5.0) == 5.0
    assert select_supply_temperature_6_5_10_c("external_unconditioned_zone", unconditioned_zone_temperature_c=9.5) == 9.5
    assert select_supply_temperature_6_5_10_c("system_specific", system_supply_temperature_c=18.0) == 18.0
    with pytest.raises(ValueError):
        select_supply_temperature_6_5_10_c("exterior")
    with pytest.raises(ValueError):
        select_supply_temperature_6_5_10_c("unsupported", external_air_temperature_c=0.0)


def test_adjacent_thermally_conditioned_airflow_policy():
    uncoupled = adjacent_thermally_conditioned_airflow_policy("not_thermally_coupled")
    assert uncoupled["airflow_ignored"] is True
    coupled = adjacent_thermally_conditioned_airflow_policy("thermally_coupled")
    assert coupled["annex_d_required"] is True
    with pytest.raises(ValueError):
        adjacent_thermally_conditioned_airflow_policy("invalid")


def test_supply_moisture_dependency_is_explicit():
    dependency = supply_moisture_content_dependency_6_5_10()
    assert dependency["implementation_status"] == "external_reference_required"
    assert "6.5.14" in dependency["dependency"]


def test_summarize_hourly_ventilation_precheck():
    result = summarize_hourly_ventilation_heat_transfer_supply_moisture_6_5_10(
        {
            "airflow_elements": [
                {
                    "element_id": "outdoor_air",
                    "air_volume_flow_rate_m3_s": 0.1,
                    "coefficient_method": "eq61",
                    "source_type": "exterior",
                    "external_air_temperature_c": 5.0,
                },
                {
                    "element_id": "ztu_air",
                    "air_volume_flow_rate_m3_s": 0.1,
                    "coefficient_method": "eq62_internal_unconditioned",
                    "adjustment_factor_b_ztu": 0.5,
                    "source_type": "external_unconditioned_zone",
                    "unconditioned_zone_temperature_c": 12.0,
                },
            ],
            "adjacent_conditioned_airflow_action": "not_thermally_coupled",
        }
    )
    assert result["clause"] == "6.5.10"
    assert len(result["airflow_elements"]) == 2
    assert result["airflow_elements"][0]["supply_temperature_c"] == 5.0
    assert result["airflow_elements"][1]["supply_temperature_c"] == 12.0
    assert result["total_ventilation_heat_transfer_coefficient_w_k"] == pytest.approx(121.1224 + 60.5612)
    assert result["adjacent_conditioned_airflow_policy"]["airflow_ignored"] is True


def test_summarize_rejects_invalid_element_method():
    with pytest.raises(ValueError):
        summarize_hourly_ventilation_heat_transfer_supply_moisture_6_5_10(
            {
                "airflow_elements": [
                    {
                        "air_volume_flow_rate_m3_s": 0.1,
                        "coefficient_method": "bad",
                        "source_type": "exterior",
                        "external_air_temperature_c": 5.0,
                    }
                ]
            }
        )
