from __future__ import annotations

import json
from pathlib import Path

import pytest

from standard_core.hourly_verification_input_package import (
    assess_clause72_input_package_readiness,
    build_case_input_manifest_7_2,
    build_clause72_tolerance_policy,
    build_reference_output_manifest_7_2,
    compare_reference_metric_set_7_2,
    get_clause72_required_input_package_sections,
    load_hourly_verification_input_package_metadata,
    summarize_hourly_method_verification_case_input_package_7_2,
    validate_case_input_manifest_7_2,
    write_hourly_verification_input_package_report_files,
)


def test_metadata_loads():
    metadata = load_hourly_verification_input_package_metadata()
    assert metadata["clause"] == "7.2"
    assert "ISO52016_PROC_7_2_CASE_INPUT_MANIFEST" in metadata["implemented_audit_ids"]
    assert metadata["control_strategy_packages"]["continuous"]["heating_setpoint_c"] == pytest.approx(20.0)


def test_required_sections_include_tolerance_policy():
    sections = get_clause72_required_input_package_sections()
    assert "tolerance_policy" in sections
    assert "reference_output_package" in sections


def test_tolerance_policy_requires_explicit_metrics_by_default():
    policy = build_clause72_tolerance_policy()
    assert policy["mode"] == "explicit_user_required"
    assert policy["policy_status"] == "explicit_tolerance_required_before_pass_fail_validation"


def test_explicit_tolerance_policy_normalizes_metric_values():
    policy = build_clause72_tolerance_policy(
        {
            "mode": "absolute",
            "metric_tolerances": {
                "annual_heating_need_kwh": {
                    "absolute_tolerance": 1,
                    "unit": "kWh",
                    "source": "project_validation_plan",
                }
            },
        }
    )
    assert policy["policy_status"] == "explicit"
    assert policy["metric_tolerances"]["annual_heating_need_kwh"]["absolute_tolerance"] == pytest.approx(1.0)


def test_tolerance_policy_rejects_negative_tolerance():
    with pytest.raises(ValueError, match="non-negative"):
        build_clause72_tolerance_policy(
            {
                "mode": "absolute",
                "metric_tolerances": {
                    "annual_heating_need_kwh": {"absolute_tolerance": -1.0}
                },
            }
        )


def test_case_600_manifest_routes_to_lightweight_table_23():
    manifest = build_case_input_manifest_7_2("600")
    assert manifest["case_definition"]["construction_type"] == "lightweight"
    assert manifest["construction_input_package"]["source_table"] == "23"
    assert manifest["control_input_package"]["heating_setpoint_c"] == pytest.approx(20.0)
    assert manifest["geometry_input_package"]["values"]["volume_m3"] == pytest.approx(129.6)


def test_case_900_manifest_routes_to_heavyweight_table_24():
    manifest = build_case_input_manifest_7_2("900")
    assert manifest["case_definition"]["construction_type"] == "heavyweight"
    assert manifest["construction_input_package"]["source_table"] == "24"


def test_free_floating_manifest_deactivates_load_control():
    manifest = build_case_input_manifest_7_2("600FF")
    assert manifest["control_input_package"]["load_control_active"] is False
    assert manifest["control_input_package"]["available_heating_power_w"] == pytest.approx(0.0)


def test_case_manifest_rejects_unknown_case():
    with pytest.raises(ValueError, match="case_identifier"):
        build_case_input_manifest_7_2("601")


def test_manifest_validation_reports_external_references():
    manifest = build_case_input_manifest_7_2("600")
    status = validate_case_input_manifest_7_2(manifest)
    assert status["status"] == "external_reference_required"
    assert "construction_input_package" in status["external_reference_required_sections"]
    assert "explicit tolerance policy is required" in "; ".join(status["errors"])


def test_manifest_validation_with_explicit_tolerance_still_blocks_external_sources():
    manifest = build_case_input_manifest_7_2(
        "600",
        {
            "mode": "absolute",
            "metric_tolerances": {
                "annual_heating_need_kwh": {"absolute_tolerance": 1.0, "unit": "kWh"}
            },
        },
    )
    status = validate_case_input_manifest_7_2(manifest)
    assert status["status"] == "external_reference_required"
    assert not status["manifest_complete_for_runnable_verification"]


