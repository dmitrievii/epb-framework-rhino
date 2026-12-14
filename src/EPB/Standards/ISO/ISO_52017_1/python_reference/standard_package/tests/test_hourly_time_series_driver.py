import pytest

from standard_core.coefficient_builder import AirBalanceInput, InternalSurfaceBalanceInput
from standard_core.hourly_driver import (
    AirNodeCapacityInput,
    HourlyLoadControlTimeSeriesInput,
    HourlyLoadControlTimeStepInput,
    apply_backward_euler_air_capacity_to_air_balance_input_c,
    hourly_time_series_result_to_dict,
    run_hourly_load_control_time_series_c,
)
from standard_core.load_control import SensibleLoadControlInput


def _surface():
    return [InternalSurfaceBalanceInput(1, 10.0, 2.0, 1.0, -20.0)]


def _air(known=500.0):
    return AirBalanceInput(known_heat_flow_to_air_w=known, additional_air_temperature_coefficient_w_k=-50.0)


def _control(setpoint=20.0):
    return SensibleLoadControlInput("air_temperature", setpoint, 1.0, 0.0)


def test_backward_euler_air_capacity_augments_air_balance_terms():
    capacity = AirNodeCapacityInput(1000.0, 1.2, 30.0)
    augmented = apply_backward_euler_air_capacity_to_air_balance_input_c(AirBalanceInput(), capacity, 3600.0, 20.0)
    assert augmented.additional_air_temperature_coefficient_w_k == pytest.approx(-10.0)
    assert augmented.known_heat_flow_to_air_w == pytest.approx(200.0)


def test_hourly_driver_separates_initialization_and_actual_steps():
    steps = [
        HourlyLoadControlTimeStepInput(0, "warmup", _surface(), _air(480.0), _control(20.0), role="initialization"),
        HourlyLoadControlTimeStepInput(1, "actual", _surface(), _air(500.0), _control(21.0)),
    ]
    series = HourlyLoadControlTimeSeriesInput(
        time_interval_s=3600.0,
        time_steps=steps,
        initialization_step_count=1,
        previous_state_mode="carry_forward_solution",
        initial_air_temperature_c=19.0,
        air_node_capacity=AirNodeCapacityInput(1000.0, 1.2, 30.0),
    )
    result = run_hourly_load_control_time_series_c(series)
    assert result.status == "completed_hourly_load_control_time_series"
    assert len(result.initialization_step_results) == 1
    assert len(result.actual_time_step_results) == 1
    assert result.actual_time_step_results[0].calculated_air_temperature_c == pytest.approx(21.0)
    assert result.actual_time_step_results[0].previous_air_temperature_c == pytest.approx(20.0)


def test_explicit_previous_state_mode_requires_per_step_temperature():
    step = HourlyLoadControlTimeStepInput(0, "actual", _surface(), _air(), _control())
    series = HourlyLoadControlTimeSeriesInput(
        time_interval_s=3600.0,
        time_steps=[step],
        previous_state_mode="explicit_per_step",
        air_node_capacity=AirNodeCapacityInput(1000.0, 1.2, 30.0),
    )
    with pytest.raises(ValueError):
        run_hourly_load_control_time_series_c(series)


def test_hourly_driver_serialization_contains_step_payloads():
    step = HourlyLoadControlTimeStepInput(0, "actual", _surface(), _air(), _control())
    result = run_hourly_load_control_time_series_c(HourlyLoadControlTimeSeriesInput(3600.0, [step]))
    payload = hourly_time_series_result_to_dict(result)
    assert payload["actual_step_count"] == 1
    assert payload["initialization_step_count"] == 0
    assert payload["actual_time_step_results"][0]["calculated_air_temperature_c"] == pytest.approx(20.0)
    assert "load_control" in payload["actual_time_step_results"][0]["build_result"]
