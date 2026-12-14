import pytest

from standard_core.calculation_procedure import (
    ProcedureScaffoldConfig,
    ProcedureTimeStepInput,
    classify_boundary_condition_status,
    classify_initialization_strategy,
    run_calculation_procedure_scaffold,
    run_single_timestep_scaffold,
    validate_time_interval_s,
)


def _step():
    return ProcedureTimeStepInput(
        time_index=0,
        air_fraction=0.5,
        internal_air_temperature_c=20.0,
        surface_temperatures_c=[20.0, 24.0],
        surface_areas_m2=[3.0, 1.0],
        convective_coefficient_w_m2k=3.0,
        surface_temperature_c=22.0,
        adjacent_air_temperature_c=20.0,
        specific_heat_capacity_air_j_kgk=1000.0,
        dry_air_density_kg_m3=1.2,
        volume_air_flow_rate_m3_s=0.1,
        supply_air_temperature_c=15.0,
        latent_heat_of_vaporization_j_kg=2466000.0,
        supply_moisture_content_kg_kg=0.008,
        internal_moisture_content_kg_kg=0.010,
    )


def test_validate_time_interval_accepts_hourly_and_subhourly():
    assert validate_time_interval_s(3600.0) == 3600.0
    assert validate_time_interval_s(900.0) == 900.0
    with pytest.raises(ValueError):
        validate_time_interval_s(7200.0)
    with pytest.raises(ValueError):
        validate_time_interval_s(0.0)


def test_initialization_strategy_is_explicit():
    assert classify_initialization_strategy('short_cycle', 2) == 'short_cycle_repetition_used'
    assert classify_initialization_strategy('annual_cycle', 0) == 'annual_preceding_period_required'
    with pytest.raises(ValueError):
        classify_initialization_strategy('short_cycle', 0)


def test_boundary_condition_classification():
    assert classify_boundary_condition_status('defined_adjacent_temperature') == 'supported_scaffold'
    assert classify_boundary_condition_status('ground_iso13370') == 'external_reference_required'
    assert classify_boundary_condition_status('multi_zone_required') == 'multi_zone_solver_required'
    with pytest.raises(ValueError):
        classify_boundary_condition_status('invented_boundary')


def test_single_timestep_scaffold_calls_equation_kernels():
    result = run_single_timestep_scaffold(_step())
    assert result.phase == 'actual'
    assert result.mean_radiant_temperature_c == 21.0
    assert result.operative_temperature_c == 20.5
    assert result.surface_convective_flux_w_m2 == 6.0
    assert result.sensible_ventilation_heat_flow_w == -600.0
    assert round(result.latent_ventilation_heat_flow_w, 6) == -591.84


def test_procedure_scaffold_separates_initialization_and_actual_results():
    config = ProcedureScaffoldConfig(
        time_interval_s=3600.0,
        calculation_period_type='short_cycle',
        initialization_cycle_repetitions=2,
        boundary_condition_type='defined_adjacent_temperature',
    )
    result = run_calculation_procedure_scaffold(config, [_step()])
    assert result.status == 'completed_calculation_procedure_scaffold'
    assert result.initialization_strategy == 'short_cycle_repetition_used'
    assert result.boundary_condition_status == 'supported_scaffold'
    assert len(result.initialization_time_step_results) == 2
    assert len(result.actual_time_step_results) == 1
    assert result.actual_time_step_results[0]['operative_temperature_c'] == 20.5
