from __future__ import annotations

import math
import pytest

from standard_core.monthly_season_length_and_humidification import (
    annual_latent_energy_need_kwh,
    cooling_season_length_months,
    get_humidification_choice_tables,
    get_table_b40_default_latent_heat_recovery_efficiency,
    get_table_b41_default_accumulated_moisture_supply_kg_h_per_kg,
    heating_season_length_months,
    humidification_monthly_fractions_from_heating_needs,
    monthly_dehumidification_need_kwh,
    monthly_dehumidification_needs_kwh,
    monthly_humidification_need_kwh,
    monthly_humidification_needs_kwh,
    summarize_monthly_season_length_and_humidification_6_6_13_6_6_14,
    validate_monthly_humidification_fractions,
)


def test_heating_and_cooling_season_lengths_clause_6613():
    assert heating_season_length_months([0, 10, 20, 0, 0, 0, 0, 0, 0, 5, 8, 9]) == 5
    assert cooling_season_length_months([0, 0, 0, 0, 4, 8, 10, 9, 3, 0, 0, 0]) == 5
    assert heating_season_length_months([0.0] * 12) == 0
    assert cooling_season_length_months([1.0] * 12) == 12


def test_season_length_rejects_non_monthly_vector():
    with pytest.raises(ValueError):
        heating_season_length_months([1.0, 2.0])
    with pytest.raises(ValueError):
        cooling_season_length_months([0.0] * 11 + [-1.0])


def test_table_b39_humidification_fractions_from_heating_need():
    fractions = humidification_monthly_fractions_from_heating_needs([10.0] * 12)
    assert len(fractions) == 12
    assert math.isclose(sum(fractions), 1.0)
    assert math.isclose(fractions[0], 1.0 / 12.0)
    with pytest.raises(ValueError):
        humidification_monthly_fractions_from_heating_needs([0.0] * 12)


def test_validate_monthly_humidification_fractions():
    assert math.isclose(sum(validate_monthly_humidification_fractions([1.0 / 12.0] * 12)), 1.0)
    with pytest.raises(ValueError):
        validate_monthly_humidification_fractions([0.1] * 12)
    with pytest.raises(ValueError):
        validate_monthly_humidification_fractions([1.0 / 12.0] * 11 + [1.2 / 12.0])


def test_monthly_humidification_need_equation_159():
    result = monthly_humidification_need_kwh(
        monthly_fraction_humidification=0.25,
        latent_heat_vaporization_j_kg=2466000.0,
        latent_heat_recovery_efficiency=0.55,
        air_density_kg_m3=1.204,
        mechanical_supply_airflow_m3_s=0.1,
        accumulated_moisture_supply_kg_h_per_kg=4.2,
    )
    expected = 0.25 * 2466000.0 * (1 - 0.55) * 1.204 * 0.1 * 4.2 / 1000.0
    assert math.isclose(result, expected)
    assert monthly_humidification_need_kwh(0.0, 2466000.0, 0.0, 1.204, 0.1, 4.2) == 0.0
    with pytest.raises(ValueError):
        monthly_humidification_need_kwh(1.1, 2466000.0, 0.0, 1.204, 0.1, 4.2)


def test_monthly_dehumidification_need_equation_160():
    assert monthly_dehumidification_need_kwh(50.0, 0.2) == 10.0
    assert monthly_dehumidification_need_kwh(0.0, 0.2) == 0.0
    with pytest.raises(ValueError):
        monthly_dehumidification_need_kwh(-1.0, 0.2)


def test_annual_latent_energy_need_equation_161():
    assert annual_latent_energy_need_kwh([1.0] * 12) == 12.0
    assert annual_latent_energy_need_kwh([0.0] * 12) == 0.0
    with pytest.raises(ValueError):
        annual_latent_energy_need_kwh([1.0] * 13)


def test_monthly_humidification_series_and_summary():
    input_data = {
        "zone_id": "ZT1",
        "monthly_heating_needs_kwh": [100, 80, 40, 10, 0, 0, 0, 0, 5, 30, 70, 90],
        "monthly_cooling_needs_kwh": [0, 0, 0, 0, 10, 25, 40, 35, 15, 0, 0, 0],
        "humidification": {
            "monthly_fraction_source": "table_b39_from_heating_needs",
            "latent_heat_vaporization_j_kg": 2466000.0,
            "use_table_b40_default": True,
            "heat_recovery_type": "other_provisions",
            "air_density_kg_m3": 1.204,
            "mechanical_supply_airflow_m3_s": 0.1,
            "use_table_b41_default": True,
            "space_category": "SPACECAT_OFF",
        },
        "dehumidification": {"fraction_sensible_cooling_need_for_dehumidification": 0.15},
    }
    result = summarize_monthly_season_length_and_humidification_6_6_13_6_6_14(input_data)
    assert result["zone_id"] == "ZT1"
    assert result["heating_season_length_months"] == 8
    assert result["cooling_season_length_months"] == 5
    assert len(result["monthly_humidification_needs_kwh"]) == 12
    assert math.isclose(sum(result["monthly_humidification_fractions"]), 1.0)
    assert math.isclose(result["annual_dehumidification_need_kwh"], 0.15 * sum(input_data["monthly_cooling_needs_kwh"]))
    assert result["status"].startswith("clause_6_6_13_6_6_14")


def test_monthly_dehumidification_series_and_summary():
    values = monthly_dehumidification_needs_kwh([10.0] * 12, 0.1)
    assert values == [1.0] * 12
    hum = monthly_humidification_needs_kwh([1.0 / 12.0] * 12, 2466000.0, 0.0, 1.2, 0.1, 0.17)
    assert len(hum) == 12
    assert all(value > 0 for value in hum)


def test_humidification_choice_tables_are_exposed():
    tables = get_humidification_choice_tables()
    assert tables["ISO52016_TBL_A_39"]["table_number"] == "A.39"
    assert tables["ISO52016_TBL_B_39"]["formula"] == "f_HU_m = Q_H_nd_m / Q_H_nd_an"
    assert tables["ISO52016_TBL_B_40"]["default_efficiencies"]["other_provisions"] == 0.0
    assert tables["ISO52016_TBL_B_41"]["default_values_by_space_category"]["SPACECAT_OFF"] == 4.2


def test_table_b40_default_latent_heat_recovery_lookup():
    assert get_table_b40_default_latent_heat_recovery_efficiency("moisture_transport_from_exhaust_to_supply") == 0.55
    assert get_table_b40_default_latent_heat_recovery_efficiency("heat_recovery_wheel") == 0.55
    assert get_table_b40_default_latent_heat_recovery_efficiency("other_provisions") == 0.0
    with pytest.raises(ValueError):
        get_table_b40_default_latent_heat_recovery_efficiency("unknown")


def test_table_b41_default_accumulated_moisture_lookup():
    assert get_table_b41_default_accumulated_moisture_supply_kg_h_per_kg("SPACECAT_OFF") == 4.2
    assert get_table_b41_default_accumulated_moisture_supply_kg_h_per_kg("SPACECAT_ EDUC") == 4.2
    assert get_table_b41_default_accumulated_moisture_supply_kg_h_per_kg("SPACECAT_REST_KITCH") == 0.0
    with pytest.raises(ValueError):
        get_table_b41_default_accumulated_moisture_supply_kg_h_per_kg("SPACECAT_UNKNOWN")