def test_reference_output_manifest_contains_selected_annual_values():
    manifest = build_reference_output_manifest_7_2("600")
    assert manifest["selected_reference_values"]["annual_heating_need_kwh_table_28"] == pytest.approx(5133.0)
    assert "28" in manifest["reference_tables"]


def test_reference_output_manifest_for_free_floating_excludes_energy_needs():
    manifest = build_reference_output_manifest_7_2("600FF")
    assert all("heating_need" not in field for field in manifest["required_output_fields"])
    assert manifest["selected_reference_values"]["operative_temperature_max_c_table_32"] == pytest.approx(63.5)


def test_readiness_reports_missing_reference_outputs():
    status = assess_clause72_input_package_readiness(
        {
            "case_input_manifests_created": True,
            "complete_input_tables_digitized": True,
            "full_year_hourly_climate_and_solar_series_available": True,
            "explicit_tolerance_policy_defined": True,
            "hourly_solver_execution_available": True,
            "full_reference_outputs_digitized": False,
        }
    )
    assert status["ready_for_runnable_verification"] is False
    assert "full_reference_outputs_digitized" in status["blockers"]


def test_readiness_ready_when_all_flags_true():
    status = assess_clause72_input_package_readiness(
        {
            "case_input_manifests_created": True,
            "complete_input_tables_digitized": True,
            "full_year_hourly_climate_and_solar_series_available": True,
            "full_reference_outputs_digitized": True,
            "explicit_tolerance_policy_defined": True,
            "hourly_solver_execution_available": True,
        }
    )
    assert status["ready_for_runnable_verification"] is True
    assert status["blockers"] == []


def test_metric_set_comparison_requires_explicit_tolerance():
    rows = compare_reference_metric_set_7_2(
        case_identifier="600",
        calculated_results={"annual_heating_need_kwh": 5133.5},
        reference_values={"annual_heating_need_kwh": 5133.0},
        tolerance_policy={
            "mode": "absolute",
            "metric_tolerances": {
                "annual_heating_need_kwh": {"absolute_tolerance": 1.0, "unit": "kWh"}
            },
        },
    )
    assert rows[0]["pass_fail"] == "pass"
    assert rows[0]["absolute_error"] == pytest.approx(0.5)


def test_metric_set_comparison_rejects_missing_tolerance():
    with pytest.raises(ValueError, match="explicit metric tolerances"):
        compare_reference_metric_set_7_2(
            case_identifier="600",
            calculated_results={"annual_heating_need_kwh": 5133.5},
            reference_values={"annual_heating_need_kwh": 5133.0},
            tolerance_policy={},
        )


def test_summary_builds_two_cases_and_release_gate():
    summary = summarize_hourly_method_verification_case_input_package_7_2(
        {
            "case_identifiers": ["600", "900FF"],
            "readiness_flags": {"case_input_manifests_created": True},
        }
    )
    assert summary["case_count"] == 2
    assert summary["readiness"]["status"] == "external_reference_required"
    assert "not_claimed" in summary["release_gate"]
    assert summary["verification_passed"] is False


def test_summary_with_comparison_does_not_pass_without_readiness():
    summary = summarize_hourly_method_verification_case_input_package_7_2(
        {
            "case_identifiers": ["600"],
            "comparison_input": {
                "case_identifier": "600",
                "calculated_results": {"annual_heating_need_kwh": 5133.0},
                "reference_values": {"annual_heating_need_kwh": 5133.0},
                "tolerance_policy": {
                    "mode": "absolute",
                    "metric_tolerances": {
                        "annual_heating_need_kwh": {"absolute_tolerance": 0.0, "unit": "kWh"}
                    },
                },
            },
        }
    )
    assert summary["comparisons"][0]["pass_fail"] == "pass"
    assert summary["verification_passed"] is False


def test_summary_rejects_string_case_identifier_list():
    with pytest.raises(ValueError, match="case_identifiers"):
        summarize_hourly_method_verification_case_input_package_7_2({"case_identifiers": "600"})


def test_write_input_package_report_files(tmp_path: Path):
    summary = summarize_hourly_method_verification_case_input_package_7_2({"case_identifiers": ["600"]})
    paths = write_hourly_verification_input_package_report_files(summary, tmp_path, "clause72_input_package")
    assert json.loads(Path(paths["json_report_path"]).read_text(encoding="utf-8"))["clause"] == "7.2"
    assert "Clause 7.2 hourly verification input package" in Path(paths["markdown_report_path"]).read_text(encoding="utf-8")
