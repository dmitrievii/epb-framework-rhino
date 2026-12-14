from __future__ import annotations

import math

from standard_core.best940_v293_neutral_input_extraction import (
    aggregate_hourly_signed_loads_by_month_v0_74,
    assess_best940_v293_package_thermal_solver_gate_v0_74,
    build_best940_v293_neutral_case_schema_v0_74,
    compare_package_postprocessing_to_cached_output_m_v0_74,
    load_best940_v293_neutral_input_extraction_metadata_v0_74,
    summarize_best940_v293_neutral_input_extraction_v0_74,
    write_best940_v293_neutral_input_extraction_report_files,
)


def test_v074_metadata_loads_specific_best940_workbook() -> None:
    data = load_best940_v293_neutral_input_extraction_metadata_v0_74()
    assert data["workbook_source"]["file_name"] == "Demo_ISO_52016-1_v2.93_BEST940_2025-08-12.xlsm"
    assert data["claims"]["code_txt_used_for_validation"] is False


def test_v074_neutral_schema_extracts_active_best940_elements() -> None:
    schema = build_best940_v293_neutral_case_schema_v0_74()
    assert schema["zone"]["useful_floor_area_m2"] == 48.0
    assert schema["input_profile_summary"]["internal_gain_w_m2_average"] == 4.166666666666667
    assert len(schema["elements"]) == 7
    assert schema["elements"][2]["name"] == "window S"
    assert schema["elements"][2]["g_value"] == 0.71


def test_aggregate_hourly_signed_loads_by_month_v074() -> None:
    result = aggregate_hourly_signed_loads_by_month_v0_74([1, 1, 2], [1000.0, -500.0, 2000.0])
    assert result["monthly_heating_kwh"][0] == 1.0
    assert result["monthly_cooling_kwh"][0] == 0.5
    assert result["monthly_heating_kwh"][1] == 2.0
    assert result["monthly_hour_counts"][:2] == [2, 1]


def test_v074_cached_output_t_postprocessing_matches_output_m() -> None:
    comparison = compare_package_postprocessing_to_cached_output_m_v0_74()
    assert comparison["status"] == "passed_cached_hourly_to_monthly_postprocessing_check"
    assert comparison["monthly_hour_counts"] == [744, 672, 744, 720, 744, 720, 744, 744, 720, 744, 720, 744]
    assert math.isclose(comparison["package_annual_heating_kwh"], 1289.1894698920553, abs_tol=1e-9)
    assert comparison["max_abs_monthly_heating_difference_kwh"] < 1e-9
    assert comparison["max_abs_monthly_cooling_difference_kwh"] < 1e-9


def test_v074_full_thermal_solver_gate_blocks_overclaim() -> None:
    gate = assess_best940_v293_package_thermal_solver_gate_v0_74()
    assert gate["status"] == "blocked_not_executed_in_v0_74"
    assert gate["package_solver_outputs_available"] is False
    assert gate["postprocessing_compared_to_excel"] is True
    assert gate["final_clause_7_2_validation_claimed"] is False


def test_v074_summary_and_report_writer(tmp_path) -> None:
    summary = summarize_best940_v293_neutral_input_extraction_v0_74()
    assert summary["postprocessing_comparison"]["status"] == "passed_cached_hourly_to_monthly_postprocessing_check"
    paths = write_best940_v293_neutral_input_extraction_report_files(summary, tmp_path, "best940_v074")
    assert set(paths) == {"json", "markdown"}
    assert "BESTEST940" in (tmp_path / "best940_v074.md").read_text(encoding="utf-8")
