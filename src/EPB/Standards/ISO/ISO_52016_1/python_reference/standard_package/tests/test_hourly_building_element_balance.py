from __future__ import annotations

import pytest

from standard_core.hourly_building_element_balance import (
    assemble_external_surface_node_balance_41,
    assemble_inside_node_balance_40,
    assemble_internal_surface_node_balance_39,
    evaluate_local_node_balance_residual_w_m2,
    internal_partition_external_surface_parameters_42,
    load_hourly_building_element_balance_metadata,
    summarize_hourly_building_element_balance_6_5_6_3,
)


def test_metadata_loads():
    metadata = load_hourly_building_element_balance_metadata()
    assert metadata["clause"] == "6.5.6.3"
    assert metadata["equations"][0]["audit_id"] == "ISO52016_EQ_39"


def test_assemble_internal_surface_node_balance_39():
    row = assemble_internal_surface_node_balance_39(
        areal_heat_capacity_j_m2k=7200.0,
        time_step_s=3600.0,
        conductance_to_previous_node_w_m2k=1.0,
        internal_convective_heat_transfer_coefficient_w_m2k=2.0,
        internal_radiative_heat_transfer_coefficient_w_m2k=4.0,
        radiative_area_weights=[0.25, 0.75],
        previous_node_temperature_c=20.0,
        internal_heat_gain_w=100.0,
        solar_heat_gain_w=50.0,
        heating_cooling_load_w=200.0,
        total_internal_surface_area_m2=10.0,
        convective_fraction_internal_gains=0.4,
        convective_fraction_solar_gains=0.1,
        convective_fraction_heating_cooling_system=0.4,
    )
    assert row["capacity_coefficient_w_m2k"] == 2.0
    assert row["previous_construction_node_coefficient_w_m2k"] == -1.0
    assert row["own_node_coefficient_w_m2k"] == 9.0
    assert row["air_temperature_coefficient_w_m2k"] == -2.0
    assert row["radiative_surface_temperature_coefficients_w_m2k"] == [-1.0, -3.0]
    # Storage 2*20 + ((0.6*100)+(0.9*50)+(0.6*200))/10 = 62.5
    assert row["rhs_total_w_m2"] == 62.5


def test_internal_surface_node_negative_cooling_sign_convention():
    row = assemble_internal_surface_node_balance_39(
        areal_heat_capacity_j_m2k=0.0,
        time_step_s=3600.0,
        conductance_to_previous_node_w_m2k=0.0,
        internal_convective_heat_transfer_coefficient_w_m2k=0.0,
        internal_radiative_heat_transfer_coefficient_w_m2k=0.0,
        radiative_area_weights=[],
        previous_node_temperature_c=20.0,
        internal_heat_gain_w=0.0,
        solar_heat_gain_w=0.0,
        heating_cooling_load_w=-100.0,
        total_internal_surface_area_m2=10.0,
        convective_fraction_internal_gains=0.0,
        convective_fraction_solar_gains=0.0,
        convective_fraction_heating_cooling_system=0.4,
    )
    assert row["rhs_terms_w_m2"]["non_convective_heating_cooling_load_w_m2"] == -6.0


def test_internal_surface_node_rejects_invalid_fraction():
    with pytest.raises(ValueError, match="between 0 and 1"):
        assemble_internal_surface_node_balance_39(
            areal_heat_capacity_j_m2k=0.0,
            time_step_s=3600.0,
            conductance_to_previous_node_w_m2k=0.0,
            internal_convective_heat_transfer_coefficient_w_m2k=0.0,
            internal_radiative_heat_transfer_coefficient_w_m2k=0.0,
            radiative_area_weights=[],
            previous_node_temperature_c=20.0,
            internal_heat_gain_w=0.0,
            solar_heat_gain_w=0.0,
            heating_cooling_load_w=0.0,
            total_internal_surface_area_m2=10.0,
            convective_fraction_internal_gains=1.2,
            convective_fraction_solar_gains=0.0,
            convective_fraction_heating_cooling_system=0.0,
        )


def test_assemble_inside_node_balance_40():
    row = assemble_inside_node_balance_40(
        areal_heat_capacity_j_m2k=7200.0,
        time_step_s=3600.0,
        conductance_to_previous_node_w_m2k=1.5,
        conductance_to_next_node_w_m2k=2.5,
        previous_node_temperature_c=20.0,
    )
    assert row["capacity_coefficient_w_m2k"] == 2.0
    assert row["previous_node_coefficient_w_m2k"] == -1.5
    assert row["own_node_coefficient_w_m2k"] == 6.0
    assert row["next_node_coefficient_w_m2k"] == -2.5
    assert row["rhs_total_w_m2"] == 40.0


