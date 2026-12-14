from pathlib import Path

from standard_core.excel_only_validation_policy import (
    assess_code_txt_deprecation_status_v0_72,
    build_excel_only_neutral_extraction_schema_7_2,
    build_excel_only_source_manifest_7_2,
    build_excel_only_validation_workflow_7_2,
    load_excel_only_validation_policy_metadata_v0_72,
    summarize_excel_only_validation_policy_v0_72,
    write_excel_only_validation_policy_report_files,
)


def test_metadata_declares_excel_tables_active_and_code_txt_ignored():
    metadata = load_excel_only_validation_policy_metadata_v0_72()
    assert metadata["status"] == "excel_tables_are_primary_validation_source_code_txt_ignored"
    assert metadata["claims"]["excel_tables_used_for_validation"] is True
    assert metadata["claims"]["code_txt_used_for_validation"] is False


def test_source_manifest_has_active_excel_sources_and_ignored_code_txt():
    manifest = build_excel_only_source_manifest_7_2()
    assert manifest["active_source_count"] >= 10
    assert manifest["ignored_source_count"] == 1
    assert manifest["code_txt_used_for_validation"] is False
    assert manifest["role_counts"]["input_dataset"] == 6
    assert any(item["filename"] == "Code.txt" for item in manifest["ignored_sources"])


def test_neutral_schema_contains_inputs_climate_outputs_and_discrepancy_log():
    schema = build_excel_only_neutral_extraction_schema_7_2()
    assert schema["status"] == "schema_ready"
    assert schema["missing_required_sections"] == []
    sections = schema["sections"]
    assert "method_input" in sections
    assert "climate_hourly" in sections
    assert "reference_outputs" in sections
    assert "discrepancy_log" in sections
    assert "Output_t" in schema["intended_reference_output_sheets"]


def test_validation_workflow_blocks_comparison_until_schema_extraction():
    workflow = build_excel_only_validation_workflow_7_2()
    assert workflow["status"] == "workflow_defined_excel_tables_first"
    assert workflow["next_step_count"] >= 2
    assert workflow["blocked_step_count"] >= 1
    assert workflow["next_step"] == "v0.73_case600_excel_table_neutral_schema_extraction_and_cached_output_comparison"


def test_code_txt_deprecation_status_is_explicit_and_non_destructive():
    status = assess_code_txt_deprecation_status_v0_72()
    assert status["status"] == "code_txt_ignored_for_validation"
    assert status["code_txt_used_for_validation"] is False
    assert status["external_code_adapter_active"] is False
    assert status["historical_reports_retained"] is True


def test_summary_preserves_case600_cached_excel_target_and_next_step():
    summary = summarize_excel_only_validation_policy_v0_72()
    target = summary["case600_cached_excel_reference_target"]
    assert target["annual_heating_need_kwh"] == 5384.667
    assert target["annual_cooling_need_kwh"] == 8041.146
    assert summary["next_step"] == "v0.73_case600_excel_table_neutral_schema_extraction_and_cached_output_comparison"
    assert summary["final_clause_7_2_validation_claimed"] is False


def test_write_excel_only_validation_policy_report_files(tmp_path: Path):
    summary = summarize_excel_only_validation_policy_v0_72()
    paths = write_excel_only_validation_policy_report_files(summary, tmp_path, "excel_policy")
    assert Path(paths["json"]).exists()
    assert Path(paths["markdown"]).exists()
    text = Path(paths["markdown"]).read_text(encoding="utf-8")
    assert "Excel tables used for validation" in text
    assert "Code.txt used for validation" in text
