from __future__ import annotations

from pathlib import Path

import pytest

from standard_core.hourly_verification_case600_solver_binding import (
    assess_case600_solver_binding_readiness_7_2,
    build_case600_solver_binding_manifest_7_2,
    build_case600_solver_generated_output_metrics_7_2,
    case600_reference_shaped_solver_binding_smoke_input_7_2,
    compare_case600_solver_generated_outputs_7_2,
    load_clause72_case600_solver_binding_metadata,
    summarize_clause72_case600_solver_generated_execution_binding,
    write_case600_solver_binding_report_files,
)
from standard_core.hourly_verification_case600_execution_trial import (
    build_case600_zero_tolerance_policy_for_smoke_test_7_2,
    case600_reference_smoke_solver_outputs_7_2,
)


def test_metadata_loads_binding_routes():
    metadata = load_clause72_case600_solver_binding_metadata()
    assert metadata["case_identifier"] == "600"
    assert "hourly_energy_need_postprocessing_input" in metadata["binding_routes"]


def test_binding_manifest_lists_required_routes():
    manifest = build_case600_solver_binding_manifest_7_2()
    assert "annual_heating_need_kwh" in manifest["reference_metric_ids"]
    assert "solver_generated_outputs" in manifest["accepted_input_routes"]


def test_build_solver_generated_metrics_from_postprocessing_and_temperature_series():
    summary = build_case600_solver_generated_output_metrics_7_2(
        {
            "hourly_energy_need_postprocessing_input": {
                "signed_combined_load_series_w": [1000.0, -500.0],
                "month_index_series": [1, 1],
                "time_interval_h": 1.0,
            },
            "operative_temperature_series_c": [20.0, 22.0],
            "january_4_hourly_signed_load_w": [0.0] * 24,
        }
    )
    metrics = summary["metrics"]
    assert metrics["annual_heating_need_kwh"] == 1.0
    assert metrics["annual_cooling_need_kwh"] == 0.5
    assert metrics["heating_peak_kwh"] == 1.0
    assert metrics["cooling_peak_kwh"] == 0.5
    assert metrics["annual_average_operative_temperature_c"] == 21.0
    assert metrics["january_4_hourly_signed_load_w"] == [0.0] * 24


def test_monthly_operative_temperature_requires_all_months():
    with pytest.raises(ValueError, match="every month"):
        build_case600_solver_generated_output_metrics_7_2(
            {
                "operative_temperature_series_c": [20.0, 21.0],
                "operative_temperature_month_index_series": [1, 2],
            }
        )


def test_january_4_series_requires_24_values():
    with pytest.raises(ValueError, match="24"):
        build_case600_solver_generated_output_metrics_7_2(
            {"january_4_hourly_signed_load_w": [1.0, 2.0]}
        )


def test_compare_solver_generated_reference_shape_outputs_pass_with_zero_tolerance():
    rows = compare_case600_solver_generated_outputs_7_2(
        solver_output_metrics=case600_reference_smoke_solver_outputs_7_2(),
        tolerance_policy=build_case600_zero_tolerance_policy_for_smoke_test_7_2(),
    )
    assert len(rows) == 65
    assert all(row["pass_fail"] == "pass" for row in rows)


def test_readiness_blocks_incomplete_solver_binding():
    rows = compare_case600_solver_generated_outputs_7_2(
        solver_output_metrics={"annual_heating_need_kwh": 5133.0},
        tolerance_policy={"annual_heating_need_kwh": 0.0},
    )
    readiness = assess_case600_solver_binding_readiness_7_2(
        solver_output_metrics={"annual_heating_need_kwh": 5133.0},
        comparison_rows=rows,
        readiness_flags={
            "case_600_solver_binding_executed": True,
            "full_year_case_600_hourly_series_available": False,
            "case_600_executed_end_to_end_by_package": False,
            "complete_case_600_hourly_input_data_available": False,
            "solver_outputs_generated_by_package": False,
            "explicit_tolerance_policy_defined": True,
        },
    )
    assert readiness["case600_solver_binding_passed"] is False
    assert "annual_cooling_need_kwh" in readiness["missing_digitized_metric_ids"]
    assert any("full_year_case_600_hourly_series_available" in blocker for blocker in readiness["solver_binding_release_blockers"])


def test_summary_without_input_is_blocked():
    summary = summarize_clause72_case600_solver_generated_execution_binding({})
    assert summary["case_identifier"] == "600"
    assert summary["verification_passed"] is False
    assert "no_solver_binding_input_supplied" in summary["readiness"]["solver_binding_release_blockers"]


def test_reference_shaped_smoke_input_is_blocked_not_verified():
    summary = summarize_clause72_case600_solver_generated_execution_binding(
        case600_reference_shaped_solver_binding_smoke_input_7_2()
    )
    assert summary["comparison_row_count"] == 65
    assert summary["case600_solver_binding_passed"] is False
    assert summary["verification_passed"] is False


def test_write_case600_solver_binding_report_files(tmp_path: Path):
    summary = summarize_clause72_case600_solver_generated_execution_binding({})
    paths = write_case600_solver_binding_report_files(summary, tmp_path, "case600_solver_binding")
    assert Path(paths["json"]).exists()
    assert Path(paths["markdown"]).read_text(encoding="utf-8").startswith("# ISO 52016-1 Clause 7.2 case 600")
