from __future__ import annotations

from standard_core.best940_v293_full_solver_binding import (
    build_best940_v293_hourly_solver_binding_manifest_v0_75,
    build_best940_v293_package_solver_input_contract_v0_75,
    compare_best940_v293_package_solver_status_to_cached_excel_v0_75,
    load_best940_v293_full_solver_binding_metadata_v0_75,
    summarize_best940_v293_full_solver_binding_v0_75,
    validate_best940_v293_solver_binding_completeness_v0_75,
    write_best940_v293_full_solver_binding_report_files,
)


def test_v075_metadata_uses_best940_workbook_and_ignores_code_txt() -> None:
    data = load_best940_v293_full_solver_binding_metadata_v0_75()
    assert data["workbook_source"]["file_name"] == "Demo_ISO_52016-1_v2.93_BEST940_2025-08-12.xlsm"
    assert data["validation_source_policy"]["code_txt_used_for_validation"] is False
    assert data["validation_source_policy"]["single_xlsm_used_as_primary_validation_source"] is True


def test_v075_solver_binding_manifest_is_complete_for_interface() -> None:
    manifest = build_best940_v293_hourly_solver_binding_manifest_v0_75()
    assert manifest["status"] == "passed_full_neutral_input_to_package_hourly_solver_interface_binding_check"
    assert len(manifest["sheet_to_solver_mapping"]) >= 8
    assert "hourly_full_matrix_assembly Equation (37) rows (38)-(42)" in manifest["package_hourly_solver_route"]
    assert manifest["binding_coverage"]["active_element_table"] is True
    assert manifest["binding_coverage"]["full_matrix_time_loop_executed"] is False


def test_v075_package_solver_input_contract_retains_v074_values() -> None:
    contract = build_best940_v293_package_solver_input_contract_v0_75()
    assert contract["thermal_zone"]["useful_floor_area_m2"] == 48.0
    assert contract["calculation_period"]["total_rows_in_macro_time_axis"] == 9504
    assert contract["calculation_period"]["initialization_hours"] == 744
    assert len(contract["elements"]) == 7
    assert contract["elements"][2]["g_value"] == 0.71


def test_v075_binding_completeness_passes_but_numeric_run_is_gated() -> None:
    result = validate_best940_v293_solver_binding_completeness_v0_75()
    assert result["binding_status"] == "passed"
    assert result["missing_or_false_checks"] == []
    assert result["ready_for_next_numerical_solver_run"] is False


def test_v075_solver_status_prevents_output_t_overclaim() -> None:
    status = compare_best940_v293_package_solver_status_to_cached_excel_v0_75()
    assert status["status"] == "input_binding_completed_numeric_solver_execution_not_performed"
    assert status["package_solver_outputs_available"] is False
    assert status["output_t_equivalent_compared_to_cached_excel"] is False
    assert status["cached_excel_annual_heating_kwh"] == 1289.1894698920553
    assert status["cached_excel_annual_cooling_kwh"] == 3216.7755731418215


def test_v075_summary_and_report_writer(tmp_path) -> None:
    summary = summarize_best940_v293_full_solver_binding_v0_75()
    assert summary["binding_completeness"]["binding_status"] == "passed"
    paths = write_best940_v293_full_solver_binding_report_files(summary, tmp_path, "best940_v075")
    assert set(paths) == {"json", "markdown"}
    assert "BESTEST940" in (tmp_path / "best940_v075.md").read_text(encoding="utf-8")
