import pytest
from pathlib import Path

from standard_core.runner_support import run_case_file

ROOT = Path(__file__).resolve().parents[1]


def test_run_case_file_writes_outputs():
    result = run_case_file(ROOT / 'examples' / 'minimal_case_example.json', ROOT)
    assert result.status == 'completed_bestest_external_model_output_adapter_demo'
    assert result.outputs['adapter_status'] == 'external_reference_required'
    assert result.outputs['loaded_model_output_count'] == 2
    assert result.outputs['missing_model_output_target_ids'] == ['annual_sensible_heating_load', 'annual_sensible_cooling_load']
    assert result.outputs['validation_result']['pass_fail'] == 'external_reference_required'
    assert Path(result.report_files['case_outputs_json']).exists()
    assert Path(result.report_files['case_report_md']).exists()


def test_supplementary_bestest_validation_interface_case_still_runs():
    result = run_case_file(ROOT / 'examples' / 'bestest_validation_interface_example.json', ROOT)
    assert result.status == 'completed_bestest_validation_interface_demo'
    assert result.outputs['validation_interface_status'] == 'external_reference_required'
    assert result.outputs['validation_cases_total'] == 1
    assert result.outputs['validation_cases_external_reference_required'] == 1
    assert result.outputs['validation_cases'][0]['pass_fail'] == 'external_reference_required'


def test_supplementary_bestest_case_template_external_data_adapter_case_still_runs():
    result = run_case_file(ROOT / 'examples' / 'bestest_case_template_external_data_adapter_example.json', ROOT)
    assert result.status == 'completed_bestest_case_template_external_data_adapter_demo'
    assert result.outputs['adapter_status'] == 'external_reference_required'
    assert result.outputs['loaded_reference_target_count'] == 2
    assert result.outputs['missing_reference_target_ids'] == ['annual_sensible_heating_load', 'annual_sensible_cooling_load']


def test_supplementary_latent_moisture_time_series_case_still_runs():
    result = run_case_file(ROOT / 'examples' / 'latent_moisture_time_series_driver_example.json', ROOT)
    assert result.status == 'completed_latent_moisture_time_series_driver_demo'
    assert result.outputs['actual_step_count'] == 2
    assert result.outputs['initialization_step_count'] == 1
    assert len(result.outputs['actual_moisture_loads_kg_s']) == 2
    assert len(result.outputs['actual_latent_loads_w']) == 2
    assert result.outputs['time_series']['actual_time_step_results'][0]['calculated_internal_moisture_content_kg_kg'] == pytest.approx(0.010)
    assert result.outputs['actual_humidification_mass_kg'] >= 0.0
    assert result.outputs['reported_humidification_latent_energy_kwh'] >= 0.0


def test_supplementary_load_control_setpoint_case_still_runs():
    result = run_case_file(ROOT / 'examples' / 'surface_air_load_control_setpoint_solver_example.json', ROOT)
    assert result.status == 'completed_surface_air_load_control_setpoint_solver_demo'
    assert result.outputs['unknown_labels'] == ['theta_is_1_c', 'theta_int_a_c']
    assert result.outputs['temperature_by_label']['theta_int_a_c'] == pytest.approx(20.0)
    assert result.outputs['load_control']['applied_sensible_load_w'] == pytest.approx(500.0)
    assert result.outputs['load_control']['final_target_temperature_c'] == pytest.approx(20.0)
    assert result.outputs['max_abs_residual'] < 1e-10


def test_supplementary_calculation_procedure_case_still_runs():
    result = run_case_file(ROOT / 'examples' / 'calculation_procedure_scaffold_example.json', ROOT)
    assert result.status == 'completed_calculation_procedure_scaffold'
    assert result.outputs['initialization_strategy'] == 'short_cycle_repetition_used'
    assert result.outputs['boundary_condition_status'] == 'supported_scaffold'
    assert result.outputs['actual_time_step_results'][0]['operative_temperature_c'] == 20.5


def test_supplementary_global_balance_case_still_runs():
    result = run_case_file(ROOT / 'examples' / 'global_balance_assembly_example.json', ROOT)
    assert result.status == 'completed_global_balance_assembly_demo'
    assert result.outputs['temperatures_c'] == pytest.approx([20.0, 20.0, 20.0])
    assert result.outputs['max_abs_residual'] < 1e-12


