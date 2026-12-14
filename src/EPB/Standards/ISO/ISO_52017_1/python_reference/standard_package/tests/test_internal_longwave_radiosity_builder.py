import pytest

from standard_core.coefficient_builder import AirBalanceInput, InternalSurfaceBalanceInput
from standard_core.internal_longwave import (
    InternalLongwaveRadiosityInput,
    build_surface_air_system_with_internal_longwave_radiosity_c,
    internal_longwave_linearization_to_dict,
    linearize_internal_longwave_radiosity_terms_c,
    surface_air_internal_longwave_build_result_to_dict,
)
from standard_core.radiation import STEFAN_BOLTZMANN_W_M2K4


def _two_black_surfaces(reference_temperatures_c=(20.0, 10.0)):
    return InternalLongwaveRadiosityInput(
        view_factor_matrix=[[0.0, 1.0], [1.0, 0.0]],
        surface_reflectances=[0.0, 0.0],
        surface_emissivities=[1.0, 1.0],
        reference_surface_temperatures_c=list(reference_temperatures_c),
    )


def test_linearized_black_surface_coefficients_match_t4_derivative():
    result = linearize_internal_longwave_radiosity_terms_c(_two_black_surfaces())
    t1_k = 293.15
    t2_k = 283.15
    expected_dq1_dt1 = -4.0 * STEFAN_BOLTZMANN_W_M2K4 * t1_k ** 3
    expected_dq1_dt2 = 4.0 * STEFAN_BOLTZMANN_W_M2K4 * t2_k ** 3
    assert result.coefficient_matrix_w_m2k[0][0] == pytest.approx(expected_dq1_dt1)
    assert result.coefficient_matrix_w_m2k[0][1] == pytest.approx(expected_dq1_dt2)
    assert result.coefficient_matrix_w_m2k[1][0] == pytest.approx(-expected_dq1_dt1)
    assert result.coefficient_matrix_w_m2k[1][1] == pytest.approx(-expected_dq1_dt2)


def test_linearization_reproduces_reference_fluxes():
    result = linearize_internal_longwave_radiosity_terms_c(_two_black_surfaces())
    for row, known, reference_flux, reference_temperatures in zip(
        result.coefficient_matrix_w_m2k,
        result.known_flux_terms_w_m2,
        result.reference_longwave_fluxes_w_m2,
        [result.reference_surface_temperatures_c] * 2,
    ):
        reconstructed = sum(c * t for c, t in zip(row, reference_temperatures)) + known
        assert reconstructed == pytest.approx(reference_flux)


def test_surface_air_system_with_internal_longwave_solves_reference_state():
    surfaces = [
        InternalSurfaceBalanceInput(1, 10.0, 3.0, -1.0, 20.0),
        InternalSurfaceBalanceInput(2, 10.0, 3.0, -1.0, 20.0),
    ]
    result = build_surface_air_system_with_internal_longwave_radiosity_c(
        surfaces,
        _two_black_surfaces(reference_temperatures_c=(20.0, 20.0)),
        AirBalanceInput(),
        solve=True,
    )
    assert result.surface_air_result.solution is not None
    assert result.surface_air_result.solution.temperatures_c == pytest.approx([20.0, 20.0, 20.0])
    assert max(abs(value) for value in result.surface_air_result.solution.residuals) < 1e-10


def test_internal_longwave_serialization_contains_coefficients():
    lin = linearize_internal_longwave_radiosity_terms_c(_two_black_surfaces())
    payload = internal_longwave_linearization_to_dict(lin)
    assert "coefficient_matrix_w_m2k" in payload
    surfaces = [
        InternalSurfaceBalanceInput(1, 10.0, 3.0, -1.0, 20.0),
        InternalSurfaceBalanceInput(2, 10.0, 3.0, -1.0, 20.0),
    ]
    build = build_surface_air_system_with_internal_longwave_radiosity_c(surfaces, _two_black_surfaces((20.0, 20.0)), AirBalanceInput(), False)
    build_payload = surface_air_internal_longwave_build_result_to_dict(build)
    assert "longwave_linearization" in build_payload
    assert build_payload["surface_air_result"]["solution"] is None


def test_internal_longwave_rejects_dimension_mismatch():
    bad = InternalLongwaveRadiosityInput(
        view_factor_matrix=[[0.0, 1.0]],
        surface_reflectances=[0.0, 0.0],
        surface_emissivities=[1.0, 1.0],
        reference_surface_temperatures_c=[20.0, 20.0],
    )
    with pytest.raises(ValueError, match="view_factor_matrix"):
        linearize_internal_longwave_radiosity_terms_c(bad)
