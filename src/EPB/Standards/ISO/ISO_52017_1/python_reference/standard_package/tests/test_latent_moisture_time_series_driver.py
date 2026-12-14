from standard_core.latent_moisture_driver import (
    LatentMoistureAggregationResult,
    LatentMoistureTimeSeriesInput,
    LatentMoistureTimeStepInput,
    MoistureAirStorageInput,
    aggregate_latent_moisture_time_series_c,
    aggregate_moisture_loads_c,
    latent_load_from_moisture_load_w,
    latent_moisture_aggregation_result_to_dict,
    latent_moisture_report_markdown_c,
    latent_moisture_time_series_result_to_dict,
    moisture_load_aggregation_result_to_dict,
    run_latent_moisture_time_series_c,
    solve_internal_moisture_content_from_prescribed_load_c,
    solve_moisture_load_for_setpoint_c,
)


def _storage():
    return MoistureAirStorageInput(dry_air_density_kg_m3=1.2, internal_air_volume_m3=100.0)


def test_setpoint_moisture_load_balances_formula_34():
    load = solve_moisture_load_for_setpoint_c(
        _storage(),
        3600.0,
        previous_internal_moisture_content_kg_kg=0.010,
        target_internal_moisture_content_kg_kg=0.010,
        volume_air_flow_rate_m3_s=0.1,
        supply_moisture_content_kg_kg=0.008,
        internal_moisture_production_kg_s=0.00001,
        moisture_absorption_kg_s=0.0,
    )
    assert round(load, 8) == 0.00023


def test_prescribed_load_solves_current_moisture_content():
    x = solve_internal_moisture_content_from_prescribed_load_c(
        _storage(),
        3600.0,
        previous_internal_moisture_content_kg_kg=0.010,
        volume_air_flow_rate_m3_s=0.0,
        supply_moisture_content_kg_kg=0.008,
        internal_moisture_production_kg_s=0.0,
        moisture_absorption_kg_s=0.0,
        prescribed_moisture_load_kg_s=0.0,
    )
    assert x == 0.010


def test_latent_load_sign_convention():
    assert latent_load_from_moisture_load_w(0.001, 2466000.0) == 2466.0
    assert latent_load_from_moisture_load_w(-0.001, 2466000.0) == -2466.0


def test_time_series_driver_separates_initialization_and_actual_steps():
    steps = [
        LatentMoistureTimeStepInput(0, "warmup", 0.1, 0.008, 0.00001, 0.0, "setpoint_moisture_content", target_internal_moisture_content_kg_kg=0.010, role="initialization"),
        LatentMoistureTimeStepInput(1, "actual", 0.1, 0.0085, 0.000012, 0.0, "setpoint_moisture_content", target_internal_moisture_content_kg_kg=0.010),
    ]
    result = run_latent_moisture_time_series_c(
        LatentMoistureTimeSeriesInput(3600.0, _storage(), steps, initial_internal_moisture_content_kg_kg=0.010)
    )
    assert result.status == "completed_latent_moisture_time_series"
    assert len(result.initialization_step_results) == 1
    assert len(result.actual_time_step_results) == 1
    assert abs(result.actual_time_step_results[0].moisture_balance_residual_kg_s) < 1e-12
    assert result.actual_time_step_results[0].moisture_load_status == "humidification"


def test_explicit_previous_state_mode_uses_per_step_values():
    step = LatentMoistureTimeStepInput(
        0,
        "actual",
        0.0,
        0.008,
        0.0,
        0.0,
        "prescribed_moisture_load",
        prescribed_moisture_load_kg_s=0.0,
        previous_internal_moisture_content_kg_kg=0.009,
    )
    result = run_latent_moisture_time_series_c(
        LatentMoistureTimeSeriesInput(3600.0, _storage(), [step], previous_state_mode="explicit_per_step")
    )
    assert result.actual_time_step_results[0].calculated_internal_moisture_content_kg_kg == 0.009


def test_moisture_load_aggregation_splits_humidification_and_dehumidification():
    result = aggregate_moisture_loads_c([0.001, -0.0005, 0.0], 3600.0, 2466000.0)
    assert result.step_count == 3
    assert result.humidification_mass_kg == 3.6
    assert result.dehumidification_mass_kg == 1.8
    assert round(result.signed_latent_energy_kwh, 3) == round((1.8 * 2466000.0 / 3600000.0), 3)


def test_latent_time_series_aggregation_excludes_initialization_by_default():
    steps = [
        LatentMoistureTimeStepInput(0, "warmup", 0.1, 0.008, 0.0, 0.0, "setpoint_moisture_content", target_internal_moisture_content_kg_kg=0.010, role="initialization"),
        LatentMoistureTimeStepInput(1, "actual", 0.1, 0.011, 0.0, 0.0, "setpoint_moisture_content", target_internal_moisture_content_kg_kg=0.010),
    ]
    series = run_latent_moisture_time_series_c(
        LatentMoistureTimeSeriesInput(3600.0, _storage(), steps, initial_internal_moisture_content_kg_kg=0.010)
    )
    aggregation = aggregate_latent_moisture_time_series_c(series)
    assert aggregation.initialization_step_count == 1
    assert aggregation.actual_step_count == 1
    assert aggregation.reported_totals.step_count == 1
    assert aggregation.actual_period.peak_dehumidification_load_kg_s < 0.0


def test_latent_time_series_serialization_contains_units():
    step = LatentMoistureTimeStepInput(0, "actual", 0.1, 0.008, 0.0, 0.0, "setpoint_moisture_content", target_internal_moisture_content_kg_kg=0.010)
    series = run_latent_moisture_time_series_c(
        LatentMoistureTimeSeriesInput(3600.0, _storage(), [step], initial_internal_moisture_content_kg_kg=0.010)
    )
    series_payload = latent_moisture_time_series_result_to_dict(series)
    aggregation = aggregate_latent_moisture_time_series_c(series)
    aggregation_payload = latent_moisture_aggregation_result_to_dict(aggregation)
    single_payload = moisture_load_aggregation_result_to_dict(aggregation.actual_period)
    assert series_payload["units"]["moisture_load"] == "kg/s"
    assert aggregation_payload["actual_step_count"] == 1
    assert single_payload["units"]["latent_energy"] == "kWh"


def test_latent_moisture_markdown_report_contains_key_values():
    step = LatentMoistureTimeStepInput(0, "actual", 0.1, 0.008, 0.0, 0.0, "setpoint_moisture_content", target_internal_moisture_content_kg_kg=0.010)
    series = run_latent_moisture_time_series_c(
        LatentMoistureTimeSeriesInput(3600.0, _storage(), [step], initial_internal_moisture_content_kg_kg=0.010)
    )
    report = latent_moisture_report_markdown_c("case", series, aggregate_latent_moisture_time_series_c(series))
    assert "# Latent moisture report" in report
    assert "Formula (33)" in report
