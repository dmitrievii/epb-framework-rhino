from pathlib import Path

from standard_core.best940_v293_single_workbook_validation import (
    build_best940_v293_neutral_schema_route_7_2,
    build_best940_v293_single_workbook_source_register_7_2,
    compare_best940_v293_cached_outputs_to_clause72_reference_7_2,
    extract_best940_v293_cached_reference_outputs_7_2,
    load_best940_v293_single_workbook_metadata_v0_73,
    summarize_best940_v293_single_workbook_validation_v0_73,
    write_best940_v293_single_workbook_validation_report_files,
)


def test_metadata_uses_best940_v293_single_workbook_and_ignores_code_txt():
    metadata = load_best940_v293_single_workbook_metadata_v0_73()
    assert metadata["workbook_source"]["file_name"] == "Demo_ISO_52016-1_v2.93_BEST940_2025-08-12.xlsm"
    assert metadata["workbook_source"]["case_id"] == "BESTEST940"
    assert metadata["claims"]["code_txt_used_for_validation"] is False
    assert metadata["claims"]["single_xlsm_used_as_primary_validation_source"] is True


def test_source_register_has_input_and_output_sheets():
    register = build_best940_v293_single_workbook_source_register_7_2()
    assert register["status"] == "single_xlsm_source_registered_for_input_and_output_validation"
    assert "Method_input" in register["input_sheets"]
    assert "Input_0" in register["input_sheets"]
    assert "Output_t" in register["output_sheets"]
    assert "Output_m" in register["output_sheets"]
    assert register["code_txt_used_for_validation"] is False


def test_cached_outputs_include_annual_monthly_and_january_4_loads():
    outputs = extract_best940_v293_cached_reference_outputs_7_2()
    assert round(outputs["annual_heating_kwh"], 3) == 1289.189
    assert round(outputs["annual_cooling_kwh"], 3) == 3216.776
    assert len(outputs["monthly_heating_kwh"]) == 12
    assert len(outputs["monthly_cooling_kwh"]) == 12
    assert outputs["january_4_hour_count"] == 24
    assert round(outputs["january_4_heating_kwh"], 3) == 43.160


def test_reference_screening_preserves_no_final_validation_claim():
    comparison = compare_best940_v293_cached_outputs_to_clause72_reference_7_2()
    assert comparison["final_clause_7_2_validation_claimed"] is False
    assert comparison["status"] == "screening_cached_workbook_vs_digitized_clause72_reference_not_python_solver_validation"
    assert round(comparison["annual_heating"]["reference"], 3) == 1303
    assert round(comparison["annual_cooling"]["reference"], 3) == 3261
    assert len(comparison["january_4_hourly_load"]) == 24


def test_neutral_schema_route_uses_same_workbook_for_inputs_and_outputs():
    route = build_best940_v293_neutral_schema_route_7_2()
    assert route["case_id"] == "BESTEST940_v293_single_workbook_cached"
    assert route["comparison_basis"] == "same_xlsm_cached_input_and_output_values"
    assert "ClimDat_t" in route["input_sections"]
    assert "Output_details" in route["reference_output_sections"]
    assert route["python_package_comparison_status"].startswith("pending_next_version")


def test_summary_and_report_writer(tmp_path: Path):
    summary = summarize_best940_v293_single_workbook_validation_v0_73()
    assert summary["status"] == "best940_v293_single_workbook_cached_input_output_source_registered"
    paths = write_best940_v293_single_workbook_validation_report_files(summary, tmp_path, "best940_report")
    assert Path(paths["json"]).exists()
    assert Path(paths["markdown"]).exists()
    assert "Annual heating" in Path(paths["markdown"]).read_text(encoding="utf-8")
