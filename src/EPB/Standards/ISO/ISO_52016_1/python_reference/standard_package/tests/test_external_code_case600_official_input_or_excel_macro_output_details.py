from __future__ import annotations

from pathlib import Path

from standard_core.external_code_case600_official_input_or_excel_macro_output_details import (
    build_case600_official_input_extraction_manifest_7_2,
    compare_case600_excel_cached_output_to_clause72_reference_7_2,
    extract_case600_excel_output_details_cached_metrics_7_2,
    load_case600_official_input_or_excel_macro_output_details_metadata_v0_70,
    summarize_external_code_case600_official_input_or_excel_macro_output_details_v0_70,
    write_external_code_case600_official_input_or_excel_macro_output_details_report_files,
)


def test_metadata_loads_cached_excel_case600_output_details():
    metadata = load_case600_official_input_or_excel_macro_output_details_metadata_v0_70()
    assert metadata["package_version"].startswith("v0.70")
    assert metadata["case_identifier"] == "600"
    assert metadata["claims"]["case600_validation_claim_allowed"] is False
    assert metadata["excel_output_details_case600"]["annual_loads"]["heating_kwh"] > 5000


def test_official_input_manifest_identifies_best600_drycold_sources():
    manifest = build_case600_official_input_extraction_manifest_7_2()
    assert manifest["input_case_identifier"] == "BEST600"
    assert manifest["climate_identifier"] == "DRYCOLD"
    assert "BESTEST600" in manifest["input_file_name"]
    assert "DRYCOLD" in manifest["climate_file_name"]
    assert manifest["ready_for_final_clause72_pass_fail"] is False


def test_extract_cached_excel_metrics_contains_annual_and_monthly_values():
    metrics = extract_case600_excel_output_details_cached_metrics_7_2()
    assert metrics["status"] == "cached_excel_output_details_metrics_extracted"
    assert round(metrics["annual_heating_need_kwh"], 1) == 5384.7
    assert round(metrics["annual_cooling_need_kwh"], 1) == 8041.1
    assert len(metrics["monthly_heating_need_kwh"]) == 12
    assert metrics["monthly_heating_need_kwh"][0] > 1000
    assert metrics["peak_heating_time"]["month"] == "Jan"


def test_compare_cached_excel_output_is_screening_only_not_pass_fail():
    comparison = compare_case600_excel_cached_output_to_clause72_reference_7_2()
    assert comparison["status"] == "excel_cached_output_details_extracted_reference_screening_only"
    assert comparison["final_clause_7_2_validation_claimed"] is False
    rows = {row["metric_id"]: row for row in comparison["comparison_rows"]}
    assert rows["annual_heating_need_kwh"]["reference_value"] == 5133
    assert rows["annual_cooling_need_kwh"]["reference_value"] == 7503
    assert rows["annual_heating_need_kwh"]["pass_fail"] == "not_applicable_reference_version_or_input_basis_not_identical"
    assert len(comparison["monthly_screening_rows"]) == 24


def test_summary_records_cached_extraction_and_next_step():
    summary = summarize_external_code_case600_official_input_or_excel_macro_output_details_v0_70()
    assert summary["status"] == "case600_official_input_identified_excel_output_details_cached_values_extracted_no_final_validation_claim"
    assert summary["source_manifest"]["climate_identifier"] == "DRYCOLD"
    assert summary["excel_cached_metrics"]["annual_cooling_need_kwh"] > 8000
    assert summary["final_clause_7_2_validation_claimed"] is False
    assert summary["next_step"].startswith("v0.71")


def test_write_v070_report_files(tmp_path: Path):
    summary = summarize_external_code_case600_official_input_or_excel_macro_output_details_v0_70()
    paths = write_external_code_case600_official_input_or_excel_macro_output_details_report_files(summary, tmp_path, "v070_case600")
    assert Path(paths["json"]).exists()
    assert Path(paths["markdown"]).exists()
    text = Path(paths["markdown"]).read_text(encoding="utf-8")
    assert "Final Clause 7.2 validation claimed: `False`" in text
    assert "Annual heating" in text
