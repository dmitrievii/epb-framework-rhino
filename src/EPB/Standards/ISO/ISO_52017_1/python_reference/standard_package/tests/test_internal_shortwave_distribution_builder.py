import pytest

from standard_core.coefficient_builder import AirBalanceInput, InternalSurfaceBalanceInput
from standard_core.internal_shortwave import (
    InternalShortwaveDistributionInput,
    InternalShortwaveDistributionResult,
    SurfaceShortwaveDistributionInput,
    apply_internal_shortwave_distribution_to_surface_air_inputs_c,
    build_surface_air_system_with_internal_shortwave_distribution_c,
    calculate_internal_shortwave_distribution_terms_c,
    surface_air_internal_shortwave_build_result_to_dict,
)


def _surfaces():
    return [
        InternalSurfaceBalanceInput(1, 10.0, 3.0, -1.0, 20.0),
        InternalSurfaceBalanceInput(2, 10.0, 3.0, -1.0, 20.0),
    ]


def _shortwave_input():
    return InternalShortwaveDistributionInput(
        direct_irradiance_w_m2=[100.0],
        direct_solar_transmittance=[0.5],
        sunlit_glazing_area_m2=[1.0],
        diffuse_irradiance_w_m2=[50.0],
        diffuse_solar_transmittance=[0.5],
        glazing_area_m2=[2.0],
        solar_to_air_factor=0.1,
        solar_loss_factor=0.2,
        surface_distributions=[SurfaceShortwaveDistributionInput(1, 0.5), SurfaceShortwaveDistributionInput(2, 0.5)],
    )


def test_calculate_internal_shortwave_distribution_terms():
    result = calculate_internal_shortwave_distribution_terms_c(_shortwave_input(), _surfaces())
    assert result.direct_solar_entering_zone_w == pytest.approx(50.0)
    assert result.diffuse_solar_entering_zone_w == pytest.approx(50.0)
    assert result.solar_to_air_heat_flow_w == pytest.approx(8.0)
    assert result.surface_shortwave_fluxes_w_m2[1] == pytest.approx(3.6)
    assert result.surface_shortwave_fluxes_w_m2[2] == pytest.approx(3.6)
    assert result.total_surface_absorbed_heat_flow_w == pytest.approx(72.0)
    assert result.distribution_factor_sum == pytest.approx(1.0)


def test_apply_internal_shortwave_distribution_augments_surface_and_air_terms():
    shortwave_result = InternalShortwaveDistributionResult(
        direct_solar_entering_zone_w=0.0,
        diffuse_solar_entering_zone_w=0.0,
        solar_to_air_heat_flow_w=2.0,
        surface_shortwave_fluxes_w_m2={1: 3.0},
        surface_absorbed_heat_flows_w={1: 30.0},
        total_surface_absorbed_heat_flow_w=30.0,
        distribution_factor_sum=1.0,
        notes=[],
    )
    surfaces, air = apply_internal_shortwave_distribution_to_surface_air_inputs_c(
        [InternalSurfaceBalanceInput(1, 10.0, 3.0, known_heat_flux_to_surface_w_m2=1.0)],
        AirBalanceInput(known_heat_flow_to_air_w=4.0),
        shortwave_result,
    )
    assert surfaces[0].known_heat_flux_to_surface_w_m2 == pytest.approx(4.0)
    assert air.known_heat_flow_to_air_w == pytest.approx(6.0)


def test_build_surface_air_system_with_internal_shortwave_distribution():
    result = build_surface_air_system_with_internal_shortwave_distribution_c(_surfaces(), AirBalanceInput(), _shortwave_input(), solve=True)
    assert result.shortwave_distribution.solar_to_air_heat_flow_w == pytest.approx(8.0)
    assert result.augmented_surface_inputs[0].known_heat_flux_to_surface_w_m2 == pytest.approx(23.6)
    assert result.augmented_air_balance_input.known_heat_flow_to_air_w == pytest.approx(8.0)
    assert result.surface_air_result.solution is not None
    assert result.surface_air_result.solution.temperatures_c == pytest.approx([23.2, 23.2, 23.3333333333])
    assert max(abs(value) for value in result.surface_air_result.solution.residuals) < 1e-10


def test_result_serialization_contains_shortwave_payload():
    result = build_surface_air_system_with_internal_shortwave_distribution_c(_surfaces(), AirBalanceInput(), _shortwave_input(), solve=True)
    payload = surface_air_internal_shortwave_build_result_to_dict(result)
    assert payload["shortwave_distribution"]["surface_shortwave_fluxes_w_m2"]["1"] == pytest.approx(3.6)
    assert payload["augmented_air_balance_input"]["known_heat_flow_to_air_w"] == pytest.approx(8.0)
    assert payload["solution"]["max_abs_residual"] < 1e-10


def test_distribution_factor_sum_is_not_silently_normalized():
    sw = InternalShortwaveDistributionInput(
        direct_irradiance_w_m2=[100.0],
        direct_solar_transmittance=[0.5],
        sunlit_glazing_area_m2=[1.0],
        diffuse_irradiance_w_m2=[50.0],
        diffuse_solar_transmittance=[0.5],
        glazing_area_m2=[2.0],
        solar_to_air_factor=0.1,
        solar_loss_factor=0.2,
        surface_distributions=[SurfaceShortwaveDistributionInput(1, 0.25)],
    )
    result = calculate_internal_shortwave_distribution_terms_c(sw, _surfaces())
    assert result.distribution_factor_sum == pytest.approx(0.25)
    assert any("not normalized" in note for note in result.notes)


def test_invalid_shortwave_surface_mapping_raises():
    sw = _shortwave_input()
    bad = InternalShortwaveDistributionInput(
        sw.direct_irradiance_w_m2,
        sw.direct_solar_transmittance,
        sw.sunlit_glazing_area_m2,
        sw.diffuse_irradiance_w_m2,
        sw.diffuse_solar_transmittance,
        sw.glazing_area_m2,
        sw.solar_to_air_factor,
        sw.solar_loss_factor,
        [SurfaceShortwaveDistributionInput(3, 1.0)],
    )
    with pytest.raises(ValueError):
        calculate_internal_shortwave_distribution_terms_c(bad, _surfaces())
