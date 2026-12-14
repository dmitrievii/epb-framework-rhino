import pytest

from standard_core.time_series_aggregation import (
    HourlyLoadControlAggregationResult,
    aggregate_hourly_load_control_time_series_c,
    aggregate_sensible_heat_flows_c,
    heat_flow_aggregation_result_to_dict,
    hourly_load_control_aggregation_result_to_dict,
    time_series_aggregation_report_markdown_c,
)
from standard_core.coefficient_builder import AirBalanceInput, InternalSurfaceBalanceInput
from standard_core.load_control import SensibleLoadControlInput
from standard_core.hourly_driver import (
    HourlyLoadControlTimeSeriesInput,
    HourlyLoadControlTimeStepInput,
    run_hourly_load_control_time_series_c,
)


def test_aggregate_sensible_heat_flows_splits_heating_and_cooling_energy():
    result = aggregate_sensible_heat_flows_c([1000.0, -500.0, 0.0], 3600.0)
    assert result.step_count == 3
    assert result.heating_energy_kwh == pytest.approx(1.0)
    assert result.cooling_energy_kwh == pytest.approx(0.5)
    assert result.signed_energy_kwh == pytest.approx(0.5)
    assert result.peak_heating_load_w == pytest.approx(1000.0)
    assert result.peak_cooling_load_w == pytest.approx(-500.0)
    assert result.peak_cooling_load_magnitude_w == pytest.approx(500.0)


def test_aggregate_sensible_heat_flows_rejects_invalid_interval():
    with pytest.raises(ValueError):
        aggregate_sensible_heat_flows_c([100.0], 0.0)
    with pytest.raises(ValueError):
        aggregate_sensible_heat_flows_c([100.0], 7200.0)


def _sample_series_result():
    surfaces = [InternalSurfaceBalanceInput(1, 10.0, 2.0, 1.0, -20.0)]
    control = SensibleLoadControlInput('air_temperature', 20.0, 1.0, 0.0)
    init = HourlyLoadControlTimeStepInput(
        0,
        'init',
        surfaces,
        AirBalanceInput(known_heat_flow_to_air_w=400.0, additional_air_temperature_coefficient_w_k=-50.0),
        control,
        role='initialization',
    )
    actual = HourlyLoadControlTimeStepInput(
        1,
        'actual',
        surfaces,
        AirBalanceInput(known_heat_flow_to_air_w=500.0, additional_air_temperature_coefficient_w_k=-50.0),
        control,
    )
    return run_hourly_load_control_time_series_c(HourlyLoadControlTimeSeriesInput(3600.0, [init, actual], initialization_step_count=1))


def test_aggregate_hourly_time_series_excludes_initialization_by_default():
    series = _sample_series_result()
    aggregation = aggregate_hourly_load_control_time_series_c(series)
    assert aggregation.initialization_step_count == 1
    assert aggregation.actual_step_count == 1
    assert aggregation.excluded_initialization_step_count == 1
    assert aggregation.reported_totals.step_count == 1
    assert aggregation.actual_period.heating_energy_kwh == pytest.approx(500.0 / 1000.0)


def test_aggregate_hourly_time_series_can_include_initialization_explicitly():
    series = _sample_series_result()
    aggregation = aggregate_hourly_load_control_time_series_c(series, include_initialization_in_totals=True)
    assert aggregation.excluded_initialization_step_count == 0
    assert aggregation.reported_totals.step_count == 2
    assert aggregation.reported_totals.heating_energy_kwh == pytest.approx(1.1)


def test_aggregation_serialization_contains_units_and_counts():
    result = aggregate_sensible_heat_flows_c([1000.0], 3600.0)
    payload = heat_flow_aggregation_result_to_dict(result)
    assert payload['units']['energy'] == 'kWh'
    assert payload['step_count'] == 1
    aggregate = HourlyLoadControlAggregationResult(
        'completed_hourly_load_control_aggregation',
        False,
        0,
        1,
        1,
        0,
        result,
        result,
        aggregate_sensible_heat_flows_c([], 3600.0),
        [],
    )
    full = hourly_load_control_aggregation_result_to_dict(aggregate)
    assert full['actual_period']['heating_energy_kwh'] == pytest.approx(1.0)


def test_aggregation_markdown_report_contains_key_values():
    result = aggregate_sensible_heat_flows_c([1000.0], 3600.0)
    aggregate = HourlyLoadControlAggregationResult(
        'completed_hourly_load_control_aggregation',
        False,
        0,
        1,
        1,
        0,
        result,
        result,
        aggregate_sensible_heat_flows_c([], 3600.0),
        ['test note'],
    )
    report = time_series_aggregation_report_markdown_c('case', aggregate)
    assert '# Time-series aggregation report' in report
    assert 'Heating energy' in report
    assert 'test note' in report
