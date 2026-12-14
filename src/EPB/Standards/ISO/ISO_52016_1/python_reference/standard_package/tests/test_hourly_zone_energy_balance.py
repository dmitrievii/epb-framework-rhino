from __future__ import annotations

import math
import pytest

from standard_core.hourly_zone_energy_balance import (
    assemble_zone_air_balance_equation_38,
    evaluate_zone_air_balance_residual_w,
    load_hourly_zone_energy_balance_metadata,
    solve_matrix_system_37,
    summarize_hourly_zone_energy_balance_6_5_6_start,
    validate_matrix_system_37,
)


def _sample_row():
    return assemble_zone_air_balance_equation_38(
        internal_thermal_capacity_j_k=360000.0,
        time_step_s=3600.0,
        element_areas_m2=[10.0, 5.0],
        internal_convective_heat_transfer_coefficients_w_m2k=[2.0, 3.0],
        ventilation_heat_transfer_coefficients_w_k=[30.0, 10.0],
        supply_temperatures_c=[18.0, 16.0],
        thermal_bridge_heat_transfer_coefficient_w_k=5.0,
        previous_internal_air_temperature_c=20.0,
        external_air_temperature_c=0.0,
        internal_heat_gain_w=100.0,
        solar_heat_gain_w=50.0,
        heating_cooling_load_w=200.0,
        convective_fraction_internal_gains=0.4,
        convective_fraction_solar_gains=0.1,
        convective_fraction_heating_cooling_system=0.4,
    )


def test_metadata_loads():
    metadata = load_hourly_zone_energy_balance_metadata()
    assert metadata["clause"] == "6.5.6"
    assert metadata["tables"][1]["default_values"]["convective_fraction_solar_gains"] == 0.10


def test_validate_matrix_system_equation_37():
    result = validate_matrix_system_37([[2.0, 0.0], [0.0, 3.0]], [4.0, 9.0])
    assert result["valid"] is True
    assert result["dimension"] == 2


def test_validate_matrix_system_rejects_non_square_matrix():
    with pytest.raises(ValueError, match="square"):
        validate_matrix_system_37([[1.0, 2.0]], [3.0])


def test_solve_matrix_system_equation_37():
    assert solve_matrix_system_37([[2.0, 0.0], [0.0, 3.0]], [4.0, 9.0]) == [2.0, 3.0]


def test_solve_matrix_system_rejects_singular_matrix():
    with pytest.raises(ValueError, match="singular"):
        solve_matrix_system_37([[1.0, 2.0], [2.0, 4.0]], [1.0, 2.0])


def test_assemble_zone_air_balance_equation_38():
    row = _sample_row()
    # C/dt = 100 W/K, surface couplings = 20 + 15 W/K, ventilation = 40 W/K, bridge = 5 W/K
    assert row["capacity_coefficient_w_k"] == 100.0
    assert row["element_convective_couplings_w_k"] == [20.0, 15.0]
    assert row["surface_temperature_coefficients_w_k"] == [-20.0, -15.0]
    assert row["air_temperature_coefficient_w_k"] == 180.0
    # RHS = 100*20 + 30*18 + 10*16 + 5*0 + 0.4*100 + 0.1*50 + 0.4*200
    assert row["rhs_total_w"] == 2825.0


def test_assemble_zone_air_balance_zero_boundary_case():
    row = assemble_zone_air_balance_equation_38(
        internal_thermal_capacity_j_k=0.0,
        time_step_s=3600.0,
        element_areas_m2=[],
        internal_convective_heat_transfer_coefficients_w_m2k=[],
        ventilation_heat_transfer_coefficients_w_k=[],
        supply_temperatures_c=[],
        thermal_bridge_heat_transfer_coefficient_w_k=0.0,
        previous_internal_air_temperature_c=20.0,
        external_air_temperature_c=0.0,
        internal_heat_gain_w=0.0,
        solar_heat_gain_w=0.0,
        heating_cooling_load_w=0.0,
        convective_fraction_internal_gains=0.0,
        convective_fraction_solar_gains=0.0,
        convective_fraction_heating_cooling_system=0.0,
    )
    assert row["air_temperature_coefficient_w_k"] == 0.0
    assert row["rhs_total_w"] == 0.0


