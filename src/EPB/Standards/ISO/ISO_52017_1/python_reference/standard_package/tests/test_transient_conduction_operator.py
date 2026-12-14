import pytest

from standard_core.coefficient_builder import AirBalanceInput, InternalSurfaceBalanceInput
from standard_core.transient_conduction import (
    ConstructionLayer1D,
    TransientConductionOperatorInput,
    TransientConductionSurfaceOperator,
    apply_conduction_operator_to_surface_input_c,
    build_backward_euler_1d_conduction_surface_operator_c,
    build_surface_air_system_with_transient_conduction_c,
    surface_transient_conduction_build_result_to_dict,
)


def test_backward_euler_operator_approaches_steady_single_layer_conductance():
    layer = ConstructionLayer1D(
        thickness_m=0.1,
        thermal_conductivity_w_mk=1.0,
        density_kg_m3=1.0,
        specific_heat_capacity_j_kgk=1.0,
        node_count=1,
    )
    operator_input = TransientConductionOperatorInput(
        layers=[layer],
        time_interval_s=3600.0,
        previous_node_temperatures_c=[0.0],
        outer_boundary_temperature_c=20.0,
    )
    operator = build_backward_euler_1d_conduction_surface_operator_c(operator_input)
    assert operator.surface_heat_flux_coefficient_w_m2k == pytest.approx(-10.00000694443962)
    assert operator.surface_known_heat_flux_w_m2 == pytest.approx(199.9998611112076)
    assert operator.interface_conductances_w_m2k == pytest.approx([20.0, 20.0])


def test_backward_euler_operator_includes_storage_known_part():
    layer = ConstructionLayer1D(
        thickness_m=0.1,
        thermal_conductivity_w_mk=1.0,
        density_kg_m3=1000.0,
        specific_heat_capacity_j_kgk=1000.0,
        node_count=1,
    )
    operator_input = TransientConductionOperatorInput(
        layers=[layer],
        time_interval_s=1000.0,
        previous_node_temperatures_c=[30.0],
        outer_boundary_temperature_c=20.0,
    )
    operator = build_backward_euler_1d_conduction_surface_operator_c(operator_input)
    assert operator.storage_coefficients_w_m2k == pytest.approx([100.0])
    assert operator.surface_heat_flux_coefficient_w_m2k == pytest.approx(-17.142857142857142)
    assert operator.surface_known_heat_flux_w_m2 == pytest.approx(485.7142857142857)


def test_apply_conduction_operator_to_surface_terms():
    surface = InternalSurfaceBalanceInput(
        surface_index=1,
        area_m2=10.0,
        convective_coefficient_w_m2k=3.0,
        additional_surface_temperature_coefficient_w_m2k=1.0,
        known_heat_flux_to_surface_w_m2=2.0,
    )
    operator = TransientConductionSurfaceOperator(
        surface_heat_flux_coefficient_w_m2k=-10.0,
        surface_known_heat_flux_w_m2=200.0,
        node_temperature_response_to_internal_surface=[0.5],
        node_temperature_known_part_c=[10.0],
        cell_thicknesses_m=[0.1],
        interface_conductances_w_m2k=[20.0, 20.0],
        storage_coefficients_w_m2k=[0.0],
        source_heat_fluxes_w_m2=[0.0],
        notes='test operator',
    )
    modified = apply_conduction_operator_to_surface_input_c(surface, operator)
    assert modified.additional_surface_temperature_coefficient_w_m2k == pytest.approx(-9.0)
    assert modified.known_heat_flux_to_surface_w_m2 == pytest.approx(202.0)


def test_build_surface_air_system_with_transient_conduction_solves_equilibrium():
    surface = InternalSurfaceBalanceInput(
        surface_index=1,
        area_m2=10.0,
        convective_coefficient_w_m2k=3.0,
    )
    layer = ConstructionLayer1D(
        thickness_m=0.1,
        thermal_conductivity_w_mk=1.0,
        density_kg_m3=1.0,
        specific_heat_capacity_j_kgk=1.0,
        node_count=1,
    )
    operator_input = TransientConductionOperatorInput(
        layers=[layer],
        time_interval_s=3600.0,
        previous_node_temperatures_c=[20.0],
        outer_boundary_temperature_c=20.0,
    )
    result = build_surface_air_system_with_transient_conduction_c(
        [surface],
        {1: operator_input},
        AirBalanceInput(),
        solve=True,
    )
    assert result.surface_air_result.solution is not None
    assert result.surface_air_result.solution.temperatures_c == pytest.approx([20.0, 20.0])
    assert max(abs(value) for value in result.surface_air_result.solution.residuals) < 1e-11


def test_result_serialization_contains_conduction_operator_data():
    surface = InternalSurfaceBalanceInput(1, 10.0, 3.0)
    layer = ConstructionLayer1D(0.1, 1.0, 1.0, 1.0, node_count=1)
    operator_input = TransientConductionOperatorInput([layer], 3600.0, [20.0], 20.0)
    result = build_surface_air_system_with_transient_conduction_c([surface], {1: operator_input}, AirBalanceInput(), False)
    payload = surface_transient_conduction_build_result_to_dict(result)
    assert '1' in payload['conduction_operators']
    assert payload['surface_air_result']['solution'] is None


def test_operator_rejects_invalid_previous_temperature_length():
    layer = ConstructionLayer1D(0.1, 1.0, 1.0, 1.0, node_count=2)
    with pytest.raises(ValueError, match='previous_node_temperatures'):
        build_backward_euler_1d_conduction_surface_operator_c(
            TransientConductionOperatorInput([layer], 3600.0, [20.0], 20.0)
        )
