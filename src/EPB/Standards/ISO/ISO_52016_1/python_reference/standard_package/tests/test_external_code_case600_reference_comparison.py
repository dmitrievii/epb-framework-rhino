from __future__ import annotations

from pathlib import Path

from standard_core.external_code_case600_reference_comparison import (
    build_clause72_tolerance_policy_draft_7_2,
    compare_external_code_case600_to_reference_tables_7_2,
    extract_v068_external_code_case600_result_7_2,
    load_external_code_case600_reference_comparison_metadata_v0_69,
    normalize_external_code_case600_result_to_reference_metrics_7_2,
    summarize_external_code_case600_reference_comparison_v0_69,
    write_external_code_case600_reference_comparison_report_files,
)


def test_metadata_loads_and_retains_no_validation_claim():
    metadata = load_external_code_case600_reference_comparison_metadata_v0_69()
    assert metadata["package_version"].startswith("v0.69")
    assert metadata["case_identifier"] == "600"
    assert metadata["claims"]["case600_validation_claim_allowed"] is False
    assert metadata["claims"]["full_clause_7_2_validation_claim_allowed"] is False


def test_tolerance_policy_contains_annual_energy_rule():
    policy = build_clause72_tolerance_policy_draft_7_2()
    assert policy["approval_status"] == "draft_not_approved_for_final_validation"
    assert policy["final_validation_use_allowed"] is False
    assert policy["rules"]["annual_energy_need_kwh"]["absolute_tolerance_kwh"] == 50.0
    assert policy["rules"]["hourly_temperature_c"]["absolute_tolerance_k"] == 0.3


def test_extract_v068_result_flags_input_basis_incompatible():
    result = extract_v068_external_code_case600_result_7_2()
    assert result["hours"] == 8760
    assert result["total_heating_kwh"] > 0
    assert result["input_basis_compatible_with_reference_tables"] is False
    assert "not_official_drycold" in result["input_basis"]


def test_normalize_external_result_exposes_annual_energy_metrics():
    normalized = normalize_external_code_case600_result_to_reference_metrics_7_2(extract_v068_external_code_case600_result_7_2())
    assert normalized["status"] == "normalized_to_available_reference_metric_subset"
    assert normalized["available_metrics"]["annual_heating_need_kwh"] > 0
    assert normalized["available_metrics"]["annual_cooling_need_kwh"] > 0
    assert normalized["input_basis_compatible_with_reference_tables"] is False
    assert any("monthly_heating" in item for item in normalized["missing_required_for_full_clause72_case600"])


def test_compare_default_external_result_returns_screening_rows_not_validation_pass():
    comparison = compare_external_code_case600_to_reference_tables_7_2()
    assert comparison["status"] == "screening_comparison_only_input_basis_not_compatible"
    assert comparison["final_clause_7_2_validation_claimed"] is False
    assert comparison["verification_passed"] is False
    rows = {row["metric_id"]: row for row in comparison["comparison_rows"]}
    assert rows["annual_heating_need_kwh"]["reference_value"] == 5133
    assert rows["annual_cooling_need_kwh"]["reference_value"] == 7503
    assert rows["annual_heating_need_kwh"]["pass_fail"] == "not_applicable_screening_only"
    assert rows["annual_cooling_need_kwh"]["classification"] == "screening_delta_input_mapping_not_yet_comparable"


def test_summary_contains_headline_deltas_and_next_step():
    summary = summarize_external_code_case600_reference_comparison_v0_69()
    assert summary["status"] == "screening_comparison_only_input_basis_not_compatible"
    assert len(summary["headline_deltas"]) == 2
    assert summary["claim_status"]["case600_validation_claim_allowed"] is False
    assert summary["next_step"].startswith("v0.70")


def test_write_reference_comparison_report_files(tmp_path: Path):
    summary = summarize_external_code_case600_reference_comparison_v0_69()
    paths = write_external_code_case600_reference_comparison_report_files(summary, tmp_path, "case600_reference_comparison")
    assert Path(paths["json"]).exists()
    assert Path(paths["markdown"]).exists()
    text = Path(paths["markdown"]).read_text(encoding="utf-8")
    assert "Final Clause 7.2 validation claimed: `False`" in text
    assert "annual_heating_need_kwh" in text
