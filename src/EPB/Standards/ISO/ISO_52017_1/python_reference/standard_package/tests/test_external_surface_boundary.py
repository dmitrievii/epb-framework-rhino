import pytest

from standard_core.coefficient_builder import AirBalanceInput, InternalSurfaceBalanceInput
from standard_core.external_surface_boundary import (
    ExternalSurfaceBoundaryInput,
    TransientConductionWithExternalBoundaryInput,
    apply_external_boundary_operator_to_surface_input_c,
    build_backward_euler_1d_conduction_operator_with_external_boundary_c,
    build_external_surface_boundary_terms_c,
    build_surface_air_system_with_external_surface_boundaries_c,
    surface_air_external_boundary_build_result_to_dict,
)
from standard_core.transient_conduction import ConstructionLayer1D


def _boundary(**overrides):
    data = dict(
        external_convective_coefficient_w_m2k=10.0,
        external_air_temperature_c=0.0,
        solar_absorptance=0.0,
        sunlit_factor=1.0,
        direct_irradiance_w_m2=0.0,
        diffuse_irradiance_w_m2=0.0,
        surface_emissivity=0.0,
        longwave_reference_external_air_temperature_k=283.15,
        longwave_reference_external_surface_temperature_k=283.15,
        sky_view_factor=0.0,
        sky_temperature_k=283.15,
    )
    data.update(overrides)
    return ExternalSurfaceBoundaryInput(**data)


def test_external_boundary_terms_from_solar_and_longwave_inputs():
    boundary = _boundary(
        solar_absorptance=0.5,
        direct_irradiance_w_m2=200.0,
        diffuse_irradiance_w_m2=50.0,
    )
    terms = build_external_surface_boundary_terms_c(boundary)
    assert terms.shortwave_heat_flux_w_m2 == pytest.approx(125.0)
    assert terms.longwave_coefficient_w_m2k == pytest.approx(0.0)
    assert terms.known_received_heat_flux_w_m2 == pytest.approx(125.0)
    assert terms.total_environment_coefficient_w_m2k == pytest.approx(10.0)


def test_external_boundary_operator_matches_steady_convective_wall():
    layer = ConstructionLayer1D(0.1, 1.0, 1.0, 1.0, node_count=1)
    operator_input = TransientConductionWithExternalBoundaryInput(
        layers=[layer],
        time_interval_s=3600.0,
        previous_node_temperatures_c=[0.0],
        external_boundary=_boundary(),
    )
    operator = build_backward_euler_1d_conduction_operator_with_external_boundary_c(operator_input)
    assert operator.internal_surface_operator.surface_heat_flux_coefficient_w_m2k == pytest.approx(-5.00001562498372)
    assert operator.internal_surface_operator.surface_known_heat_flux_w_m2 == pytest.approx(0.0)
    assert operator.external_surface_temperature_response_to_internal_surface == pytest.approx(0.4999994791672093)


def test_external_solar_absorption_increases_internal_surface_known_flux():
    layer = ConstructionLayer1D(0.1, 1.0, 1.0, 1.0, node_count=1)
    boundary = _boundary(solar_absorptance=1.0, direct_irradiance_w_m2=100.0)
    operator_input = TransientConductionWithExternalBoundaryInput([layer], 3600.0, [0.0], boundary)
    operator = build_backward_euler_1d_conduction_operator_with_external_boundary_c(operator_input)
    assert operator.internal_surface_operator.surface_known_heat_flux_w_m2 == pytest.approx(49.999947916720934)
    assert operator.external_surface_temperature_known_part_c == pytest.approx(4.999994791672094)


def test_apply_external_boundary_operator_to_surface_terms():
    surface = InternalSurfaceBalanceInput(1, 10.0, 3.0, known_heat_flux_to_surface_w_m2=2.0)
    layer = ConstructionLayer1D(0.1, 1.0, 1.0, 1.0)
    operator_input = TransientConductionWithExternalBoundaryInput([layer], 3600.0, [0.0], _boundary())
    operator = build_backward_euler_1d_conduction_operator_with_external_boundary_c(operator_input)
    modified = apply_external_boundary_operator_to_surface_input_c(surface, operator)
    assert modified.additional_surface_temperature_coefficient_w_m2k < -4.9
    assert modified.known_heat_flux_to_surface_w_m2 == pytest.approx(2.0)


def test_build_surface_air_system_with_external_boundaries_solves():
    surface = InternalSurfaceBalanceInput(1, 10.0, 3.0)
    layer = ConstructionLayer1D(0.1, 1.0, 1.0, 1.0)
    boundary = _boundary(external_air_temperature_c=20.0)
    operator_input = TransientConductionWithExternalBoundaryInput([layer], 3600.0, [20.0], boundary)
    result = build_surface_air_system_with_external_surface_boundaries_c(
        [surface],
        {1: operator_input},
        AirBalanceInput(),
        solve=True,
    )
    assert result.surface_air_result.solution is not None
    assert result.surface_air_result.solution.temperatures_c == pytest.approx([20.0, 20.0])
    assert max(abs(v) for v in result.surface_air_result.solution.residuals) < 1e-10


def test_result_serialization_contains_external_boundary_data():
    surface = InternalSurfaceBalanceInput(1, 10.0, 3.0)
    layer = ConstructionLayer1D(0.1, 1.0, 1.0, 1.0)
    operator_input = TransientConductionWithExternalBoundaryInput([layer], 3600.0, [0.0], _boundary())
    result = build_surface_air_system_with_external_surface_boundaries_c([surface], {1: operator_input}, AirBalanceInput(), False)
    payload = surface_air_external_boundary_build_result_to_dict(result)
    assert '1' in payload['external_boundary_operators']
    assert 'external_boundary_terms' in payload['external_boundary_operators']['1']


def test_external_boundary_rejects_invalid_factor():
    with pytest.raises(ValueError, match='solar_absorptance'):
        build_external_surface_boundary_terms_c(_boundary(solar_absorptance=1.5))
