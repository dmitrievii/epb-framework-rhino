from __future__ import annotations

import json
from pathlib import Path

import pytest

from standard_core.hourly_verification_cases import (
    build_hourly_verification_case_scaffold_7_2,
    build_hourly_verification_execution_status_7_2,
    compare_verification_scalar_result_7_2,
    get_clause72_reference_table_status,
    get_clause72_scope_and_limitations,
    get_clause72_test_case_register,
    load_hourly_verification_cases_metadata,
    summarize_hourly_method_verification_cases_7_2_scaffold,
    write_verification_scaffold_report_files,
)


def test_metadata_loads():
    metadata = load_hourly_verification_cases_metadata()
    assert metadata["clause"] == "7.2"
    assert "ISO52016_PROC_7_2_HOURLY_VERIFICATION_CASES_SCAFFOLD" in metadata["implemented_audit_ids"]
    assert metadata["room_geometry_table_22_selected_values"]["volume_m3"] == pytest.approx(129.6)


def test_scope_lists_include_latent_exclusion():
    scope = get_clause72_scope_and_limitations()
    assert "single_thermal_zone_balance" in scope["included_topics"]
    assert "latent_energy_needs" in scope["excluded_topics"]


def test_test_case_register_contains_six_cases():
    register = get_clause72_test_case_register()
    assert sorted(register) == ["600", "600FF", "640", "900", "900FF", "940"]
    assert register["600"]["construction_type"] == "lightweight"
    assert register["940"]["thermostat_control_strategy"] == "intermittent"


def test_reference_table_status_marks_solver_dependency():
    status = get_clause72_reference_table_status()
    assert status["tables"]["28"]["status"] == "partially_digitized_reference"
    assert status["tables"]["26"]["status"].startswith("placeholder_external_reference_required")


def test_build_case_scaffold_for_600():
    scaffold = build_hourly_verification_case_scaffold_7_2("600")
    assert scaffold["case_definition"]["thermostat_control_strategy"] == "continuous"
    assert scaffold["available_selected_reference_values"]["annual_heating_need_kwh_table_28"] == pytest.approx(5133.0)
    assert scaffold["full_hourly_solver_status"] == "not_yet_implemented"


def test_build_case_scaffold_rejects_unknown_case():
    with pytest.raises(ValueError, match="case_identifier"):
        build_hourly_verification_case_scaffold_7_2("601")


def test_execution_status_reports_blockers():
    status = build_hourly_verification_execution_status_7_2(
        full_hourly_solver_available=False,
        complete_input_tables_available=True,
        climate_series_available=False,
        reference_outputs_available=True,
    )
    assert status["ready_to_run"] is False
    assert "full_hourly_solver_equations_6_5_not_implemented" in status["blockers"]
    assert "hourly_climate_and_solar_series_not_available" in status["blockers"]


def test_execution_status_ready_when_all_sources_available():
    status = build_hourly_verification_execution_status_7_2(
        full_hourly_solver_available=True,
        complete_input_tables_available=True,
        climate_series_available=True,
        reference_outputs_available=True,
    )
    assert status["ready_to_run"] is True
    assert status["blockers"] == []


def test_scalar_comparison_passes_and_preserves_sign():
    row = compare_verification_scalar_result_7_2(
        case_identifier="600",
        metric_id="annual_heating_need_kwh",
        calculated_value=5132.5,
        reference_value=5133.0,
        tolerance_abs=1.0,
    )
    assert row["absolute_error"] == pytest.approx(-0.5)
    assert row["pass_fail"] == "pass"


def test_scalar_comparison_fails_with_zero_tolerance():
    row = compare_verification_scalar_result_7_2(
        case_identifier="600",
        metric_id="annual_heating_need_kwh",
        calculated_value=5132.5,
        reference_value=5133.0,
        tolerance_abs=0.0,
    )
    assert row["pass_fail"] == "fail"


def test_scalar_comparison_rejects_negative_tolerance():
    with pytest.raises(ValueError, match="tolerance_abs"):
        compare_verification_scalar_result_7_2(
            case_identifier="600",
            metric_id="x",
            calculated_value=1.0,
            reference_value=1.0,
            tolerance_abs=-0.1,
        )


def test_summary_builds_two_case_scaffolds_and_blockers():
    summary = summarize_hourly_method_verification_cases_7_2_scaffold(
        {
            "case_identifiers": ["600", "900FF"],
            "source_status": {
                "full_hourly_solver_available": False,
                "complete_input_tables_available": False,
                "climate_series_available": False,
                "reference_outputs_available": False,
            },
            "scalar_comparisons": [
                {
                    "case_identifier": "600",
                    "metric_id": "annual_heating_need_kwh",
                    "calculated_value": 5133.0,
                    "reference_value": 5133.0,
                    "tolerance_abs": 0.0,
                }
            ],
        }
    )
    assert summary["requested_case_count"] == 2
    assert summary["execution_status"]["status"] == "external_reference_required"
    assert summary["scalar_comparisons"][0]["pass_fail"] == "pass"
    assert summary["verification_passed"] is False


def test_summary_rejects_string_case_identifiers():
    with pytest.raises(ValueError, match="case_identifiers"):
        summarize_hourly_method_verification_cases_7_2_scaffold({"case_identifiers": "600"})


def test_write_verification_scaffold_report_files(tmp_path: Path):
    summary = summarize_hourly_method_verification_cases_7_2_scaffold({"case_identifiers": ["600"]})
    paths = write_verification_scaffold_report_files(summary, tmp_path, "clause72")
    assert json.loads(Path(paths["json_report_path"]).read_text(encoding="utf-8"))["clause"] == "7.2"
    assert "Clause 7.2 hourly verification-case scaffold" in Path(paths["markdown_report_path"]).read_text(encoding="utf-8")
