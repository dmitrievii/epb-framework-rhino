from __future__ import annotations

from pathlib import Path

import pytest

from standard_core.hourly_verification_case600_execution_trial import (
    assess_case600_execution_trial_readiness_7_2,
    build_case600_metric_comparison_rows_7_2,
    build_case600_reference_output_template_7_2,
    build_case600_zero_tolerance_policy_for_smoke_test_7_2,
    case600_reference_smoke_solver_outputs_7_2,
    load_clause72_case600_execution_trial_metadata,
    required_case600_digitized_metrics_7_2,
    summarize_clause72_case600_execution_trial,
    write_case600_execution_trial_report_files,
)


def test_metadata_loads_case600_release_gates():
    metadata = load_clause72_case600_execution_trial_metadata()
    assert metadata["case_identifier"] == "600"
    assert "case_600_trial" in metadata["release_gates"]


def test_required_metrics_include_monthly_and_hourly_outputs():
    metrics = required_case600_digitized_metrics_7_2()
    assert "monthly_heating_need_kwh" in metrics
    assert "january_4_hourly_signed_load_w" in metrics


def test_reference_output_template_contains_case600_annual_heating():
    template = build_case600_reference_output_template_7_2()
    assert template["metrics"]["annual_heating_need_kwh"] == 5133
    assert template["july_27_status"].startswith("external_reference_required")


def test_reference_smoke_outputs_have_all_required_metrics():
    outputs = case600_reference_smoke_solver_outputs_7_2()
    assert set(required_case600_digitized_metrics_7_2()) == set(outputs)
    assert outputs["monthly_heating_need_kwh"][0] == 1005


def test_zero_tolerance_policy_contains_all_required_metrics():
    policy = build_case600_zero_tolerance_policy_for_smoke_test_7_2()
    assert set(required_case600_digitized_metrics_7_2()) == set(policy)
    assert policy["annual_heating_need_kwh"] == 0.0


def test_reference_value_case600_outputs_pass_all_available_comparisons():
    rows = build_case600_metric_comparison_rows_7_2(
        solver_outputs=case600_reference_smoke_solver_outputs_7_2(),
        tolerance_policy=build_case600_zero_tolerance_policy_for_smoke_test_7_2(),
        source="case_600_solver_output",
    )
    assert len(rows) == 65
    assert all(row["pass_fail"] == "pass" for row in rows)


def test_missing_tolerance_is_rejected():
    with pytest.raises(ValueError, match="tolerance_policy"):
        build_case600_metric_comparison_rows_7_2(
            solver_outputs={"annual_heating_need_kwh": 5133},
            tolerance_policy={},
        )


def test_readiness_separates_case600_trial_from_full_clause72_verification():
    rows = build_case600_metric_comparison_rows_7_2(
        solver_outputs=case600_reference_smoke_solver_outputs_7_2(),
        tolerance_policy=build_case600_zero_tolerance_policy_for_smoke_test_7_2(),
    )
    readiness = assess_case600_execution_trial_readiness_7_2(
        comparison_rows=rows,
        compared_metric_ids=required_case600_digitized_metrics_7_2(),
        readiness_flags={
            "case_600_executed_end_to_end_by_package": True,
            "complete_case_600_hourly_input_data_available": True,
            "solver_outputs_generated_by_package": True,
            "explicit_tolerance_policy_defined": True,
            "july_27_hourly_outputs_available": False,
            "remaining_five_clause72_cases_executed": False,
        },
    )
    assert readiness["case600_trial_passed"] is True
    assert readiness["full_clause72_verification_passed"] is False
    assert "remaining_cases_640_900_940_600FF_900FF_not_executed" in readiness["full_clause72_release_blockers"]


def test_summary_without_outputs_is_blocked():
    summary = summarize_clause72_case600_execution_trial({})
    assert summary["case_identifier"] == "600"
    assert summary["readiness"]["case600_trial_passed"] is False
    assert "no_solver_outputs_supplied" in summary["readiness"]["case600_release_blockers"]


def test_summary_with_reference_smoke_outputs_passes_case600_but_not_full_clause72():
    summary = summarize_clause72_case600_execution_trial(
        {
            "solver_outputs": case600_reference_smoke_solver_outputs_7_2(),
            "tolerance_policy": build_case600_zero_tolerance_policy_for_smoke_test_7_2(),
            "source": "digitized_reference_self_check_not_solver_generated",
            "solver_execution_status": "reference_value_smoke_check_not_solver_execution",
            "readiness_flags": {
                "case_600_executed_end_to_end_by_package": True,
                "complete_case_600_hourly_input_data_available": True,
                "solver_outputs_generated_by_package": True,
                "explicit_tolerance_policy_defined": True,
                "july_27_hourly_outputs_available": False,
                "remaining_five_clause72_cases_executed": False,
            },
        }
    )
    assert summary["comparison_row_count"] == 65
    assert summary["case600_trial_passed"] is False
    assert summary["verification_passed"] is False
    assert "comparison_rows_are_reference_self_check_not_solver_generated" in summary["readiness"]["case600_release_blockers"]


def test_write_case600_execution_trial_report_files(tmp_path: Path):
    summary = summarize_clause72_case600_execution_trial({})
    paths = write_case600_execution_trial_report_files(summary, tmp_path, "case600_trial")
    assert Path(paths["json"]).exists()
    assert Path(paths["markdown"]).read_text(encoding="utf-8").startswith("# ISO 52016-1 Clause 7.2 case 600")
