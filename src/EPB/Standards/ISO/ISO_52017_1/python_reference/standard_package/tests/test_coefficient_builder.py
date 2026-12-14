import pytest

from standard_core.coefficient_builder import (
    AirBalanceInput,
    InternalSurfaceBalanceInput,
    build_and_optionally_solve_surface_air_global_balance_c,
    build_internal_air_balance_row_c,
    build_internal_surface_balance_row_c,
    build_surface_air_global_balance_system_c,
    surface_air_build_result_to_dict,
)


def test_build_internal_surface_balance_row_from_terms():
    surface = InternalSurfaceBalanceInput(
        surface_index=1,
        area_m2=10.0,
        convective_coefficient_w_m2k=3.0,
        additional_surface_temperature_coefficient_w_m2k=2.0,
        known_heat_flux_to_surface_w_m2=-45.0,
    )
    row = build_internal_surface_balance_row_c(surface, number_of_internal_surfaces=2)
    assert row.row_index == 0
    assert row.known_term == pytest.approx(45.0)
    assert [(term.unknown_index, term.coefficient) for term in row.terms] == [(0, 5.0), (2, -3.0)]


def test_build_internal_air_balance_row_from_area_weighted_terms():
    surfaces = [
        InternalSurfaceBalanceInput(1, 10.0, 3.0),
        InternalSurfaceBalanceInput(2, 5.0, 4.0),
    ]
    row = build_internal_air_balance_row_c(surfaces, AirBalanceInput(known_heat_flow_to_air_w=-70.0), 2)
    assert row.row_index == 2
    assert row.known_term == pytest.approx(70.0)
    assert [(term.unknown_index, term.coefficient) for term in row.terms] == [(0, 30.0), (1, 20.0), (2, -50.0)]


def test_build_surface_air_global_balance_system_and_solve():
    surfaces = [
        InternalSurfaceBalanceInput(1, 10.0, 3.0, 2.0, -45.0),
        InternalSurfaceBalanceInput(2, 5.0, 4.0, 1.0, -30.0),
    ]
    system = build_surface_air_global_balance_system_c(surfaces, AirBalanceInput(known_heat_flow_to_air_w=-70.0))
    assert system.coefficient_matrix == [[5.0, 0.0, -3.0], [0.0, 5.0, -4.0], [30.0, 20.0, -50.0]]
    assert system.known_terms == [45.0, 30.0, 70.0]
    result = build_and_optionally_solve_surface_air_global_balance_c(surfaces, AirBalanceInput(known_heat_flow_to_air_w=-70.0))
    assert result.solution is not None
    assert result.solution.temperatures_c == pytest.approx([21.0, 22.0, 20.0])
    assert max(abs(value) for value in result.solution.residuals) < 1e-12


def test_build_and_optionally_solve_surface_air_global_balance_without_solving():
    surfaces = [InternalSurfaceBalanceInput(1, 10.0, 2.0, 3.0, -100.0)]
    result = build_and_optionally_solve_surface_air_global_balance_c(surfaces, AirBalanceInput(-60.0), solve=False)
    assert result.solution is None
    assert result.system.unknown_labels == ["theta_is_1_c", "theta_int_a_c"]


def test_surface_air_build_result_to_dict():
    surfaces = [
        InternalSurfaceBalanceInput(1, 10.0, 3.0, 2.0, -45.0),
        InternalSurfaceBalanceInput(2, 5.0, 4.0, 1.0, -30.0),
    ]
    result = build_and_optionally_solve_surface_air_global_balance_c(surfaces, AirBalanceInput(-70.0))
    payload = surface_air_build_result_to_dict(result)
    assert payload["solution"]["temperature_by_label"]["theta_int_a_c"] == pytest.approx(20.0)
    assert payload["system"]["row_source_formulas"] == ["Formula (4) with Formula (13)", "Formula (4) with Formula (13)", "Formula (3) with Formula (13)"]


def test_coefficient_builder_rejects_invalid_surface_indices_and_values():
    with pytest.raises(ValueError):
        build_surface_air_global_balance_system_c([InternalSurfaceBalanceInput(2, 10.0, 3.0)], AirBalanceInput())
    with pytest.raises(ValueError):
        build_surface_air_global_balance_system_c([InternalSurfaceBalanceInput(1, 0.0, 3.0)], AirBalanceInput())
    with pytest.raises(ValueError):
        build_surface_air_global_balance_system_c([InternalSurfaceBalanceInput(1, 10.0, -1.0)], AirBalanceInput())