def test_supplementary_surface_air_coefficient_builder_case_still_runs():
    result = run_case_file(ROOT / 'examples' / 'surface_air_coefficient_builder_example.json', ROOT)
    assert result.status == 'completed_surface_air_coefficient_builder_demo'
    assert result.outputs['unknown_labels'] == ['theta_is_1_c', 'theta_is_2_c', 'theta_int_a_c']
    assert result.outputs['temperatures_c'] == pytest.approx([21.0, 22.0, 20.0])
    assert result.outputs['max_abs_residual'] < 1e-12


def test_supplementary_transient_conduction_builder_case_still_runs():
    result = run_case_file(ROOT / 'examples' / 'surface_air_transient_conduction_builder_example.json', ROOT)
    assert result.status == 'completed_surface_air_transient_conduction_builder_demo'
    assert result.outputs['temperatures_c'] == pytest.approx([20.0, 20.0])
    assert '1' in result.outputs['conduction_operators']


def test_supplementary_external_boundary_builder_case_still_runs():
    result = run_case_file(ROOT / 'examples' / 'surface_air_external_boundary_builder_example.json', ROOT)
    assert result.status == 'completed_surface_air_external_boundary_builder_demo'
    assert result.outputs['unknown_labels'] == ['theta_is_1_c', 'theta_int_a_c']
    assert result.outputs['temperatures_c'] == pytest.approx([20.0, 20.0])
    assert '1' in result.outputs['external_boundary_operators']


def test_supplementary_internal_longwave_builder_case_still_runs():
    result = run_case_file(ROOT / 'examples' / 'surface_air_internal_longwave_radiosity_builder_example.json', ROOT)
    assert result.status == 'completed_surface_air_internal_longwave_radiosity_builder_demo'
    assert result.outputs['unknown_labels'] == ['theta_is_1_c', 'theta_is_2_c', 'theta_int_a_c']
    assert result.outputs['temperatures_c'] == pytest.approx([20.0, 20.0, 20.0])
    assert result.outputs['max_abs_residual'] < 1e-10
    assert 'coefficient_matrix_w_m2k' in result.outputs['longwave_linearization']


def test_supplementary_internal_shortwave_builder_case_still_runs():
    result = run_case_file(ROOT / 'examples' / 'surface_air_internal_shortwave_distribution_builder_example.json', ROOT)
    assert result.status == 'completed_surface_air_internal_shortwave_distribution_builder_demo'
    assert result.outputs['unknown_labels'] == ['theta_is_1_c', 'theta_is_2_c', 'theta_int_a_c']
    assert result.outputs['temperatures_c'] == pytest.approx([23.2, 23.2, 23.3333333333])
    assert result.outputs['max_abs_residual'] < 1e-10
    assert result.outputs['shortwave_distribution']['solar_to_air_heat_flow_w'] == pytest.approx(8.0)


def test_supplementary_derived_air_balance_terms_case_still_runs():
    result = run_case_file(ROOT / 'examples' / 'surface_air_derived_air_balance_terms_builder_example.json', ROOT)
    assert result.status == 'completed_surface_air_derived_air_balance_terms_builder_demo'
    assert result.outputs['unknown_labels'] == ['theta_is_1_c', 'theta_is_2_c', 'theta_int_a_c']
    assert result.outputs['temperatures_c'] == pytest.approx([20.0, 20.0, 20.0])
    assert result.outputs['derived_air_terms']['known_heat_flow_to_air_w'] == pytest.approx(980.0)
    assert result.outputs['derived_air_terms']['additional_air_temperature_coefficient_w_k'] == pytest.approx(-49.0)


def test_supplementary_hourly_time_series_driver_case_still_runs():
    result = run_case_file(ROOT / 'examples' / 'hourly_load_control_time_series_driver_example.json', ROOT)
    assert result.status == 'completed_hourly_load_control_time_series_driver_demo'
    assert result.outputs['actual_step_count'] == 2
    assert result.outputs['initialization_step_count'] == 1


def test_supplementary_hourly_aggregation_report_case_still_runs():
    result = run_case_file(ROOT / 'examples' / 'hourly_load_control_aggregation_report_example.json', ROOT)
    assert result.status == 'completed_hourly_load_control_aggregation_report_demo'
    assert result.outputs['actual_step_count'] == 2
    assert result.outputs['initialization_step_count'] == 1
    assert result.outputs['actual_heating_energy_kwh'] == pytest.approx(1.1225)
