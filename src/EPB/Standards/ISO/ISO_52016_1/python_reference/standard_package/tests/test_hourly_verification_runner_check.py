from __future__ import annotations

import json
from pathlib import Path

import pytest

from standard_core.hourly_verification_runner_check import (
    assess_clause72_runner_readiness,
    build_clause72_case_verification_check,
    build_clause72_runner_metric_comparison_row,
    build_clause72_runner_series_comparison_rows,
    load_hourly_method_verification_runner_check_metadata,
    summarize_hourly_method_verification_runner_clause_7_2_check,
    write_hourly_verification_runner_check_report_files,
)


def test_metadata_loads_required_cases_and_tables():
    metadata = load_hourly_method_verification_runner_check_metadata()
    assert metadata["clause"] == "7.2"
    assert metadata["required_case_identifiers"] == ["600", "640", "900", "940", "600FF", "900FF"]
    assert "28" in metadata["required_reference_tables"]


def test_metric_comparison_row_passes_against_digitized_reference():
    row = build_clause72_runner_metric_comparison_row(
        case_identifier="600",
        metric_id="annual_heating_need_kwh",
        calculated_value=5133.0,
        absolute_tolerance=0.0,
    )
    assert row["pass_fail"] == "pass"
    assert row["absolute_error"] == 0.0
    assert row["comparison_key"] == "600::annual_heating_need_kwh"


def test_metric_comparison_row_fails_outside_tolerance():
    row = build_clause72_runner_metric_comparison_row(
        case_identifier="600",
        metric_id="annual_heating_need_kwh",
        calculated_value=5200.0,
        absolute_tolerance=1.0,
    )
    assert row["pass_fail"] == "fail"
    assert row["absolute_error_magnitude"] > 1.0


def test_series_comparison_rows_for_monthly_heating():
    values = [1005, 849, 636, 358, 154, 63, 6, 11, 95, 375, 644, 938]
    rows = build_clause72_runner_series_comparison_rows(
        case_identifier="600",
        metric_id="monthly_heating_need_kwh",
        calculated_values=values,
        absolute_tolerance=0.0,
        index_kind="month",
    )
    assert len(rows) == 12
    assert all(row["pass_fail"] == "pass" for row in rows)
    assert rows[0]["comparison_key"] == "600::monthly_heating_need_kwh_m1"


def test_series_comparison_rejects_wrong_length():
    with pytest.raises(ValueError, match="12 values"):
        build_clause72_runner_series_comparison_rows(
            case_identifier="600",
            metric_id="monthly_heating_need_kwh",
            calculated_values=[1.0, 2.0],
            absolute_tolerance=0.0,
            index_kind="month",
        )


def test_case_check_marks_partial_not_full_case_verification():
    row = build_clause72_runner_metric_comparison_row(
        case_identifier="600",
        metric_id="annual_heating_need_kwh",
        calculated_value=5133.0,
        absolute_tolerance=0.0,
    )
    check = build_clause72_case_verification_check(case_identifier="600", comparison_rows=[row])
    assert check["all_supplied_comparisons_passed"] is True
    assert check["required_metrics_complete"] is False
    assert check["status"].endswith("not_full_case_verification")


def test_readiness_reports_release_blockers_for_partial_case_set():
    row = build_clause72_runner_metric_comparison_row(
        case_identifier="600",
        metric_id="annual_heating_need_kwh",
        calculated_value=5133.0,
        absolute_tolerance=0.0,
    )
    check = build_clause72_case_verification_check(case_identifier="600", comparison_rows=[row])
    readiness = assess_clause72_runner_readiness(case_checks=[check])
    assert readiness["verification_passed"] is False
    assert "not_all_six_clause_7_2_cases_are_checked" in readiness["release_blockers"]


def test_summary_builds_partial_runner_check():
    summary = summarize_hourly_method_verification_runner_clause_7_2_check(
        {
            "comparison_rows": [
                {
                    "case_identifier": "600",
                    "metric_id": "annual_heating_need_kwh",
                    "calculated_value": 5133.0,
                    "absolute_tolerance": 0.0,
                }
            ]
        }
    )
    assert summary["comparison_row_count"] == 1
    assert summary["verification_passed"] is False
    assert summary["case_checks"][0]["case_identifier"] == "600"


def test_summary_without_solver_outputs_is_metadata_only():
    summary = summarize_hourly_method_verification_runner_clause_7_2_check({})
    assert summary["verification_passed"] is False
    assert summary["readiness"]["status"] == "no_solver_outputs_supplied_for_runner_check"


def test_write_runner_check_report_files(tmp_path: Path):
    summary = summarize_hourly_method_verification_runner_clause_7_2_check(
        {
            "comparison_rows": [
                {
                    "case_identifier": "600",
                    "metric_id": "annual_heating_need_kwh",
                    "calculated_value": 5133.0,
                    "absolute_tolerance": 0.0,
                }
            ]
        }
    )
    paths = write_hourly_verification_runner_check_report_files(summary, tmp_path, "runner_check")
    assert Path(paths["json"]).exists()
    assert Path(paths["markdown"]).exists()
    payload = json.loads(Path(paths["json"]).read_text(encoding="utf-8"))
    assert payload["clause"] == "7.2"
