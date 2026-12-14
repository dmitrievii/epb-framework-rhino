import math

import pytest

from standard_core.coefficient_builder import AirBalanceInput, InternalSurfaceBalanceInput
from standard_core.load_control import (
    SensibleLoadControlInput,
    apply_sensible_load_to_surface_air_inputs_c,
    build_surface_air_system_with_load_control_c,
    sensible_load_application_result_to_dict,
    sensible_load_control_result_to_dict,
    solve_sensible_load_for_setpoint_c,
    surface_air_load_control_build_result_to_dict,
)


def _simple_surfaces():
    return [InternalSurfaceBalanceInput(1, 10.0, 2.0, 1.0, -20.0)]


def _simple_air():
    return AirBalanceInput(known_heat_flow_to_air_w=500.0, additional_air_temperature_coefficient_w_k=-50.0)


def test_apply_sensible_load_splits_convective_and_radiative_terms():
    control = SensibleLoadControlInput("air_temperature", 20.0, 0.75, 0.25)
    result = apply_sensible_load_to_surface_air_inputs_c(_simple_surfaces(), AirBalanceInput(), control, 100.0)
    assert result.convective_component_w == pytest.approx(75.0)
    assert result.radiative_component_w == pytest.approx(25.0)
    assert result.radiative_heat_flux_w_m2 == pytest.approx(2.5)
    assert result.augmented_air_balance_input.known_heat_flow_to_air_w == pytest.approx(75.0)
    assert result.augmented_surface_inputs[0].known_heat_flux_to_surface_w_m2 == pytest.approx(-17.5)


def test_solve_air_temperature_setpoint_load_hits_target():
    control = SensibleLoadControlInput(
        target_type="air_temperature",
        setpoint_temperature_c=20.0,
        convective_fraction=1.0,
        radiative_fraction=0.0,
        minimum_sensible_load_w=-1000.0,
        maximum_sensible_load_w=1000.0,
    )
    result = solve_sensible_load_for_setpoint_c(_simple_surfaces(), _simple_air(), control)
    assert result.limit_status == "unconstrained"
    assert result.applied_sensible_load_w == pytest.approx(500.0)
    assert result.final_target_temperature_c == pytest.approx(20.0)
    assert result.final_solution["temperature_by_label"]["theta_int_a_c"] == pytest.approx(20.0)


def test_solve_operative_temperature_setpoint_uses_explicit_air_fraction():
    surfaces = [
        InternalSurfaceBalanceInput(1, 8.0, 2.0, 1.0, -20.0),
        InternalSurfaceBalanceInput(2, 12.0, 2.5, 1.5, -25.0),
    ]
    air = AirBalanceInput(known_heat_flow_to_air_w=700.0, additional_air_temperature_coefficient_w_k=-80.0)
    control = SensibleLoadControlInput(
        target_type="operative_temperature",
        setpoint_temperature_c=21.0,
        convective_fraction=0.8,
        radiative_fraction=0.2,
        operative_air_fraction=0.5,
    )
    result = solve_sensible_load_for_setpoint_c(surfaces, air, control)
    assert result.final_target_temperature_c == pytest.approx(21.0)
    assert math.isfinite(result.target_temperature_response_per_w_k_w)


def test_load_limits_are_reported_explicitly():
    control = SensibleLoadControlInput("air_temperature", 20.0, 1.0, 0.0, maximum_sensible_load_w=100.0)
    result = solve_sensible_load_for_setpoint_c(_simple_surfaces(), _simple_air(), control)
    assert result.limit_status == "clipped_to_maximum"
    assert result.applied_sensible_load_w == pytest.approx(100.0)
    assert result.final_target_temperature_c < 20.0


def test_invalid_control_split_raises():
    with pytest.raises(ValueError):
        apply_sensible_load_to_surface_air_inputs_c(
            _simple_surfaces(),
            AirBalanceInput(),
            SensibleLoadControlInput("air_temperature", 20.0, 0.6, 0.6),
            10.0,
        )


def test_build_surface_air_system_with_load_control_returns_final_system():
    control = SensibleLoadControlInput("air_temperature", 20.0, 1.0, 0.0)
    result = build_surface_air_system_with_load_control_c(_simple_surfaces(), _simple_air(), control)
    assert result.load_control.final_target_temperature_c == pytest.approx(20.0)
    assert result.surface_air_result.solution is not None
    assert max(abs(value) for value in result.surface_air_result.solution.residuals) < 1.0e-9


def test_result_serialization_contains_load_and_solution():
    control = SensibleLoadControlInput("air_temperature", 20.0, 1.0, 0.0)
    application = apply_sensible_load_to_surface_air_inputs_c(_simple_surfaces(), AirBalanceInput(), control, 25.0)
    application_payload = sensible_load_application_result_to_dict(application)
    assert application_payload["sensible_load_w"] == pytest.approx(25.0)
    result = solve_sensible_load_for_setpoint_c(_simple_surfaces(), _simple_air(), control)
    payload = sensible_load_control_result_to_dict(result)
    assert payload["applied_sensible_load_w"] == pytest.approx(500.0)
    build_payload = surface_air_load_control_build_result_to_dict(
        build_surface_air_system_with_load_control_c(_simple_surfaces(), _simple_air(), control)
    )
    assert "surface_air_result" in build_payload
    assert "final_solution" in build_payload["load_control"]