def test_assemble_zone_air_balance_sign_convention_for_cooling_load():
    row = assemble_zone_air_balance_equation_38(
        internal_thermal_capacity_j_k=0.0,
        time_step_s=3600.0,
        element_areas_m2=[],
        internal_convective_heat_transfer_coefficients_w_m2k=[],
        ventilation_heat_transfer_coefficients_w_k=[],
        supply_temperatures_c=[],
        thermal_bridge_heat_transfer_coefficient_w_k=0.0,
        previous_internal_air_temperature_c=20.0,
        external_air_temperature_c=0.0,
        internal_heat_gain_w=0.0,
        solar_heat_gain_w=0.0,
        heating_cooling_load_w=-100.0,
        convective_fraction_internal_gains=0.0,
        convective_fraction_solar_gains=0.0,
        convective_fraction_heating_cooling_system=0.4,
    )
    assert row["rhs_terms_w"]["convective_heating_cooling_load_w"] == -40.0


def test_assemble_zone_air_balance_rejects_mismatched_sequences():
    with pytest.raises(ValueError, match="equal length"):
        assemble_zone_air_balance_equation_38(
            internal_thermal_capacity_j_k=360000.0,
            time_step_s=3600.0,
            element_areas_m2=[10.0],
            internal_convective_heat_transfer_coefficients_w_m2k=[2.0, 3.0],
            ventilation_heat_transfer_coefficients_w_k=[],
            supply_temperatures_c=[],
            thermal_bridge_heat_transfer_coefficient_w_k=0.0,
            previous_internal_air_temperature_c=20.0,
            external_air_temperature_c=0.0,
            internal_heat_gain_w=0.0,
            solar_heat_gain_w=0.0,
            heating_cooling_load_w=0.0,
            convective_fraction_internal_gains=0.0,
            convective_fraction_solar_gains=0.0,
            convective_fraction_heating_cooling_system=0.0,
        )


def test_evaluate_zone_air_balance_residual_equation_38():
    row = {"air_temperature_coefficient_w_k": 2.0, "surface_temperature_coefficients_w_k": [-1.0], "rhs_total_w": 20.0}
    assert evaluate_zone_air_balance_residual_w(row, 15.0, [10.0]) == 0.0


def test_summarize_hourly_zone_energy_balance_precheck():
    input_data = {
        "zone_id": "Z1",
        "internal_thermal_capacity_j_k": 360000.0,
        "time_step_s": 3600.0,
        "element_areas_m2": [10.0],
        "internal_convective_heat_transfer_coefficients_w_m2k": [2.0],
        "ventilation_heat_transfer_coefficients_w_k": [30.0],
        "supply_temperatures_c": [18.0],
        "thermal_bridge_heat_transfer_coefficient_w_k": 5.0,
        "previous_internal_air_temperature_c": 20.0,
        "external_air_temperature_c": 0.0,
        "internal_heat_gain_w": 100.0,
        "solar_heat_gain_w": 50.0,
        "heating_cooling_load_w": 200.0,
        "convective_fraction_internal_gains": 0.4,
        "convective_fraction_solar_gains": 0.1,
        "convective_fraction_heating_cooling_system": 0.4,
        "internal_air_temperature_c": 20.0,
        "internal_surface_temperatures_c": [19.0],
        "matrix_a": [[2.0, 0.0], [0.0, 3.0]],
        "vector_b": [4.0, 9.0],
    }
    result = summarize_hourly_zone_energy_balance_6_5_6_start(input_data)
    assert result["status"] == "clause_6_5_6_zone_air_balance_row_assembled_full_hourly_solver_not_implemented"
    assert result["matrix_solution_vector"] == [2.0, 3.0]
    assert math.isclose(result["residual_w"], 155.0 * 20.0 - 20.0 * 19.0 - result["zone_air_balance_row"]["rhs_total_w"])
