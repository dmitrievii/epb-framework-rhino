import pytest

from standard_core.time_aggregation import (
    aggregate_hourly_outputs,
    count_hours_by_period,
    validate_hourly_timestamp_sequence,
    validate_hourly_time_step,
)
from standard_core.classification import classify_adaptive_element_model


def test_validate_hourly_time_step_accepts_one_hour():
    assert validate_hourly_time_step(1.0) is True


def test_validate_hourly_time_step_rejects_half_hour():
    with pytest.raises(ValueError):
        validate_hourly_time_step(0.5)


def test_validate_hourly_timestamp_sequence_detects_gap():
    with pytest.raises(ValueError):
        validate_hourly_timestamp_sequence([
            "2023-01-01T00:00:00",
            "2023-01-01T02:00:00",
        ])


def test_aggregate_hourly_outputs_monthly_total():
    timestamps = [
        "2023-01-31T22:00:00",
        "2023-01-31T23:00:00",
        "2023-02-01T00:00:00",
    ]
    values = [1.0, 2.0, 4.0]
    assert aggregate_hourly_outputs(timestamps, values, "monthly", "total") == {
        "2023-01": 3.0,
        "2023-02": 4.0,
    }


def test_aggregate_hourly_outputs_signed_mean_allowed():
    timestamps = ["2023-01-01T00:00:00", "2023-01-01T01:00:00"]
    assert aggregate_hourly_outputs(timestamps, [-2.0, 4.0], "daily", "mean") == {"2023-01-01": 1.0}


def test_aggregate_hourly_outputs_rejects_negative_when_forbidden():
    timestamps = ["2023-01-01T00:00:00", "2023-01-01T01:00:00"]
    with pytest.raises(ValueError):
        aggregate_hourly_outputs(timestamps, [-2.0, 4.0], "daily", "total", allow_negative_values=False)


def test_count_hours_by_period_monthly():
    timestamps = [
        "2023-01-31T22:00:00",
        "2023-01-31T23:00:00",
        "2023-02-01T00:00:00",
    ]
    assert count_hours_by_period(timestamps, "monthly") == {"2023-01": 2, "2023-02": 1}


def test_classify_adaptive_element_model_simplified():
    result = classify_adaptive_element_model(
        thermal_solar_daylight_properties_precalculated_by_state=True,
        properties_independent_of_environmental_conditions=True,
        thermal_mass_negligible=True,
        secondary_solar_transmission_approximated_as_direct=True,
        number_of_model_nodes=2,
    )
    assert result["model_type"] == "simplified"
    assert result["requires_precalculated_state_properties"] is True


def test_classify_adaptive_element_model_detailed_for_environmental_dependence():
    result = classify_adaptive_element_model(
        thermal_solar_daylight_properties_precalculated_by_state=False,
        properties_independent_of_environmental_conditions=False,
        thermal_mass_negligible=True,
        secondary_solar_transmission_approximated_as_direct=True,
        number_of_model_nodes=2,
        properties_depend_on_environmental_conditions=True,
    )
    assert result["model_type"] == "detailed"
    assert "properties_depend_on_environmental_conditions" in result["reason_codes"]


def test_classify_adaptive_element_model_detailed_for_more_than_two_nodes():
    result = classify_adaptive_element_model(
        thermal_solar_daylight_properties_precalculated_by_state=True,
        properties_independent_of_environmental_conditions=True,
        thermal_mass_negligible=True,
        secondary_solar_transmission_approximated_as_direct=True,
        number_of_model_nodes=3,
    )
    assert result["model_type"] == "detailed"
    assert "number_of_model_nodes_greater_than_two" in result["reason_codes"]


def test_classify_adaptive_element_model_rejects_zero_nodes():
    with pytest.raises(ValueError):
        classify_adaptive_element_model(
            thermal_solar_daylight_properties_precalculated_by_state=True,
            properties_independent_of_environmental_conditions=True,
            thermal_mass_negligible=True,
            secondary_solar_transmission_approximated_as_direct=True,
            number_of_model_nodes=0,
        )
