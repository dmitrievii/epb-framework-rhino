from pathlib import Path

from standard_core.best940_v293_full_time_loop_execution import (
    compare_best940_v293_package_time_loop_to_cached_excel_v0_76,
    execute_best940_v293_package_time_loop_v0_76,
    extract_best940_v293_9504_hour_input_vectors_v0_76,
    load_best940_v293_full_time_loop_execution_metadata_v0_76,
    summarize_best940_v293_full_time_loop_execution_v0_76,
    write_best940_v293_full_time_loop_execution_report_files,
)


def test_load_metadata_has_expected_version_and_source():
    data = load_best940_v293_full_time_loop_execution_metadata_v0_76()
    assert data["package_version"].startswith("v0.76")
    assert data["workbook_source"]["case_id"] == "BESTEST940"
    assert data["claims"]["package_time_loop_executed"] is True
    assert data["claims"]["excel_vba_macro_reexecuted"] is False


def test_extracted_vectors_are_full_9504_hours():
    vectors = extract_best940_v293_9504_hour_input_vectors_v0_76()
    assert len(vectors["external_air_temperature_c"]) == 9504
    assert len(vectors["ventilation_heat_transfer_w_k"]) == 9504
    assert len(vectors["element_incident_solar_w_m2"]) == 7
    assert all(len(series) == 9504 for series in vectors["element_incident_solar_w_m2"].values())


def test_execute_time_loop_reproduces_annual_energy_targets():
    result = execute_best940_v293_package_time_loop_v0_76()
    assert result["macro_hours_executed"] == 9504
    assert abs(result["annual"]["heating_kwh"] - 1289.1894698920553) < 0.01
    assert abs(result["annual"]["cooling_kwh"] - 3216.7755731418215) < 0.01


def test_comparison_to_cached_output_t_passes_internal_tolerance():
    comparison = compare_best940_v293_package_time_loop_to_cached_excel_v0_76()
    assert comparison["pass_fail"]["passed"] is True
    assert comparison["hourly_comparison"]["max_absolute_signed_load_difference_w"] < 0.1
    assert comparison["hourly_comparison"]["max_absolute_operative_temperature_difference_k"] < 1e-4


def test_summary_and_report_writer(tmp_path: Path):
    summary = summarize_best940_v293_full_time_loop_execution_v0_76()
    assert summary["claims"]["output_t_equivalent_series_generated"] is True
    paths = write_best940_v293_full_time_loop_execution_report_files(summary, tmp_path, "best940_v076_test")
    assert Path(paths["json"]).exists()
    assert Path(paths["markdown"]).exists()