def test_inside_node_zero_capacity_boundary_case():
    row = assemble_inside_node_balance_40(0.0, 3600.0, 1.0, 1.0, 20.0)
    assert row["capacity_coefficient_w_m2k"] == 0.0
    assert row["rhs_total_w_m2"] == 0.0


def test_inside_node_rejects_non_positive_time_step():
    with pytest.raises(ValueError, match="greater than zero"):
        assemble_inside_node_balance_40(7200.0, 0.0, 1.0, 1.0, 20.0)


def test_assemble_external_surface_node_balance_41():
    row = assemble_external_surface_node_balance_41(
        areal_heat_capacity_j_m2k=7200.0,
        time_step_s=3600.0,
        conductance_to_next_node_w_m2k=1.0,
        external_convective_heat_transfer_coefficient_w_m2k=3.0,
        external_radiative_heat_transfer_coefficient_w_m2k=4.0,
        previous_node_temperature_c=20.0,
        external_environment_temperature_c=0.0,
        solar_absorption_coefficient=0.6,
        diffuse_solar_irradiance_w_m2=100.0,
        direct_solar_irradiance_w_m2=200.0,
        obstacle_shading_reduction_factor=0.5,
        sky_heat_flow_rate_w_m2=20.0,
    )
    assert row["capacity_coefficient_w_m2k"] == 2.0
    assert row["own_node_coefficient_w_m2k"] == 10.0
    assert row["next_node_coefficient_w_m2k"] == -1.0
    assert row["rhs_terms_w_m2"]["absorbed_solar_radiation_w_m2"] == 120.0
    assert row["rhs_total_w_m2"] == 140.0


def test_external_surface_node_sky_loss_sign_convention():
    row = assemble_external_surface_node_balance_41(
        0.0, 3600.0, 0.0, 0.0, 0.0, 20.0, 0.0, 0.0, 0.0, 0.0, 0.0, 15.0
    )
    assert row["rhs_total_w_m2"] == -15.0


def test_external_surface_node_rejects_invalid_shading_factor():
    with pytest.raises(ValueError, match="between 0 and 1"):
        assemble_external_surface_node_balance_41(
            0.0, 3600.0, 0.0, 0.0, 0.0, 20.0, 0.0, 0.0, 0.0, 0.0, 1.5, 0.0
        )


def test_internal_partition_external_surface_parameters_42():
    params = internal_partition_external_surface_parameters_42()
    assert params == {
        "equation": "42",
        "hce_w_m2k": 0.0,
        "hre_w_m2k": 0.0,
        "solar_absorption_coefficient": 0.0,
        "sky_heat_flow_w_m2": 0.0,
    }


def test_evaluate_inside_node_residual_zero():
    row = assemble_inside_node_balance_40(0.0, 3600.0, 1.0, 1.0, 20.0)
    residual = evaluate_local_node_balance_residual_w_m2(
        row,
        {
            "previous_node_temperature_c": 20.0,
            "own_node_temperature_c": 20.0,
            "next_node_temperature_c": 20.0,
        },
    )
    assert residual == 0.0


def test_evaluate_external_surface_residual_zero():
    row = assemble_external_surface_node_balance_41(0.0, 3600.0, 1.0, 3.0, 4.0, 20.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0)
    residual = evaluate_local_node_balance_residual_w_m2(
        row,
        {
            "own_node_temperature_c": 0.0,
            "next_node_temperature_c": 0.0,
        },
    )
    assert residual == 0.0


def test_evaluate_internal_surface_residual_sequence_length_check():
    row = assemble_internal_surface_node_balance_39(0.0, 3600.0, 1.0, 2.0, 4.0, [1.0], 20.0, 0.0, 0.0, 0.0, 10.0, 0.0, 0.0, 0.0)
    with pytest.raises(ValueError, match="equal length"):
        evaluate_local_node_balance_residual_w_m2(
            row,
            {
                "previous_construction_node_temperature_c": 20.0,
                "own_node_temperature_c": 20.0,
                "air_temperature_c": 20.0,
                "radiative_surface_temperatures_c": [20.0, 20.0],
            },
        )


def test_summarize_hourly_building_element_balance_precheck():
    result = summarize_hourly_building_element_balance_6_5_6_3(
        {
            "inside_node": {
                "areal_heat_capacity_j_m2k": 7200.0,
                "time_step_s": 3600.0,
                "conductance_to_previous_node_w_m2k": 1.5,
                "conductance_to_next_node_w_m2k": 2.5,
                "previous_node_temperature_c": 20.0,
            },
            "internal_partition": True,
        }
    )
    assert result["status"] == "clause_6_5_6_3_building_element_rows_assembled_full_hourly_matrix_not_implemented"
    assert result["inside_node_row"]["equation"] == "40"
    assert result["internal_partition_external_surface_parameters"]["equation"] == "42"
