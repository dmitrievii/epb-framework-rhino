from pathlib import Path

from standard_core.best600_v300_full_time_loop_execution import (
    compare_best600_v300_package_time_loop_to_cached_excel_v0_80,
    execute_best600_v300_package_time_loop_v0_80,
    extract_best600_v300_9504_hour_input_vectors_v0_80,
    load_best600_v300_full_time_loop_execution_metadata_v0_80,
    summarize_best600_v300_full_time_loop_execution_v0_80,
    write_best600_v300_full_time_loop_execution_report_files,
)


def test_load_best600_v300_metadata_has_expected_version_and_source() -> None:
    data = load_best600_v300_full_time_loop_execution_metadata_v0_80()
    assert data["package_version"].startswith("v0.80")
    assert data["workbook_source"]["case_id"] == "BESTEST600"
    assert data["claims"]["package_time_loop_executed"] is True
    assert data["claims"]["excel_vba_macro_reexecuted"] is False
    assert data["claims"]["code_txt_used_for_validation"] is False


def test_best600_v300_extracted_vectors_are_full_9504_hours() -> None:
    vectors = extract_best600_v300_9504_hour_input_vectors_v0_80()
    assert len(vectors["external_air_temperature_c"]) == 9504
    assert len(vectors["ventilation_heat_transfer_w_k"]) == 9504
    assert len(vectors["element_incident_solar_w_m2"]) == 7
    assert all(len(series) == 9504 for series in vectors["element_incident_solar_w_m2"].values())


def test_best600_v300_execute_time_loop_reproduces_annual_energy_targets() -> None:
    result = execute_best600_v300_package_time_loop_v0_80()
    assert result["macro_hours_executed"] == 9504
    assert abs(result["annual"]["heating_kwh"] - 5384.667145430414) < 0.01
    assert abs(result["annual"]["cooling_kwh"] - 8041.145969271346) < 0.01


def test_best600_v300_comparison_to_cached_output_t_passes_internal_tolerance() -> None:
    comparison = compare_best600_v300_package_time_loop_to_cached_excel_v0_80()
    assert comparison["pass_fail"]["passed"] is True
    assert comparison["hourly_comparison"]["max_absolute_signed_load_difference_w"] < 0.1
    assert comparison["hourly_comparison"]["max_absolute_operative_temperature_difference_k"] < 1e-4


def test_best600_v300_summary_and_report_writer(tmp_path: Path) -> None:
    summary = summarize_best600_v300_full_time_loop_execution_v0_80()
    assert summary["claims"]["output_t_equivalent_series_generated"] is True
    paths = write_best600_v300_full_time_loop_execution_report_files(summary, tmp_path, "best600_v080_test")
    assert Path(paths["json"]).exists()
    assert Path(paths["markdown"]).exists()
